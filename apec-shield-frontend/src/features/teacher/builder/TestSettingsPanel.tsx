import { ArrowRight, CircleAlert, CircleHelp, ShieldCheck } from "lucide-react";
import { type ReactNode, useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { RichTextEditor } from "@/components/editor/RichTextEditor";
import { Button } from "@/components/ui/Button";
import { RadioGroup, Switch } from "@/components/ui/Choice";
import { DateTimePicker } from "@/components/ui/DateTimePicker";
import { Drawer, Modal } from "@/components/ui/Dialog";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { Tooltip } from "@/components/ui/Tooltip";
import { applyPreset, KindCards, SessionNetworkSettings } from "@/features/sessions/KindCards";
import { type FieldError, isApiError } from "@/lib/api";
import { cn } from "@/lib/cn";
import { fieldErrorMessage } from "@/lib/errors";
import type { Language } from "@/lib/preferences";

import type { AntiCheatSettings, NavigationMode, ResultVisibility, SaveTestRequest, Test, ViolationMode } from "../api";
import { teacherApi, toSaveTest } from "../api";
import { type SaveStatus, useAutosave } from "./useAutosave";

/** Settings that stay editable once students have taken the test (backend LockedSettingChanged). */
const LOCKED_EDITABLE = new Set([
  "title",
  "description",
  "instructions",
  "availableFrom",
  "availableUntil",
  "durationMinutes",
  "maxAttempts",
  "resultVisibility",
]);

/** Label of each validated setting, for the summary at the top of the panel. */
const FIELD_LABELS: Record<string, string> = {
  title: "teacher:settings.testTitle",
  availablefrom: "teacher:settings.from",
  availableuntil: "teacher:settings.until",
  durationminutes: "teacher:settings.duration",
  maxattempts: "teacher:settings.maxAttempts",
  passingpercent: "teacher:settings.passing",
  questionsperattempt: "teacher:settings.pool",
  accesscode: "teacher:settings.accessCode",
  "anticheat.maxwarnings": "teacher:settings.anti.maxWarnings",
  "anticheat.heartbeattimeoutseconds": "teacher:settings.anti.heartbeat",
};

/** "1 day 2 h", "3 h 30 min": how long the test stays open. */
export function windowSpan(fromIso: string, untilIso: string, t: (key: string, o: { count: number }) => string) {
  const minutes = Math.round((new Date(untilIso).getTime() - new Date(fromIso).getTime()) / 60_000);
  if (!(minutes > 0)) return null;
  const days = Math.floor(minutes / 1440);
  const hours = Math.floor((minutes % 1440) / 60);
  const rest = minutes % 60;
  return [
    days > 0 ? t("teacher:settings.span.days", { count: days }) : null,
    hours > 0 ? t("teacher:settings.span.hours", { count: hours }) : null,
    rest > 0 && days === 0 ? t("teacher:settings.span.minutes", { count: rest }) : null,
  ]
    .filter(Boolean)
    .join(" ");
}

export function validateSettings(s: SaveTestRequest): FieldError[] {
  const p: FieldError[] = [];
  if (!s.title.trim()) p.push({ field: "title", code: "REQUIRED" });
  if (s.title.length > 200) p.push({ field: "title", code: "TOO_LONG" });
  if (!(s.durationMinutes >= 1 && s.durationMinutes <= 600))
    p.push({ field: "durationMinutes", code: "TEST_DURATION_INVALID" });
  if (!(new Date(s.availableUntil) > new Date(s.availableFrom)))
    p.push({ field: "availableUntil", code: "TEST_WINDOW_INVALID" });
  if (!(s.maxAttempts >= 1 && s.maxAttempts <= 10)) p.push({ field: "maxAttempts", code: "TEST_MAX_ATTEMPTS_INVALID" });
  if (!(s.passingPercent >= 0 && s.passingPercent <= 100))
    p.push({ field: "passingPercent", code: "TEST_PASSING_PERCENT_INVALID" });
  if (s.questionsPerAttempt != null && !(s.questionsPerAttempt >= 1 && s.questionsPerAttempt <= 500))
    p.push({ field: "questionsPerAttempt", code: "TEST_QUESTIONS_PER_ATTEMPT_INVALID" });
  if (s.accessCode && !/^[A-Za-z0-9-]{4,32}$/.test(s.accessCode))
    p.push({ field: "accessCode", code: "ACCESS_CODE_FORMAT" });
  const a = s.antiCheat;
  if (!(a.maxWarnings >= 1 && a.maxWarnings <= 3))
    p.push({ field: "antiCheat.maxWarnings", code: "ANTICHEAT_MAX_WARNINGS_INVALID" });
  if (!(a.heartbeatTimeoutSeconds >= 10 && a.heartbeatTimeoutSeconds <= 120))
    p.push({ field: "antiCheat.heartbeatTimeoutSeconds", code: "ANTICHEAT_HEARTBEAT_TIMEOUT_INVALID" });
  return p;
}

function Help({ text }: { text: string }) {
  const { t } = useTranslation("teacher");
  return (
    <Tooltip content={text} describe>
      <button
        type="button"
        className="ml-1 inline-flex align-middle text-muted hover:text-fg"
        aria-label={t("settings.help")}
      >
        <CircleHelp className="size-3.5" aria-hidden="true" />
      </button>
    </Tooltip>
  );
}

function Group({ title, children, className }: { title: string; children: ReactNode; className?: string }) {
  return (
    <section className={cn("flex flex-col gap-4 border-t border-line pt-6", className)}>
      <h3 className="text-base font-semibold text-fg">{title}</h3>
      {children}
    </section>
  );
}

type Props = {
  test: Test;
  open: boolean;
  onClose: () => void;
  onSaved: (test: Test) => void;
  onStatus: (status: SaveStatus, error?: unknown) => void;
  timeZone: string;
};

/** Right-hand drawer with every test setting; changes autosave like questions. */
export function TestSettingsPanel({ test, open, onClose, onSaved, onStatus, timeZone }: Props) {
  const { t } = useTranslation(["teacher", "common", "sessions"]);
  const [settings, setSettings] = useState<SaveTestRequest>(() => toSaveTest(test));
  const [serverProblems, setServerProblems] = useState<FieldError[]>([]);
  const [conflict, setConflict] = useState(false);
  const rowVersion = useRef(test.rowVersion);
  const [hasCode, setHasCode] = useState(test.hasAccessCode);
  // The access code is write-only and is not autosaved while typing: "Set code" sends it once.
  const [code, setCode] = useState("");
  const codeValid = /^[A-Za-z0-9-]{4,32}$/.test(code);

  const locked = test.attemptCount > 0 || test.status !== "Draft";
  const frozen = test.status === "Archived" || test.status === "Closed";
  const editable = (field: string) => !frozen && (!locked || LOCKED_EDITABLE.has(field));

  // A transition (publish, close…) changes the row version and status: take them over.
  useEffect(() => {
    rowVersion.current = test.rowVersion;
    setHasCode(test.hasAccessCode);
  }, [test.rowVersion, test.hasAccessCode]);

  const clientProblems = useMemo(() => validateSettings(settings), [settings]);
  const problems = clientProblems.length > 0 ? clientProblems : serverProblems;
  const err = (field: string) => {
    const p = problems.find((x) => x.field.toLowerCase() === field.toLowerCase());
    return p ? fieldErrorMessage(p) : undefined;
  };

  const autosave = useAutosave(settings, {
    valid: clientProblems.length === 0,
    enabled: !frozen,
    onStatus: (status, error) => {
      if (status === "conflict") setConflict(true);
      onStatus(status, error);
    },
    save: async (value) => {
      try {
        const saved = await teacherApi.updateTest(test.id, { ...value, rowVersion: rowVersion.current });
        rowVersion.current = saved.rowVersion;
        setServerProblems([]);
        setHasCode(saved.hasAccessCode);
        // The code is write-only: once stored it is cleared from the form.
        if (value.accessCode || value.removeAccessCode) {
          autosave.reset();
          setSettings((s) => ({ ...s, accessCode: null, removeAccessCode: false }));
        }
        onSaved(saved);
      } catch (error) {
        if (isApiError(error) && error.status === 400) setServerProblems([...error.fieldErrors]);
        throw error;
      }
    },
  });

  const body = useRef<HTMLDivElement>(null);
  /** Scrolls to the control of a setting in the summary and puts the cursor in it. */
  const reveal = (label: string) => {
    const match = [...(body.current?.querySelectorAll("label") ?? [])].find((l) =>
      l.textContent?.trim().startsWith(label),
    );
    const control = match?.htmlFor ? document.getElementById(match.htmlFor) : null;
    (control ?? match)?.scrollIntoView?.({ block: "center", behavior: "smooth" });
    control?.focus({ preventScroll: true });
  };
  const span = windowSpan(settings.availableFrom, settings.availableUntil, (k, o) => t(k as never, o));

  const set = (patch: Partial<SaveTestRequest>) => setSettings((s) => ({ ...s, ...patch }));
  const setAnti = (patch: Partial<AntiCheatSettings>) =>
    setSettings((s) => ({ ...s, antiCheat: { ...s.antiCheat, ...patch } }));

  const resolveConflict = async (keepMine: boolean) => {
    const latest = await teacherApi.test(test.id);
    rowVersion.current = latest.rowVersion;
    if (!keepMine) {
      autosave.reset();
      setSettings(toSaveTest(latest));
      onSaved(latest);
    }
    setConflict(false);
    autosave.resume(keepMine);
  };

  const a = settings.antiCheat;
  const summary =
    a.violationMode === "TerminateImmediately"
      ? t("teacher:settings.anti.summaryTerminate")
      : t("teacher:settings.anti.summaryWarn", { count: a.maxWarnings });

  return (
    <>
      <Drawer
        open={open}
        onClose={onClose}
        title={t("teacher:settings.title")}
        description={t("teacher:settings.description")}
        size="lg"
      >
        <div ref={body} className="flex flex-col gap-6 pb-4">
          {problems.length > 0 && !frozen ? (
            <div
              role="alert"
              className="flex flex-col gap-2 rounded-[var(--radius-control)] border border-danger/40 bg-danger-tint px-3 py-2.5 text-sm"
            >
              <p className="flex items-center gap-2 font-semibold text-danger">
                <CircleAlert className="size-4 shrink-0" aria-hidden="true" />
                {t("teacher:settings.problems", { count: problems.length })}
              </p>
              <ul className="flex flex-col gap-1 pl-6">
                {problems.map((p) => {
                  const key = FIELD_LABELS[p.field.toLowerCase()];
                  const label = key ? t(key as never) : p.field;
                  return (
                    <li key={p.field + p.code}>
                      <button
                        type="button"
                        onClick={() => reveal(label)}
                        className="text-left text-fg underline decoration-danger/50 underline-offset-2 hover:decoration-danger"
                      >
                        <span className="font-medium">{label}</span>: {fieldErrorMessage(p)}
                      </button>
                    </li>
                  );
                })}
              </ul>
            </div>
          ) : null}
          {locked ? (
            <p className="rounded-[var(--radius-control)] border border-info/40 bg-info-tint px-3 py-2 text-sm text-fg">
              {test.attemptCount > 0 ? t("teacher:settings.lockedAttempts") : t("teacher:settings.lockedPublished")}
            </p>
          ) : null}

          <KindCards
            value={settings.kind}
            onChange={(preset) => setSettings((s) => applyPreset(s, preset))}
            disabled={!editable("kind")}
          />

          <Group title={t("teacher:settings.general")}>
            <Input
              label={t("teacher:settings.testTitle")}
              required
              maxLength={200}
              value={settings.title}
              onChange={(e) => set({ title: e.target.value })}
              error={err("title")}
              disabled={!editable("title")}
            />
            <Textarea
              label={t("teacher:settings.testDescription")}
              optional
              rows={2}
              maxLength={4000}
              value={settings.description ?? ""}
              onChange={(e) => set({ description: e.target.value || null })}
              disabled={!editable("description")}
            />
            <RichTextEditor
              label={t("teacher:settings.instructions")}
              hint={t("teacher:settings.instructionsHint")}
              value={settings.instructions ?? ""}
              onChange={(html) => set({ instructions: html || null })}
              minHeight="sm"
              disabled={!editable("instructions")}
            />
            <Select
              label={t("teacher:settings.language")}
              hint={t("teacher:settings.languageHint")}
              value={settings.language}
              options={(["en", "ru", "kk"] as Language[]).map((l) => ({ value: l, label: t(`common:language.${l}`) }))}
              onChange={(e) => set({ language: e.target.value as Language })}
              disabled={!editable("language")}
            />
          </Group>

          <Group title={t("teacher:settings.timing")}>
            <div className="flex flex-col gap-2 rounded-[var(--radius-card)] border border-line bg-sunken/60 p-3">
              <div className="grid items-start gap-3 sm:grid-cols-[1fr_auto_1fr]">
                <DateTimePicker
                  label={t("teacher:settings.from")}
                  value={settings.availableFrom}
                  onChange={(v) => v && set({ availableFrom: v })}
                  timeZone={timeZone}
                  showZone={false}
                  required
                  disabled={!editable("availableFrom")}
                />
                <ArrowRight className="mt-9 hidden size-4 text-muted sm:block" aria-hidden="true" />
                <DateTimePicker
                  label={t("teacher:settings.until")}
                  value={settings.availableUntil}
                  onChange={(v) => v && set({ availableUntil: v })}
                  timeZone={timeZone}
                  showZone={false}
                  minUtc={settings.availableFrom}
                  required
                  error={err("availableUntil")}
                  disabled={!editable("availableUntil")}
                />
              </div>
              <p className="text-xs text-muted">
                {span ? <span className="font-medium text-fg">{t("teacher:settings.openFor", { span })} </span> : null}
                {t("common:dateTime.timeZoneHint", { zone: timeZone })}
              </p>
            </div>
            <div className="grid gap-4 sm:grid-cols-2">
              <NumberInput
                label={t("teacher:settings.duration")}
                value={settings.durationMinutes}
                onChange={(v) => set({ durationMinutes: v ?? 0 })}
                min={1}
                max={600}
                step={5}
                unit={t("teacher:settings.minutes")}
                error={err("durationMinutes")}
                disabled={!editable("durationMinutes")}
                hint={test.attemptCount > 0 ? t("teacher:settings.durationLongerOnly") : undefined}
              />
              <NumberInput
                label={t("teacher:settings.maxAttempts")}
                value={settings.maxAttempts}
                onChange={(v) => set({ maxAttempts: v ?? 0 })}
                min={1}
                max={10}
                error={err("maxAttempts")}
                disabled={!editable("maxAttempts")}
              />
              <NumberInput
                label={t("teacher:settings.passing")}
                value={settings.passingPercent}
                onChange={(v) => set({ passingPercent: v ?? 0 })}
                min={0}
                max={100}
                step={5}
                unit="%"
                error={err("passingPercent")}
                disabled={!editable("passingPercent")}
              />
            </div>
          </Group>

          <Group title={t("teacher:settings.delivery")}>
            <Switch
              checked={settings.shuffleQuestions}
              onChange={(v) => set({ shuffleQuestions: v })}
              label={t("teacher:settings.shuffleQuestions")}
              description={t("teacher:settings.shuffleQuestionsHint")}
              disabled={!editable("shuffleQuestions")}
            />
            <Switch
              checked={settings.shuffleOptions}
              onChange={(v) => set({ shuffleOptions: v })}
              label={t("teacher:settings.shuffleOptions")}
              disabled={!editable("shuffleOptions")}
            />
            <NumberInput
              label={
                <>
                  {t("teacher:settings.pool")}
                  <Help text={t("teacher:settings.poolHelp")} />
                </>
              }
              hint={t("teacher:settings.poolHint", { count: test.questionCount })}
              value={settings.questionsPerAttempt}
              onChange={(v) => set({ questionsPerAttempt: v })}
              min={1}
              max={500}
              error={err("questionsPerAttempt")}
              disabled={!editable("questionsPerAttempt")}
            />
            <RadioGroup<NavigationMode>
              legend={t("teacher:settings.navigation")}
              name="navigation"
              value={settings.navigationMode}
              onChange={(v) => editable("navigationMode") && set({ navigationMode: v })}
              orientation="horizontal"
              options={[
                {
                  value: "Free",
                  label: t("teacher:settings.navFree"),
                  description: t("teacher:settings.navFreeHint"),
                  disabled: !editable("navigationMode"),
                },
                {
                  value: "Linear",
                  label: t("teacher:settings.navLinear"),
                  description: t("teacher:settings.navLinearHint"),
                  disabled: !editable("navigationMode"),
                },
              ]}
            />
            <Select
              label={t("teacher:settings.results")}
              value={settings.resultVisibility}
              options={(["Hidden", "ScoreOnly", "ScoreAndReview"] as ResultVisibility[]).map((v) => ({
                value: v,
                label: t(`teacher:settings.visibility.${v}`),
              }))}
              onChange={(e) => set({ resultVisibility: e.target.value as ResultVisibility })}
              disabled={!editable("resultVisibility")}
            />
            <div className="flex flex-col gap-2">
              <Input
                label={
                  <>
                    {t("teacher:settings.accessCode")}
                    <Help text={t("teacher:settings.accessCodeHelp")} />
                  </>
                }
                hint={hasCode ? t("teacher:settings.accessCodeSet") : t("teacher:settings.accessCodeHint")}
                optional
                autoComplete="off"
                maxLength={32}
                value={code}
                onChange={(e) => setCode(e.target.value.trim())}
                error={
                  code && !codeValid
                    ? fieldErrorMessage({ field: "accessCode", code: "ACCESS_CODE_FORMAT" })
                    : err("accessCode")
                }
                disabled={!editable("accessCode")}
                className="font-mono"
              />
              <div className="flex flex-wrap gap-2">
                <Button
                  variant="secondary"
                  size="sm"
                  disabled={!codeValid || !editable("accessCode")}
                  onClick={() => {
                    set({ accessCode: code, removeAccessCode: false });
                    setCode("");
                  }}
                >
                  {hasCode ? t("teacher:settings.changeAccessCode") : t("teacher:settings.setAccessCode")}
                </Button>
                {hasCode && editable("accessCode") ? (
                  <Button variant="ghost" size="sm" onClick={() => set({ accessCode: null, removeAccessCode: true })}>
                    {t("teacher:settings.removeAccessCode")}
                  </Button>
                ) : null}
              </div>
            </div>
          </Group>

          {settings.kind !== "Practice" ? (
            <Group title={t("sessions:settings.title")}>
              <SessionNetworkSettings
                requireSession={settings.requireSession}
                networkIds={settings.allowedNetworkIds}
                onChange={(patch) => set(patch)}
                disabled={!editable("requireSession")}
              />
            </Group>
          ) : null}

          {settings.kind !== "Practice" ? (
            <section
              aria-labelledby="anti-cheat-title"
              className="flex flex-col gap-4 rounded-[var(--radius-card)] border border-primary/30 bg-brand-50 p-4 dark:bg-primary/10"
            >
              <h3 id="anti-cheat-title" className="flex items-center gap-2 text-sm font-semibold text-fg">
                <ShieldCheck className="size-5 text-primary" aria-hidden="true" />
                {t("teacher:settings.anti.title")}
              </h3>
              <p className="text-sm text-fg">{summary}</p>
              <RadioGroup<ViolationMode>
                legend={t("teacher:settings.anti.mode")}
                name="violation-mode"
                value={a.violationMode}
                onChange={(v) => editable("antiCheat") && setAnti({ violationMode: v })}
                options={[
                  {
                    value: "TerminateImmediately",
                    label: t("teacher:settings.anti.terminate"),
                    disabled: !editable("antiCheat"),
                  },
                  {
                    value: "WarnThenTerminate",
                    label: t("teacher:settings.anti.warn"),
                    disabled: !editable("antiCheat"),
                  },
                ]}
              />
              {a.violationMode === "WarnThenTerminate" ? (
                <NumberInput
                  label={t("teacher:settings.anti.maxWarnings")}
                  value={a.maxWarnings}
                  onChange={(v) => setAnti({ maxWarnings: v ?? 0 })}
                  min={1}
                  max={3}
                  error={err("antiCheat.maxWarnings")}
                  disabled={!editable("antiCheat")}
                />
              ) : null}
              <Switch
                checked={a.requireFullscreen}
                onChange={(v) => setAnti({ requireFullscreen: v })}
                label={t("teacher:settings.anti.fullscreen")}
                disabled={!editable("antiCheat")}
              />
              <div className="flex flex-col gap-1.5">
                <label htmlFor="blur-tolerance" className="text-sm font-medium text-fg">
                  {t("teacher:settings.anti.blur")}
                  <Help text={t("teacher:settings.anti.blurHelp")} />
                </label>
                <div className="flex items-center gap-3">
                  <input
                    id="blur-tolerance"
                    type="range"
                    min={0}
                    max={5000}
                    step={100}
                    value={a.blurToleranceMs}
                    disabled={!editable("antiCheat")}
                    onChange={(e) => setAnti({ blurToleranceMs: Number(e.target.value) })}
                    aria-describedby="blur-tolerance-hint"
                    className="flex-1 accent-[var(--color-primary)]"
                  />
                  <output htmlFor="blur-tolerance" className="w-20 text-right font-mono text-sm tabular-nums">
                    {(a.blurToleranceMs / 1000).toLocaleString(undefined, { minimumFractionDigits: 1 })} s
                  </output>
                </div>
                <p id="blur-tolerance-hint" className="text-xs text-muted">
                  {t("teacher:settings.anti.blurHint")}
                </p>
              </div>
              <Switch
                checked={a.blockClipboard}
                onChange={(v) => setAnti({ blockClipboard: v })}
                label={t("teacher:settings.anti.clipboard")}
                disabled={!editable("antiCheat")}
              />
              <Switch
                checked={a.blockExtendedDisplay}
                onChange={(v) => setAnti({ blockExtendedDisplay: v })}
                label={t("teacher:settings.anti.extended")}
                description={t("teacher:settings.anti.extendedHint")}
                disabled={!editable("antiCheat")}
              />
              <NumberInput
                label={
                  <>
                    {t("teacher:settings.anti.heartbeat")}
                    <Help text={t("teacher:settings.anti.heartbeatHelp")} />
                  </>
                }
                value={a.heartbeatTimeoutSeconds}
                onChange={(v) => setAnti({ heartbeatTimeoutSeconds: v ?? 0 })}
                min={10}
                max={120}
                step={5}
                unit={t("teacher:builder.seconds")}
                error={err("antiCheat.heartbeatTimeoutSeconds")}
                disabled={!editable("antiCheat")}
              />
            </section>
          ) : (
            <p className="rounded-[var(--radius-card)] border border-line bg-sunken px-4 py-3 text-sm text-muted">
              {t("sessions:kind.practiceNoLockdown")}
            </p>
          )}
        </div>
      </Drawer>
      <Modal
        open={conflict}
        onClose={() => undefined}
        dismissible={false}
        size="sm"
        title={t("teacher:builder.conflictTitle")}
        description={t("teacher:settings.conflictText")}
        footer={
          <>
            <Button variant="secondary" onClick={() => void resolveConflict(false)}>
              {t("teacher:builder.reload")}
            </Button>
            <Button variant="danger" onClick={() => void resolveConflict(true)}>
              {t("teacher:builder.overwrite")}
            </Button>
          </>
        }
      >
        <p className="text-sm text-muted">{t("teacher:builder.conflictHint")}</p>
      </Modal>
    </>
  );
}
