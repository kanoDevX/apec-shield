import "@/features/sessions/locales";

import {
  ArrowLeft,
  CheckCircle2,
  CircleAlert,
  ClipboardX,
  DoorOpen,
  Eye,
  Loader2,
  Maximize,
  MonitorX,
  ShieldAlert,
  TriangleAlert,
  XCircle,
} from "lucide-react";
import { useEffect, useMemo, useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useParams } from "react-router";

import { RichText } from "@/components/editor/RichTextEditor";
import { Button, buttonClasses } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { PageHeader } from "@/components/ui/Header";
import { Input } from "@/components/ui/Input";
import { ErrorState, Skeleton } from "@/components/ui/States";
import { useFormatDateTime } from "@/features/shared/hooks";
import { describeError } from "@/lib/errors";
import { FULLSCREEN_EVENTS } from "@/lib/fullscreen";
import { useExamLanguage } from "@/lib/useExamLanguage";

import { type Eligibility, type ExamRules, type StudentTestDetails, useEligibility, useStudentTest } from "./api";
import { FullscreenRefusedError, startAttempt } from "./startAttempt";
import { type CheckItem, evaluateChecks, pingServer, readEnvironment } from "./systemCheck";

/** `/student/tests/:testId` (prompt 06 §2): rules, system check, access code, then Start in one gesture. */
export function PreExamPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["student", "exam"]);
  const test = useStudentTest(testId);
  const eligibility = useEligibility(testId);
  useExamLanguage(test.data?.language);

  if (test.isPending || eligibility.isPending) {
    return (
      <div className="flex flex-col gap-4" aria-busy="true">
        <Skeleton className="h-10 w-1/2" />
        <Skeleton className="h-48" />
      </div>
    );
  }
  if (test.isError) {
    return <ErrorState message={describeError(test.error).message} onRetry={() => void test.refetch()} />;
  }

  return (
    <div className="flex flex-col gap-6">
      <Link to="/student" className="inline-flex items-center gap-1 self-start text-sm text-muted hover:text-fg">
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("student:preExam.back")}
      </Link>
      <PreExam test={test.data} eligibility={eligibility.data} />
    </div>
  );
}

function PreExam({ test, eligibility }: { test: StudentTestDetails; eligibility: Eligibility | undefined }) {
  const { t } = useTranslation(["student", "errors", "sessions"]);
  const failures = eligibility?.failures ?? [];
  const eligible = eligibility?.eligible ?? false;
  const kind = eligibility?.kind ?? test.kind;
  const { dateTime } = useFormatDateTime();
  const navigate = useNavigate();
  const checks = useSystemChecks(test.rules);
  const [accessCode, setAccessCode] = useState("");
  const [agreed, setAgreed] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const blocked = checks.some((c) => c.status === "fail" || c.status === "checking");
  const resume = test.state === "InProgress" || test.state === "ResumeAllowed";
  const canStart =
    eligible && !blocked && agreed && (!test.requiresAccessCode || accessCode.trim().length > 0) && !busy;

  const start = async (event: FormEvent) => {
    event.preventDefault();
    if (!canStart) return;
    setBusy(true);
    setError(null);
    try {
      const session = await startAttempt(test, test.requiresAccessCode ? accessCode.trim() : null, kind);
      navigate(`/exam/${session.attemptId}`, { replace: true, state: { session } });
    } catch (e) {
      setBusy(false);
      setError(e instanceof FullscreenRefusedError ? t("student:preExam.fullscreenRefused") : describeError(e).message);
    }
  };

  return (
    <form onSubmit={(e) => void start(e)} className="flex flex-col gap-6" noValidate>
      <PageHeader
        title={test.title}
        description={`${test.moduleName} · ${t("student:card.duration", { count: test.durationMinutes })} · ${t(
          "student:preExam.questions",
          { count: test.questionCount },
        )} · ${t("student:card.until", { date: dateTime(test.availableUntil) })}`}
      />

      {test.instructions ? (
        <section className="rounded-[var(--radius-card)] border border-line bg-surface p-5">
          <h2 className="mb-2 text-sm font-semibold text-fg">{t("student:preExam.instructions")}</h2>
          <RichText html={test.instructions} className="text-sm leading-relaxed text-fg" />
        </section>
      ) : null}

      <RulesCard rules={test.rules} />

      <section className="rounded-[var(--radius-card)] border border-line bg-surface p-5" aria-labelledby="check-title">
        <h2 id="check-title" className="mb-3 text-sm font-semibold text-fg">
          {t("student:check.title")}
        </h2>
        <ul className="flex flex-col gap-2">
          {checks.map((c) => (
            <CheckRow key={c.id} item={c} />
          ))}
        </ul>
      </section>

      {failures.length ? <EligibilityFailures failures={failures} availableFrom={eligibility?.availableFrom} /> : null}

      <div className="flex flex-col gap-4 rounded-[var(--radius-card)] border border-line bg-surface p-5">
        {test.requiresAccessCode ? (
          <div className="max-w-xs">
            <Input
              label={t("student:preExam.accessCode")}
              value={accessCode}
              onChange={(e) => setAccessCode(e.target.value)}
              autoComplete="off"
              spellCheck={false}
              maxLength={32}
            />
          </div>
        ) : null}
        <Checkbox checked={agreed} onChange={(e) => setAgreed(e.target.checked)} label={t("student:preExam.agree")} />
        {error ? (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        ) : null}
        <div className="flex flex-wrap items-center gap-3">
          <Button type="submit" disabled={!canStart} loading={busy}>
            {resume ? t("student:preExam.continue") : t("student:preExam.start")}
          </Button>
          <Link to="/student" className={buttonClasses("ghost")}>
            {t("student:preExam.cancel")}
          </Link>
        </div>
      </div>
    </form>
  );
}

/** Each failed start condition with a plain explanation and, where there is one, the way forward (ТЗ 10 §3). */
export function EligibilityFailures({
  failures,
  availableFrom,
}: {
  failures: string[];
  availableFrom?: string | undefined;
}) {
  const { t } = useTranslation(["sessions", "errors"]);
  const { dateTime } = useFormatDateTime();
  const notYet = !!availableFrom && Date.parse(availableFrom) > Date.now();
  return (
    <section
      role="alert"
      aria-labelledby="eligibility-title"
      className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-danger/30 bg-danger-tint px-4 py-3 text-sm"
    >
      <h2 id="eligibility-title" className="font-semibold text-danger">
        {t("sessions:eligibility.title")}
      </h2>
      <ul className="flex flex-col gap-2">
        {failures.map((code) => (
          <li key={code} className="flex flex-wrap items-center gap-x-3 gap-y-1 text-fg">
            <XCircle className="size-4 shrink-0 text-danger" aria-hidden="true" />
            <span className="flex-1">
              {code === "TEST_NOT_AVAILABLE" && notYet
                ? t("sessions:eligibility.availableFrom", { time: dateTime(availableFrom) })
                : t(`sessions:eligibility.codes.${code}` as "sessions:eligibility.title", {
                    defaultValue: t(`errors:codes.${code}` as "errors:generic", { defaultValue: t("errors:generic") }),
                  })}
            </span>
            {code === "SESSION_REQUIRED" ? (
              <Link to="/student/join" className={buttonClasses("secondary", "sm")}>
                <DoorOpen className="size-4" aria-hidden="true" />
                {t("sessions:join.open")}
              </Link>
            ) : null}
          </li>
        ))}
      </ul>
    </section>
  );
}

const RULE_ICONS = {
  fullscreen: Maximize,
  switching: ShieldAlert,
  clipboard: ClipboardX,
  watermark: Eye,
  display: MonitorX,
};

export function ruleLines(rules: ExamRules): (keyof typeof RULE_ICONS)[] {
  const lines: (keyof typeof RULE_ICONS)[] = [];
  if (rules.requireFullscreen) lines.push("fullscreen");
  lines.push("switching");
  if (rules.blockClipboard) lines.push("clipboard");
  if (rules.blockExtendedDisplay) lines.push("display");
  lines.push("watermark");
  return lines;
}

export function RulesCard({ rules }: { rules: ExamRules }) {
  const { t } = useTranslation("student");
  const consequence =
    rules.violationMode === "WarnThenTerminate"
      ? t("rules.warnThen", { count: rules.maxWarnings })
      : t("rules.endsImmediately");
  return (
    <section className="rounded-[var(--radius-card)] border border-line bg-surface p-5" aria-labelledby="rules-title">
      <h2 id="rules-title" className="mb-3 text-sm font-semibold text-fg">
        {t("rules.title")}
      </h2>
      <ul className="flex flex-col gap-3 text-sm leading-relaxed text-fg">
        {ruleLines(rules).map((line) => {
          const Icon = RULE_ICONS[line];
          return (
            <li key={line} className="flex gap-3">
              <Icon className="mt-0.5 size-5 shrink-0 text-primary" aria-hidden="true" />
              <span>
                {t(`rules.${line}`)}
                {line === "switching" ? <strong className="font-semibold"> {consequence}</strong> : null}
              </span>
            </li>
          );
        })}
      </ul>
    </section>
  );
}

export function CheckRow({ item }: { item: CheckItem }) {
  const { t } = useTranslation("student");
  const icon =
    item.status === "ok" ? (
      <CheckCircle2 className="size-5 text-success" aria-hidden="true" />
    ) : item.status === "warn" ? (
      <TriangleAlert className="size-5 text-warning" aria-hidden="true" />
    ) : item.status === "fail" ? (
      <XCircle className="size-5 text-danger" aria-hidden="true" />
    ) : (
      <Loader2 className="size-5 animate-spin text-muted motion-reduce:animate-none" aria-hidden="true" />
    );
  return (
    <li className="flex items-start gap-3 text-sm">
      <span className="mt-0.5 shrink-0">{icon}</span>
      <span className="flex flex-col">
        <span className="text-fg">
          {t(`check.${item.id}`)}
          <span className="sr-only"> — {t(`check.status.${item.status}`)}</span>
        </span>
        {item.status !== "ok" && item.status !== "checking" ? (
          <span className={item.status === "fail" ? "text-danger" : "text-warning"}>
            <CircleAlert className="mr-1 inline size-3.5 align-[-2px]" aria-hidden="true" />
            {t(`check.why.${item.id}${item.reason ? `_${item.reason}` : ""}` as "check.why.focus")}
          </span>
        ) : null}
      </span>
    </li>
  );
}

/** Runs the checks and re-evaluates them on focus, visibility, screen and fullscreen changes. */
export function useSystemChecks(rules: ExamRules): CheckItem[] {
  const [server, setServer] = useState<boolean | null>(null);
  const [tick, setTick] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    void pingServer(controller.signal).then((ok) => !controller.signal.aborted && setServer(ok));
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const bump = () => setTick((n) => n + 1);
    const scr = window.screen as Screen & Partial<EventTarget>;
    window.addEventListener("focus", bump);
    window.addEventListener("blur", bump);
    document.addEventListener("visibilitychange", bump);
    for (const name of FULLSCREEN_EVENTS) document.addEventListener(name, bump);
    scr.addEventListener?.("change", bump);
    return () => {
      window.removeEventListener("focus", bump);
      window.removeEventListener("blur", bump);
      document.removeEventListener("visibilitychange", bump);
      for (const name of FULLSCREEN_EVENTS) document.removeEventListener(name, bump);
      scr.removeEventListener?.("change", bump);
    };
  }, []);

  return useMemo(
    () => evaluateChecks(readEnvironment(server), rules),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- `tick` re-reads the browser state
    [server, rules, tick],
  );
}
