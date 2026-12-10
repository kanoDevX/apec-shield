import "./locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  AlertTriangle,
  Archive,
  Building2,
  CalendarRange,
  Clock,
  Flag,
  GraduationCap,
  Mail,
  Network as NetworkIcon,
  Pencil,
  Plus,
  Sparkles,
  Trash2,
} from "lucide-react";
import { type ReactNode, useState } from "react";
import { useTranslation } from "react-i18next";
import { useSearchParams } from "react-router";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Checkbox, Switch } from "@/components/ui/Choice";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { bandRanges, type BandProblem, type GradeBand, type GradingScale, validateBands } from "@/features/records/api";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";

import {
  type AcademicYear,
  type FeatureFlag,
  isBin,
  missingCollegeDetails,
  type Network,
  parseCidrs,
  type Semester,
  type SemesterTerm,
  type Setting,
  SETTING_KEYS,
  settingsApi,
  settingsKeys,
  useSettingsList,
} from "./api";

/** Setting keys come from the server, so their labels are looked up by a key built at run time. */
type LooseT = (key: string, options?: Record<string, unknown>) => string;
const loose = (t: unknown) => t as LooseT;

const SECTIONS = ["college", "grading", "calendar", "networks", "retention", "email", "ai", "features"] as const;
type Section = (typeof SECTIONS)[number];
const SECTION_ICON: Record<Section, typeof Building2> = {
  college: Building2,
  grading: GraduationCap,
  calendar: CalendarRange,
  networks: NetworkIcon,
  retention: Clock,
  email: Mail,
  ai: Sparkles,
  features: Flag,
};
const AI_FLAGS = ["AiQuestionGeneration", "AiTranslation", "AiQualityReview", "AiEssayAssist"] as const;

/**
 * `/admin/settings` (R9): a section menu on the left; each row has the label and description on the left
 * and the value with "Edit" on the right.
 */
export function SettingsPage() {
  const { t } = useTranslation("settings");
  const [params, setParams] = useSearchParams();
  const requested = params.get("section") as Section | null;
  const section: Section = requested && SECTIONS.includes(requested) ? requested : "college";
  const settings = useSettingsList();
  const missing = settings.data ? missingCollegeDetails(settings.data) : [];

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t("title")} description={t("description")} />
      <div className="grid gap-6 lg:grid-cols-[14rem_minmax(0,1fr)]">
        <nav aria-label={t("sections")} className="lg:sticky lg:top-24 lg:self-start">
          <ul className="flex gap-1 overflow-x-auto lg:flex-col">
            {SECTIONS.map((s) => {
              const Icon = SECTION_ICON[s];
              return (
                <li key={s}>
                  <button
                    type="button"
                    aria-current={s === section ? "page" : undefined}
                    onClick={() => setParams(s === "college" ? {} : { section: s }, { replace: true })}
                    className={cn(
                      "flex w-full items-center gap-2.5 rounded-[var(--radius-control)] px-3 py-2 text-left text-sm whitespace-nowrap transition-colors",
                      s === section
                        ? "bg-primary/10 font-medium text-primary"
                        : "text-muted hover:bg-sunken hover:text-fg",
                    )}
                  >
                    <Icon className="size-4 shrink-0" aria-hidden="true" />
                    <span className="flex-1">{t(`section.${s}`)}</span>
                    {s === "college" && missing.length ? (
                      <AlertTriangle
                        className="size-4 text-warning"
                        aria-label={t("college.missingBadge")}
                        role="img"
                      />
                    ) : null}
                  </button>
                </li>
              );
            })}
          </ul>
        </nav>
        <section aria-labelledby="settings-section" className="min-w-0">
          <h2 id="settings-section" className="mb-4 text-lg font-semibold text-fg">
            {t(`section.${section}`)}
          </h2>
          {settings.isError ? (
            <ErrorState message={describeError(settings.error).message} onRetry={() => void settings.refetch()} />
          ) : !settings.data ? (
            <Skeleton className="h-64" />
          ) : section === "college" ? (
            <CollegeSection settings={settings.data} missing={missing} />
          ) : section === "grading" ? (
            <GradingSection />
          ) : section === "calendar" ? (
            <CalendarSection />
          ) : section === "networks" ? (
            <NetworksSection />
          ) : section === "retention" ? (
            <SettingRows settings={settings.data} keys={[...SETTING_KEYS.retention, ...SETTING_KEYS.exam]} />
          ) : section === "email" ? (
            <EmailSection settings={settings.data} />
          ) : section === "ai" ? (
            <AiSection settings={settings.data} />
          ) : (
            <FeaturesSection />
          )}
        </section>
      </div>
    </div>
  );
}

/* ---------------- rows ---------------- */

function Row({
  label,
  description,
  value,
  action,
}: {
  label: ReactNode;
  description?: ReactNode;
  value: ReactNode;
  action?: ReactNode;
}) {
  return (
    <li className="flex flex-col gap-2 py-4 sm:flex-row sm:items-center sm:gap-6">
      <div className="min-w-0 flex-1">
        <p className="text-sm font-medium text-fg">{label}</p>
        {description ? <p className="text-sm text-muted">{description}</p> : null}
      </div>
      <div className="flex items-center gap-3 sm:max-w-[50%] sm:justify-end">
        <div className="min-w-0 text-sm text-fg">{value}</div>
        {action}
      </div>
    </li>
  );
}

function Rows({ children }: { children: ReactNode }) {
  return <ul className="card divide-y divide-line px-5">{children}</ul>;
}

function settingValue(t: (k: string) => string, s: Setting): ReactNode {
  if (s.kind === "Boolean") return s.value === "true" ? t("settings:on") : t("settings:off");
  if (!s.value) return <span className="text-muted">{t("settings:notSet")}</span>;
  return <span className="break-words">{s.value}</span>;
}

function useSaveSetting() {
  const { t } = useTranslation("settings");
  const toast = useToast();
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ key, value }: { key: string; value: string | null }) => settingsApi.saveSetting(key, value),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: settingsKeys.settings() });
      void queryClient.invalidateQueries({ queryKey: settingsKeys.about() });
      toast.show({ title: t("saved"), tone: "success" });
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
}

/** Text / number / email / BIN / time-zone settings with an Edit dialog; booleans get a switch. */
function SettingRows({ settings, keys }: { settings: readonly Setting[]; keys: readonly string[] }) {
  const { t } = useTranslation("settings");
  const save = useSaveSetting();
  const [editing, setEditing] = useState<Setting | null>(null);
  const rows = keys.map((k) => settings.find((s) => s.key === k)).filter((s): s is Setting => !!s);
  return (
    <>
      <Rows>
        {rows.map((s) => (
          <Row
            key={s.key}
            label={loose(t)(`keys.${s.key}.label`)}
            description={loose(t)(`keys.${s.key}.text`)}
            value={
              s.kind === "Boolean" ? (
                <Switch
                  checked={s.value === "true"}
                  disabled={save.isPending}
                  onChange={(v) => save.mutate({ key: s.key, value: v ? "true" : "false" })}
                  label={<span className="sr-only">{loose(t)(`keys.${s.key}.label`)}</span>}
                />
              ) : (
                settingValue(loose(t), s)
              )
            }
            action={
              s.kind === "Boolean" ? null : (
                <Button
                  variant="secondary"
                  size="sm"
                  leftIcon={<Pencil className="size-3.5" aria-hidden="true" />}
                  onClick={() => setEditing(s)}
                >
                  {t("edit")}
                  <span className="sr-only">: {loose(t)(`keys.${s.key}.label`)}</span>
                </Button>
              )
            }
          />
        ))}
      </Rows>
      {editing ? <EditSettingDialog setting={editing} onClose={() => setEditing(null)} /> : null}
    </>
  );
}

const TIME_ZONES = [
  "Asia/Almaty",
  "Asia/Aqtobe",
  "Asia/Aqtau",
  "Asia/Atyrau",
  "Asia/Oral",
  "Asia/Qostanay",
  "Asia/Qyzylorda",
];

function EditSettingDialog({ setting, onClose }: { setting: Setting; onClose: () => void }) {
  const { t } = useTranslation(["settings", "common"]);
  const save = useSaveSetting();
  const [value, setValue] = useState(setting.value);
  const error =
    setting.kind === "Bin" && value.trim() && !isBin(value)
      ? t("settings:college.binInvalid")
      : setting.kind === "Email" && value.trim() && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value.trim())
        ? t("settings:emailInvalid")
        : undefined;
  const label = loose(t)(`settings:keys.${setting.key}.label`);
  return (
    <Modal
      open
      onClose={onClose}
      title={label}
      description={loose(t)(`settings:keys.${setting.key}.text`)}
      footer={
        <>
          {!setting.isDefault ? (
            <Button
              variant="ghost"
              className="mr-auto"
              onClick={() => save.mutate({ key: setting.key, value: null }, { onSuccess: onClose })}
            >
              {t("settings:reset")}
            </Button>
          ) : null}
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            loading={save.isPending}
            disabled={!!error}
            onClick={() => save.mutate({ key: setting.key, value: value.trim() }, { onSuccess: onClose })}
          >
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      {setting.kind === "Number" ? (
        <NumberInput
          label={label}
          value={value === "" ? null : Number(value)}
          onChange={(v) => setValue(v === null ? "" : String(v))}
          min={0}
          step={1}
        />
      ) : setting.kind === "TimeZone" ? (
        <Select
          label={label}
          value={value}
          onChange={(e) => setValue(e.target.value)}
          options={TIME_ZONES.map((z) => ({ value: z, label: z }))}
          placeholder={t("settings:notSet")}
        />
      ) : setting.key === "College.Address" ? (
        <Textarea label={label} rows={3} value={value} onChange={(e) => setValue(e.target.value)} maxLength={500} />
      ) : (
        <Input
          label={label}
          value={value}
          error={error}
          inputMode={setting.kind === "Bin" ? "numeric" : undefined}
          type={setting.kind === "Email" ? "email" : "text"}
          onChange={(e) => setValue(e.target.value)}
        />
      )}
      {setting.default ? (
        <p className="mt-3 text-xs text-muted">{t("settings:defaultValue", { value: setting.default })}</p>
      ) : null}
    </Modal>
  );
}

/* ---------------- sections ---------------- */

function CollegeSection({ settings, missing }: { settings: readonly Setting[]; missing: readonly string[] }) {
  const { t } = useTranslation("settings");
  return (
    <div className="flex flex-col gap-4">
      {missing.length ? (
        <p
          role="status"
          className="flex items-start gap-2 rounded-[var(--radius-control)] bg-warning/10 px-4 py-3 text-sm text-fg"
        >
          <AlertTriangle className="mt-0.5 size-4 shrink-0 text-warning" aria-hidden="true" />
          <span>
            {t("college.missing")}{" "}
            <span className="font-medium">{missing.map((k) => loose(t)(`keys.${k}.label`)).join(", ")}</span>
          </span>
        </p>
      ) : null}
      <Rows>
        <Row
          label={t("college.logo")}
          description={t("college.logoText")}
          value={<img src="/apec.svg" alt={t("college.logoAlt")} className="h-10 w-auto" />}
        />
      </Rows>
      <SettingRows settings={settings} keys={SETTING_KEYS.college} />
    </div>
  );
}

function EmailSection({ settings }: { settings: readonly Setting[] }) {
  const { t } = useTranslation("settings");
  return (
    <div className="flex flex-col gap-4">
      <SettingRows settings={settings} keys={SETTING_KEYS.email} />
      <FlagRows names={["EmailNotifications"]} />
      <p className="text-sm text-muted">{t("email.smtpNote")}</p>
      <EmailTestButton />
    </div>
  );
}

/** Sends a test e-mail to the signed-in admin's own address, to check the SMTP configuration. */
function EmailTestButton() {
  const { t } = useTranslation("settings");
  const toast = useToast();
  const send = useMutation({
    mutationFn: settingsApi.sendTestEmail,
    onSuccess: (r) => toast.show({ title: t("email.testSent", { to: r.sentTo }), tone: "success" }),
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  return (
    <div>
      <Button variant="secondary" loading={send.isPending} onClick={() => send.mutate()}>
        {t("email.testButton")}
      </Button>
    </div>
  );
}

function AiSection({ settings }: { settings: readonly Setting[] }) {
  const { t } = useTranslation("settings");
  return (
    <div className="flex flex-col gap-4">
      <SettingRows settings={settings} keys={SETTING_KEYS.ai} />
      <FlagRows names={AI_FLAGS} />
      <p className="flex items-start gap-2 rounded-[var(--radius-control)] bg-sunken px-4 py-3 text-sm text-muted">
        <Sparkles className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
        {t("ai.privacy")}
      </p>
    </div>
  );
}

function FeaturesSection() {
  return <FlagRows />;
}

function FlagRows({ names }: { names?: readonly string[] }) {
  const { t } = useTranslation("settings");
  const toast = useToast();
  const queryClient = useQueryClient();
  const flags = useQuery({ queryKey: settingsKeys.features(), queryFn: settingsApi.features });
  const [confirmEssay, setConfirmEssay] = useState(false);
  const save = useMutation({
    mutationFn: ({ name, enabled }: { name: string; enabled: boolean }) => settingsApi.saveFeature(name, enabled),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: settingsKeys.features() });
      void queryClient.invalidateQueries({ queryKey: ["features"] });
      toast.show({ title: t("saved"), tone: "success" });
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  if (flags.isPending) return <Skeleton className="h-32" />;
  if (flags.isError)
    return <ErrorState message={describeError(flags.error).message} onRetry={() => void flags.refetch()} />;
  const rows: FeatureFlag[] = names ? flags.data.filter((f) => names.includes(f.name)) : flags.data;
  return (
    <>
      <Rows>
        {rows.map((f) => (
          <Row
            key={f.name}
            label={t(`flags.${f.name}.label`, { defaultValue: f.name })}
            description={t(`flags.${f.name}.text`, { defaultValue: "" })}
            value={
              <span className="flex items-center gap-3">
                {f.enabled !== f.default ? <Badge tone="info">{t("changed")}</Badge> : null}
                <Switch
                  checked={f.enabled}
                  disabled={save.isPending}
                  onChange={(v) =>
                    f.name === "AiEssayAssist" && v ? setConfirmEssay(true) : save.mutate({ name: f.name, enabled: v })
                  }
                  label={<span className="sr-only">{t(`flags.${f.name}.label`, { defaultValue: f.name })}</span>}
                />
              </span>
            }
          />
        ))}
      </Rows>
      <ConfirmDialog
        open={confirmEssay}
        onClose={() => setConfirmEssay(false)}
        tone="primary"
        title={t("ai.essayTitle")}
        message={t("ai.essayWarning")}
        confirmLabel={t("ai.essayConfirm")}
        onConfirm={() => {
          save.mutate({ name: "AiEssayAssist", enabled: true });
          setConfirmEssay(false);
        }}
      />
    </>
  );
}

/* ---------------- grading scales ---------------- */

function GradingSection() {
  const { t } = useTranslation("settings");
  const toast = useToast();
  const queryClient = useQueryClient();
  const scales = useQuery({ queryKey: settingsKeys.scales(), queryFn: settingsApi.scales });
  const [editing, setEditing] = useState<GradingScale | "new" | null>(null);
  const [removing, setRemoving] = useState<GradingScale | null>(null);
  if (scales.isPending) return <Skeleton className="h-40" />;
  if (scales.isError)
    return <ErrorState message={describeError(scales.error).message} onRetry={() => void scales.refetch()} />;
  return (
    <div className="flex flex-col gap-4">
      <Rows>
        {scales.data.map((s) => (
          <Row
            key={s.id}
            label={
              <span className="flex items-center gap-2">
                {s.name}
                {s.isDefault ? <Badge tone="brand">{t("grading.default")}</Badge> : null}
              </span>
            }
            description={t("grading.summary", { bands: s.bands.length, modules: s.moduleCount })}
            value={
              <span className="font-mono text-xs text-muted">
                {[...s.bands]
                  .sort((a, b) => b.minPercent - a.minPercent)
                  .map((b) => b.letter)
                  .join(" · ")}
              </span>
            }
            action={
              <span className="flex gap-1">
                <IconButton
                  label={t("grading.editName", { name: s.name })}
                  icon={<Pencil />}
                  onClick={() => setEditing(s)}
                />
                <IconButton
                  label={t("grading.removeName", { name: s.name })}
                  icon={<Trash2 />}
                  disabled={s.isDefault || s.moduleCount > 0}
                  onClick={() => setRemoving(s)}
                />
              </span>
            }
          />
        ))}
      </Rows>
      <Button
        variant="secondary"
        className="self-start"
        leftIcon={<Plus className="size-4" aria-hidden="true" />}
        onClick={() => setEditing("new")}
      >
        {t("grading.add")}
      </Button>
      {editing ? <ScaleDialog scale={editing === "new" ? null : editing} onClose={() => setEditing(null)} /> : null}
      <ConfirmDialog
        open={!!removing}
        onClose={() => setRemoving(null)}
        title={t("grading.removeTitle")}
        message={t("grading.removeText", { name: removing?.name ?? "" })}
        confirmLabel={t("remove")}
        onConfirm={async () => {
          if (!removing) return;
          try {
            await settingsApi.deleteScale(removing.id);
            void queryClient.invalidateQueries({ queryKey: settingsKeys.scales() });
            toast.show({ title: t("removed"), tone: "success" });
          } catch (e) {
            toast.show({ title: describeError(e).message, tone: "danger" });
          }
          setRemoving(null);
        }}
      />
    </div>
  );
}

/** Kazakhstan's standard credit-system scale, the starting point for a new scale. */
export const KZ_BANDS: GradeBand[] = [
  { minPercent: 95, letter: "A", gpa: 4, traditional: 5 },
  { minPercent: 90, letter: "A-", gpa: 3.67, traditional: 5 },
  { minPercent: 85, letter: "B+", gpa: 3.33, traditional: 4 },
  { minPercent: 80, letter: "B", gpa: 3, traditional: 4 },
  { minPercent: 75, letter: "B-", gpa: 2.67, traditional: 4 },
  { minPercent: 70, letter: "C+", gpa: 2.33, traditional: 3 },
  { minPercent: 65, letter: "C", gpa: 2, traditional: 3 },
  { minPercent: 60, letter: "C-", gpa: 1.67, traditional: 3 },
  { minPercent: 55, letter: "D+", gpa: 1.33, traditional: 3 },
  { minPercent: 50, letter: "D", gpa: 1, traditional: 3 },
  { minPercent: 0, letter: "F", gpa: 0, traditional: 2 },
];

function ScaleDialog({ scale, onClose }: { scale: GradingScale | null; onClose: () => void }) {
  const { t } = useTranslation(["settings", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [name, setName] = useState(scale?.name ?? "");
  const [isDefault, setIsDefault] = useState(scale?.isDefault ?? false);
  const [bands, setBands] = useState<GradeBand[]>(() =>
    [...(scale?.bands ?? KZ_BANDS)].sort((a, b) => b.minPercent - a.minPercent),
  );
  const problems = validateBands(bands);
  const rowProblem = (i: number): BandProblem | undefined => problems.find((p) => p.index === i)?.problem;
  const general = problems.filter((p) => p.index === null);
  const save = useMutation({
    mutationFn: () => settingsApi.saveScale(scale?.id ?? null, { name: name.trim(), bands, isDefault }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: settingsKeys.scales() });
      toast.show({ title: t("settings:saved"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  const set = (i: number, patch: Partial<GradeBand>) =>
    setBands((b) => b.map((x, j) => (j === i ? { ...x, ...patch } : x)));

  return (
    <Modal
      open
      onClose={onClose}
      size="xl"
      title={scale ? t("settings:grading.editTitle") : t("settings:grading.addTitle")}
      description={t("settings:grading.dialogText")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button loading={save.isPending} disabled={problems.length > 0 || !name.trim()} onClick={() => save.mutate()}>
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <Input
          label={t("settings:grading.name")}
          value={name}
          maxLength={100}
          onChange={(e) => setName(e.target.value)}
        />
        <Checkbox
          checked={isDefault}
          onChange={(e) => setIsDefault(e.target.checked)}
          label={t("settings:grading.makeDefault")}
        />
        <table className="w-full table-fixed text-sm">
          <caption className="sr-only">{t("settings:grading.bands")}</caption>
          <thead className="text-left text-xs text-muted">
            <tr>
              <th scope="col" className="w-[24%] pb-2 font-medium">
                {t("settings:grading.from")}
              </th>
              <th scope="col" className="w-[14%] pb-2 font-medium">
                {t("settings:grading.to")}
              </th>
              <th scope="col" className="w-[18%] pb-2 font-medium">
                {t("settings:grading.letter")}
              </th>
              <th scope="col" className="w-[18%] pb-2 font-medium">
                {t("settings:grading.gpa")}
              </th>
              <th scope="col" className="w-[16%] pb-2 font-medium">
                {t("settings:grading.traditional")}
              </th>
              <th scope="col" className="w-[10%] pb-2">
                <span className="sr-only">{t("settings:remove")}</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {bands.map((b, i) => {
              const to = bandRanges(bands).find((r) => r.band === b)?.to ?? 100;
              const problem = rowProblem(i);
              return (
                <tr key={i} className={cn(problem && "bg-danger/5")}>
                  <td className="py-1 pr-2">
                    <NumberInput
                      compact
                      label={t("settings:grading.fromFor", { n: i + 1 })}
                      value={b.minPercent}
                      onChange={(v) => set(i, { minPercent: v ?? 0 })}
                      min={0}
                      max={100}
                      decimals={2}
                      unit="%"
                    />
                  </td>
                  <td className="py-1 pr-2 tabular-nums text-muted">{`< ${to}%`}</td>
                  <td className="py-1 pr-2">
                    <Input
                      label={t("settings:grading.letterFor", { n: i + 1 })}
                      hideLabel
                      value={b.letter}
                      maxLength={5}
                      onChange={(e) => set(i, { letter: e.target.value })}
                    />
                  </td>
                  <td className="py-1 pr-2">
                    <NumberInput
                      compact
                      label={t("settings:grading.gpaFor", { n: i + 1 })}
                      value={b.gpa}
                      onChange={(v) => set(i, { gpa: v ?? 0 })}
                      min={0}
                      max={5}
                      decimals={2}
                    />
                  </td>
                  <td className="py-1 pr-2">
                    <NumberInput
                      compact
                      label={t("settings:grading.traditionalFor", { n: i + 1 })}
                      value={b.traditional}
                      onChange={(v) => set(i, { traditional: v ?? 1 })}
                      min={1}
                      max={5}
                    />
                  </td>
                  <td className="py-1 text-right">
                    <IconButton
                      label={t("settings:grading.removeBand", { n: i + 1 })}
                      icon={<Trash2 />}
                      disabled={bands.length <= 2}
                      onClick={() => setBands((x) => x.filter((_, j) => j !== i))}
                    />
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
        <Button
          variant="ghost"
          size="sm"
          className="self-start"
          leftIcon={<Plus className="size-4" aria-hidden="true" />}
          disabled={bands.length >= 20}
          onClick={() => setBands((x) => [...x, { minPercent: 0, letter: "", gpa: 0, traditional: 2 }])}
        >
          {t("settings:grading.addBand")}
        </Button>
        {problems.length ? (
          <ul
            role="alert"
            className="flex flex-col gap-1 rounded-[var(--radius-control)] bg-danger/5 px-4 py-3 text-sm text-danger"
          >
            {[...general, ...problems.filter((p) => p.index !== null)].map((p, i) => (
              <li key={i}>
                {p.index === null
                  ? t(`settings:grading.problems.${p.problem}`)
                  : t("settings:grading.rowProblem", {
                      n: p.index + 1,
                      problem: t(`settings:grading.problems.${p.problem}`),
                    })}
              </li>
            ))}
          </ul>
        ) : (
          <ScalePreview bands={bands} />
        )}
      </div>
    </Modal>
  );
}

/** Live preview: the bands as one bar from 0 to 100 %. */
function ScalePreview({ bands }: { bands: readonly GradeBand[] }) {
  const { t } = useTranslation("settings");
  const ranges = bandRanges(bands);
  return (
    <figure aria-label={t("grading.preview")} className="flex flex-col gap-2">
      <figcaption className="text-xs font-medium text-muted">{t("grading.preview")}</figcaption>
      <div className="flex h-9 overflow-hidden rounded-[var(--radius-control)] border border-line">
        {ranges.map(({ band, to }, i) => (
          <div
            key={i}
            title={`${band.minPercent}–${to}%: ${band.letter}`}
            className="flex items-center justify-center border-r border-line text-xs font-semibold last:border-r-0"
            style={{
              width: `${Math.max(to - band.minPercent, 0)}%`,
              background: `color-mix(in oklab, var(--color-primary) ${Math.round((band.gpa / 4) * 70) + 8}%, transparent)`,
            }}
          >
            {to - band.minPercent >= 4 ? band.letter : ""}
          </div>
        ))}
      </div>
    </figure>
  );
}

/* ---------------- calendar ---------------- */

function CalendarSection() {
  const { t } = useTranslation("settings");
  const toast = useToast();
  const queryClient = useQueryClient();
  const years = useQuery({ queryKey: settingsKeys.years(), queryFn: settingsApi.years });
  const [yearDialog, setYearDialog] = useState<AcademicYear | "new" | null>(null);
  const [semesterDialog, setSemesterDialog] = useState<{ year: AcademicYear; semester: Semester | null } | null>(null);
  const [archiving, setArchiving] = useState<Semester | null>(null);
  const refresh = () => void queryClient.invalidateQueries({ queryKey: settingsKeys.years() });
  if (years.isPending) return <Skeleton className="h-40" />;
  if (years.isError)
    return <ErrorState message={describeError(years.error).message} onRetry={() => void years.refetch()} />;
  return (
    <div className="flex flex-col gap-4">
      {years.data.map((y) => (
        <div key={y.id} className="card px-5 py-4">
          <div className="flex flex-wrap items-center gap-3">
            <p className="mr-auto font-semibold text-fg">
              {y.name}{" "}
              <span className="font-normal text-muted tabular-nums">
                · {y.startsOn} – {y.endsOn}
              </span>
            </p>
            <IconButton
              label={t("calendar.editYear", { name: y.name })}
              icon={<Pencil />}
              onClick={() => setYearDialog(y)}
            />
            <Button
              variant="ghost"
              size="sm"
              leftIcon={<Plus className="size-4" aria-hidden="true" />}
              onClick={() => setSemesterDialog({ year: y, semester: null })}
            >
              {t("calendar.addSemester")}
            </Button>
          </div>
          <ul className="mt-2 divide-y divide-line">
            {y.semesters.map((s) => (
              <li key={s.id} className="flex flex-wrap items-center gap-3 py-2.5 text-sm">
                <span className="mr-auto">
                  <span className="font-medium text-fg">{s.name}</span>{" "}
                  <span className="text-muted tabular-nums">
                    {s.startsOn} – {s.endsOn} · {t("calendar.modules", { count: s.moduleCount })}
                  </span>
                </span>
                {s.isCurrent ? (
                  <Badge tone="success" dot>
                    {t("calendar.current")}
                  </Badge>
                ) : null}
                {s.isArchived ? <Badge icon={Archive}>{t("calendar.archived")}</Badge> : null}
                <IconButton
                  label={t("calendar.editSemester", { name: s.name })}
                  icon={<Pencil />}
                  onClick={() => setSemesterDialog({ year: y, semester: s })}
                />
                {!s.isArchived ? (
                  <IconButton
                    label={t("calendar.archiveName", { name: s.name })}
                    icon={<Archive />}
                    onClick={() => setArchiving(s)}
                  />
                ) : null}
              </li>
            ))}
          </ul>
        </div>
      ))}
      <Button
        variant="secondary"
        className="self-start"
        leftIcon={<Plus className="size-4" aria-hidden="true" />}
        onClick={() => setYearDialog("new")}
      >
        {t("calendar.addYear")}
      </Button>
      {yearDialog ? (
        <YearDialog
          year={yearDialog === "new" ? null : yearDialog}
          onClose={() => setYearDialog(null)}
          onSaved={refresh}
        />
      ) : null}
      {semesterDialog ? (
        <SemesterDialog {...semesterDialog} onClose={() => setSemesterDialog(null)} onSaved={refresh} />
      ) : null}
      <ConfirmDialog
        open={!!archiving}
        onClose={() => setArchiving(null)}
        title={t("calendar.archiveTitle", { name: archiving?.name ?? "" })}
        message={t("calendar.archiveText")}
        confirmLabel={t("calendar.archive")}
        onConfirm={async () => {
          if (!archiving) return;
          try {
            const r = await settingsApi.archiveSemester(archiving.id);
            refresh();
            toast.show({ title: t("calendar.archivedDone", { count: r.archivedModules }), tone: "success" });
          } catch (e) {
            toast.show({ title: describeError(e).message, tone: "danger" });
          }
          setArchiving(null);
        }}
      />
    </div>
  );
}

function DateRangeFields({
  start,
  end,
  onStart,
  onEnd,
}: {
  start: string;
  end: string;
  onStart: (v: string) => void;
  onEnd: (v: string) => void;
}) {
  const { t } = useTranslation("settings");
  const bad = !!start && !!end && end <= start;
  return (
    <div className="grid gap-3 sm:grid-cols-2">
      <Input type="date" label={t("calendar.starts")} value={start} onChange={(e) => onStart(e.target.value)} />
      <Input
        type="date"
        label={t("calendar.ends")}
        value={end}
        error={bad ? t("calendar.endBeforeStart") : undefined}
        onChange={(e) => onEnd(e.target.value)}
      />
    </div>
  );
}

function YearDialog({
  year,
  onClose,
  onSaved,
}: {
  year: AcademicYear | null;
  onClose: () => void;
  onSaved: () => void;
}) {
  const { t } = useTranslation(["settings", "common"]);
  const toast = useToast();
  const [name, setName] = useState(year?.name ?? "");
  const [start, setStart] = useState(year?.startsOn ?? "");
  const [end, setEnd] = useState(year?.endsOn ?? "");
  const save = useMutation({
    mutationFn: () => settingsApi.saveYear(year?.id ?? null, { name: name.trim(), startsOn: start, endsOn: end }),
    onSuccess: () => {
      onSaved();
      toast.show({ title: t("settings:saved"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  return (
    <Modal
      open
      onClose={onClose}
      title={year ? t("settings:calendar.editYearTitle") : t("settings:calendar.addYear")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            loading={save.isPending}
            disabled={!name.trim() || !start || !end || end <= start}
            onClick={() => save.mutate()}
          >
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <Input
          label={t("settings:calendar.yearName")}
          hint={t("settings:calendar.yearNameHint")}
          value={name}
          onChange={(e) => setName(e.target.value)}
        />
        <DateRangeFields start={start} end={end} onStart={setStart} onEnd={setEnd} />
      </div>
    </Modal>
  );
}

function SemesterDialog({
  year,
  semester,
  onClose,
  onSaved,
}: {
  year: AcademicYear;
  semester: Semester | null;
  onClose: () => void;
  onSaved: () => void;
}) {
  const { t } = useTranslation(["settings", "common"]);
  const toast = useToast();
  const [term, setTerm] = useState<SemesterTerm>(semester?.term ?? "Autumn");
  const [name, setName] = useState(semester?.name ?? "");
  const [start, setStart] = useState(semester?.startsOn ?? "");
  const [end, setEnd] = useState(semester?.endsOn ?? "");
  const outside = !!start && !!end && (start < year.startsOn || end > year.endsOn);
  const save = useMutation({
    mutationFn: () =>
      settingsApi.saveSemester(semester?.id ?? null, {
        academicYearId: year.id,
        term,
        name: name.trim(),
        startsOn: start,
        endsOn: end,
      }),
    onSuccess: () => {
      onSaved();
      toast.show({ title: t("settings:saved"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  return (
    <Modal
      open
      onClose={onClose}
      title={semester ? t("settings:calendar.editSemesterTitle") : t("settings:calendar.addSemester")}
      description={year.name}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            loading={save.isPending}
            disabled={!name.trim() || !start || !end || end <= start || outside}
            onClick={() => save.mutate()}
          >
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <Select
          label={t("settings:calendar.term")}
          value={term}
          onChange={(e) => setTerm(e.target.value as SemesterTerm)}
          options={(["Autumn", "Spring"] as const).map((x) => ({ value: x, label: t(`settings:calendar.terms.${x}`) }))}
        />
        <Input label={t("settings:calendar.semesterName")} value={name} onChange={(e) => setName(e.target.value)} />
        <DateRangeFields start={start} end={end} onStart={setStart} onEnd={setEnd} />
        {outside ? (
          <p role="alert" className="text-sm text-danger">
            {t("settings:calendar.outsideYear")}
          </p>
        ) : null}
      </div>
    </Modal>
  );
}

/* ---------------- networks ---------------- */

function NetworksSection() {
  const { t } = useTranslation("settings");
  const toast = useToast();
  const queryClient = useQueryClient();
  const networks = useQuery({ queryKey: settingsKeys.networks(), queryFn: settingsApi.networks });
  const [editing, setEditing] = useState<Network | "new" | null>(null);
  const [removing, setRemoving] = useState<Network | null>(null);
  if (networks.isPending) return <Skeleton className="h-40" />;
  if (networks.isError)
    return <ErrorState message={describeError(networks.error).message} onRetry={() => void networks.refetch()} />;
  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-muted">{t("networks.intro")}</p>
      {networks.data.length ? (
        <Rows>
          {networks.data.map((n) => (
            <Row
              key={n.id}
              label={n.name}
              description={t("networks.usedBy", { count: n.testCount })}
              value={<span className="font-mono text-xs">{n.cidrs.join(", ")}</span>}
              action={
                <span className="flex gap-1">
                  <IconButton
                    label={t("networks.editName", { name: n.name })}
                    icon={<Pencil />}
                    onClick={() => setEditing(n)}
                  />
                  <IconButton
                    label={t("networks.removeName", { name: n.name })}
                    icon={<Trash2 />}
                    onClick={() => setRemoving(n)}
                  />
                </span>
              }
            />
          ))}
        </Rows>
      ) : null}
      <Button
        variant="secondary"
        className="self-start"
        leftIcon={<Plus className="size-4" aria-hidden="true" />}
        onClick={() => setEditing("new")}
      >
        {t("networks.add")}
      </Button>
      {editing ? <NetworkDialog network={editing === "new" ? null : editing} onClose={() => setEditing(null)} /> : null}
      <ConfirmDialog
        open={!!removing}
        onClose={() => setRemoving(null)}
        title={t("networks.removeTitle", { name: removing?.name ?? "" })}
        message={
          removing?.testCount ? t("networks.removeInUse", { count: removing.testCount }) : t("networks.removeText")
        }
        confirmLabel={t("remove")}
        onConfirm={async () => {
          if (!removing) return;
          try {
            await settingsApi.deleteNetwork(removing.id);
            void queryClient.invalidateQueries({ queryKey: settingsKeys.networks() });
            toast.show({ title: t("removed"), tone: "success" });
          } catch (e) {
            toast.show({ title: describeError(e).message, tone: "danger" });
          }
          setRemoving(null);
        }}
      />
    </div>
  );
}

function NetworkDialog({ network, onClose }: { network: Network | null; onClose: () => void }) {
  const { t } = useTranslation(["settings", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [name, setName] = useState(network?.name ?? "");
  const [text, setText] = useState(network?.cidrs.join("\n") ?? "");
  const myIp = useQuery({ queryKey: settingsKeys.myIp(), queryFn: settingsApi.myIp, retry: false });
  const { cidrs, invalid } = parseCidrs(text);
  const save = useMutation({
    mutationFn: () => settingsApi.saveNetwork(network?.id ?? null, { name: name.trim(), cidrs }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: settingsKeys.networks() });
      toast.show({ title: t("settings:saved"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  const ip = myIp.data?.ip;
  const addMine = () => {
    if (!ip) return;
    const cidr = ip.includes(":") ? `${ip}/128` : `${ip}/32`;
    setText((x) => (x.trim() ? `${x.trim()}\n${cidr}` : cidr));
  };
  return (
    <Modal
      open
      onClose={onClose}
      title={network ? t("settings:networks.editTitle") : t("settings:networks.add")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            loading={save.isPending}
            disabled={!name.trim() || cidrs.length === 0 || invalid.length > 0}
            onClick={() => save.mutate()}
          >
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <Input
          label={t("settings:networks.name")}
          hint={t("settings:networks.nameHint")}
          value={name}
          maxLength={100}
          onChange={(e) => setName(e.target.value)}
        />
        <Textarea
          label={t("settings:networks.cidrs")}
          hint={t("settings:networks.cidrsHint")}
          rows={5}
          className="font-mono"
          value={text}
          error={invalid.length ? t("settings:networks.invalid", { list: invalid.join(", ") }) : undefined}
          onChange={(e) => setText(e.target.value)}
        />
        <div className="flex flex-wrap items-center gap-3 rounded-[var(--radius-control)] bg-sunken px-4 py-3 text-sm">
          <span className="mr-auto text-muted">
            {ip ? t("settings:networks.yourIp", { ip }) : t("settings:networks.ipUnknown")}
          </span>
          {ip ? (
            <Button variant="secondary" size="sm" onClick={addMine}>
              {t("settings:networks.addMine")}
            </Button>
          ) : null}
        </div>
      </div>
    </Modal>
  );
}
