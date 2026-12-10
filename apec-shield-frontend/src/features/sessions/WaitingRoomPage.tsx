import "./locales";

import { useQuery } from "@tanstack/react-query";
import { Hourglass, Maximize, PauseCircle, UserX } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useParams } from "react-router";

import { Button, buttonClasses } from "@/components/ui/Button";
import { Input } from "@/components/ui/Input";
import { ErrorState, Skeleton } from "@/components/ui/States";
import { useStudentTest } from "@/features/student/api";
import { CheckRow, RulesCard, useSystemChecks } from "@/features/student/PreExamPage";
import { FullscreenRefusedError, startAttempt } from "@/features/student/startAttempt";
import { isApiError } from "@/lib/api";
import { describeError } from "@/lib/errors";
import { useExamLanguage } from "@/lib/useExamLanguage";

import { sessionKeys, sessionsApi } from "./api";
import { useLobbyHub } from "./useLobbyHub";

/**
 * `/student/sessions/:sessionId` (ТЗ 10 §2): calm, static waiting room in the test language. When the teacher starts
 * the session the big button becomes active; it enters full-screen inside the click and opens the exam.
 */
export function WaitingRoomPage() {
  const { sessionId = "" } = useParams();
  const { t } = useTranslation(["sessions", "student"]);
  const navigate = useNavigate();
  const [kicked, setKicked] = useState(false);

  const session = useQuery({
    queryKey: sessionKeys.mine(sessionId),
    queryFn: () => sessionsApi.mine(sessionId),
    refetchInterval: (q) => (q.state.data?.status === "Closed" || kicked ? false : 3000),
    retry: (count, e) => !(isApiError(e) && e.code === "SESSION_KICKED") && count < 2,
  });
  const kickedNow = kicked || (isApiError(session.error) && session.error.code === "SESSION_KICKED");
  useLobbyHub(sessionId, !!session.data && !kickedNow, {
    onChanged: () => void session.refetch(),
    onKicked: () => setKicked(true),
  });

  const test = useStudentTest(session.data?.testId ?? "");
  useExamLanguage(test.data?.language);
  const checks = useSystemChecks(test.data?.rules ?? FALLBACK_CHECK_RULES);
  const [code, setCode] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (kickedNow) {
    return (
      <Centered
        icon={<UserX className="size-10 text-danger" aria-hidden="true" />}
        title={t("sessions:waiting.kicked")}
      >
        <Link to="/student" className={buttonClasses("primary")}>
          {t("sessions:join.back")}
        </Link>
      </Centered>
    );
  }
  if (session.isError) {
    return <ErrorState message={describeError(session.error).message} onRetry={() => void session.refetch()} />;
  }
  if (!session.data || !test.data) {
    return (
      <div className="flex flex-col gap-4" aria-busy="true">
        <Skeleton className="h-10 w-1/2" />
        <Skeleton className="h-48" />
      </div>
    );
  }

  const s = session.data;
  const details = test.data;
  const running = s.status === "Running";
  const blocked = checks.some((c) => c.status === "fail" || c.status === "checking");
  const canBegin = running && !s.isPaused && !blocked && !busy && (!details.requiresAccessCode || code.trim() !== "");

  const begin = async () => {
    if (!canBegin) return;
    setBusy(true);
    setError(null);
    try {
      const started = await startAttempt(details, details.requiresAccessCode ? code.trim() : null, details.kind);
      navigate(`/exam/${started.attemptId}`, { replace: true, state: { session: started } });
    } catch (e) {
      setBusy(false);
      setError(e instanceof FullscreenRefusedError ? t("student:preExam.fullscreenRefused") : describeError(e).message);
    }
  };

  return (
    <div data-shell="exam" className="mx-auto flex w-full max-w-2xl flex-col gap-6 py-4">
      <header className="flex flex-col gap-1">
        <p className="text-sm text-muted">{t("sessions:waiting.room", { room: s.room })}</p>
        <h1 className="text-2xl font-semibold text-fg">{s.testTitle}</h1>
      </header>

      <section
        aria-live="polite"
        className="flex items-center gap-4 rounded-[var(--radius-card)] border border-line bg-surface p-5"
      >
        {s.status === "Closed" ? (
          <p className="text-fg">{t("sessions:waiting.closed")}</p>
        ) : s.isPaused ? (
          <>
            <PauseCircle className="size-8 shrink-0 text-warning" aria-hidden="true" />
            <p className="text-fg">{t("sessions:waiting.paused")}</p>
          </>
        ) : running ? (
          <p className="font-semibold text-fg">{t("sessions:waiting.started")}</p>
        ) : (
          <>
            <Hourglass className="size-8 shrink-0 text-primary" aria-hidden="true" />
            <p className="text-fg">{t("sessions:waiting.wait")}</p>
          </>
        )}
      </section>

      <RulesCard rules={details.rules} />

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

      <div className="flex flex-col gap-4 rounded-[var(--radius-card)] border border-line bg-surface p-5">
        {details.requiresAccessCode ? (
          <div className="max-w-xs">
            <Input
              label={t("student:preExam.accessCode")}
              value={code}
              onChange={(e) => setCode(e.target.value)}
              autoComplete="off"
              spellCheck={false}
              maxLength={32}
            />
          </div>
        ) : null}
        {error ? (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        ) : null}
        <Button
          size="lg"
          className="w-full"
          leftIcon={<Maximize className="size-5" aria-hidden="true" />}
          disabled={!canBegin}
          loading={busy}
          onClick={() => void begin()}
        >
          {details.rules.requireFullscreen ? t("sessions:waiting.begin") : t("sessions:waiting.beginPlain")}
        </Button>
        {!running ? <p className="text-center text-sm text-muted">{t("sessions:waiting.beginHint")}</p> : null}
      </div>
    </div>
  );
}

const FALLBACK_CHECK_RULES = {
  violationMode: "TerminateImmediately",
  maxWarnings: 0,
  requireFullscreen: true,
  blurToleranceMs: 1500,
  blockClipboard: true,
  blockExtendedDisplay: false,
  heartbeatTimeoutSeconds: 30,
  heartbeatIntervalSeconds: 5,
  mustAcknowledgeRules: true,
  endingActions: [],
} as const satisfies Parameters<typeof useSystemChecks>[0];

function Centered({ icon, title, children }: { icon: React.ReactNode; title: string; children?: React.ReactNode }) {
  return (
    <div className="mx-auto flex max-w-md flex-col items-center gap-4 py-16 text-center">
      {icon}
      <h1 className="text-xl font-semibold text-fg">{title}</h1>
      {children}
    </div>
  );
}
