import { useQuery, useQueryClient } from "@tanstack/react-query";
import { CheckCircle2, Loader2, Maximize, PauseCircle, ShieldAlert, TriangleAlert, Wifi, WifiOff } from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { useLocation, useNavigate, useParams } from "react-router";

import { ExamShell } from "@/components/layout/ExamShell";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { Logo } from "@/components/ui/Logo";
import { CountdownTimer } from "@/components/ui/Progress";
import { Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { useCurrentUser } from "@/features/auth/guards";
import type { AttemptStatus, ExamRules, ViolationType } from "@/features/student/api";
import { forgetSession, recallSession } from "@/features/student/api";
import { isApiError } from "@/lib/api";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";
import { enterFullscreen, exitFullscreen, FULLSCREEN_EVENTS, fullscreenElement } from "@/lib/fullscreen";
import { serverNow } from "@/lib/server-clock";
import { useExamLanguage } from "@/lib/useExamLanguage";

import {
  examApi,
  examKeys,
  FINISHED,
  TERMINATED,
  toQuestionAnswer,
  toViewAnswer,
  toViewQuestion,
  type PracticeFeedback as Feedback,
  type ViolationOutcome,
} from "./api";
import { useAnswerOutbox } from "./hooks/useAnswerOutbox";
import { type GuardReport, useExamGuard } from "./hooks/useExamGuard";
import { useExamHub } from "./hooks/useExamHub";
import { PracticeFeedback } from "./PracticeFeedback";
import { QuestionTimer } from "./QuestionTimer";
import { QuestionView, type ViewAnswer } from "./questions/QuestionView";
import { ReadingMenu, readingAttributes, useExamReading } from "./ReadingMenu";
import { Watermark } from "./Watermark";

/** Safest rules when the start data is not in this tab (e.g. storage disabled). The server still decides. */
export const FALLBACK_RULES: ExamRules = {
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
};

type Ended = { status: AttemptStatus; at: Date };

function newTabId(): string {
  return typeof crypto !== "undefined" && "randomUUID" in crypto
    ? crypto.randomUUID()
    : `${Date.now().toString(36)}${Math.random().toString(36).slice(2)}`;
}

/** Visibility and fullscreen state of the page, kept in sync with the browser events. */
function usePageEnvironment() {
  const read = () => ({ visible: document.visibilityState === "visible", fullscreen: !!fullscreenElement() });
  const [env, setEnv] = useState(read);
  useEffect(() => {
    const update = () => setEnv(read());
    document.addEventListener("visibilitychange", update);
    for (const name of FULLSCREEN_EVENTS) document.addEventListener(name, update);
    return () => {
      document.removeEventListener("visibilitychange", update);
      for (const name of FULLSCREEN_EVENTS) document.removeEventListener(name, update);
    };
  }, []);
  return env;
}

/** `/exam/:attemptId`: the locked exam page. No links out, no navigation. */
export function ExamPage() {
  const { attemptId = "" } = useParams();
  const { t } = useTranslation("exam");
  const me = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();
  const queryClient = useQueryClient();

  const location = useLocation();
  const historyState: unknown = location.state;
  const session = useMemo(() => recallSession(attemptId, historyState), [attemptId, historyState]);
  const rules = session?.antiCheat ?? FALLBACK_RULES;
  const [tabId] = useState(newTabId);
  useExamLanguage(session?.language);

  const stateQuery = useQuery({
    queryKey: examKeys.state(attemptId),
    queryFn: () => examApi.state(attemptId),
    gcTime: 0,
    retry: 1,
    refetchOnWindowFocus: false,
  });
  const state = stateQuery.data;

  const [ended, setEnded] = useState<Ended | null>(null);
  const [finishing, setFinishing] = useState(false);
  const stopped = useRef(false);
  const [deadline, setDeadline] = useState<number | null>(null);
  const [position, setPosition] = useState<number | null>(null);
  const [answers, setAnswers] = useState<Record<number, ViewAnswer | null>>({});
  const [answered, setAnswered] = useState<Set<number>>(new Set());
  const [paused, setPaused] = useState(false);
  const [pauseReason, setPauseReason] = useState<string | null>(null);
  const [warning, setWarning] = useState<{ type: ViolationType; warningsLeft: number } | null>(null);
  const [confirmFinish, setConfirmFinish] = useState(false);
  const [hubGeneration, setHubGeneration] = useState(0);
  const env = usePageEnvironment();
  const practice = session?.kind === "Practice";
  const [reading, setReading] = useExamReading(me.user.id);
  const [feedback, setFeedback] = useState<Record<number, Feedback>>({});
  const [checking, setChecking] = useState(false);
  const [expired, setExpired] = useState<Set<number>>(new Set());

  // Initial server state: position, answered questions, deadline; a finished attempt goes straight to its screen.
  useEffect(() => {
    if (!state) return;
    setDeadline(Date.parse(state.deadlineAt));
    setPaused(state.status === "Paused");
    setPosition((p) => p ?? state.currentPosition ?? 1);
    setAnswered((prev) => new Set([...prev, ...state.answeredPositions]));
  }, [state]);

  const cleanUp = useCallback(() => {
    stopped.current = true;
    void exitFullscreen();
    forgetSession(attemptId);
    queryClient.removeQueries({ queryKey: [...examKeys.all, attemptId] });
  }, [attemptId, queryClient]);

  const end = useCallback(
    (status: AttemptStatus) => {
      if (stopped.current) return;
      cleanUp();
      setEnded({ status, at: new Date() });
    },
    [cleanUp],
  );

  const goToResult = useCallback(() => {
    cleanUp();
    navigate(`/student/attempts/${attemptId}/result`, { replace: true });
  }, [attemptId, cleanUp, navigate]);

  useEffect(() => {
    if (!state || stopped.current) return;
    if (TERMINATED.includes(state.status)) end(state.status);
    else if (FINISHED.includes(state.status)) goToResult();
  }, [state, end, goToResult]);

  const outbox = useAnswerOutbox(
    (pos, answer) => examApi.save(attemptId, pos, answer),
    () => void stateQuery.refetch(),
  );

  const running = !!state && !ended && !stopped.current && !FINISHED.includes(state.status);

  const finish = useCallback(async () => {
    if (stopped.current || finishing) return;
    setConfirmFinish(false);
    setFinishing(true);
    await Promise.race([outbox.flush(), new Promise((r) => window.setTimeout(r, 10_000))]);
    try {
      await examApi.submit(attemptId);
    } catch (error) {
      if (!(isApiError(error) && ["ATTEMPT_NOT_IN_PROGRESS", "ATTEMPT_DEADLINE_PASSED"].includes(error.code))) {
        setFinishing(false);
        toast.show({ title: describeError(error).message, tone: "danger" });
        return;
      }
    }
    outbox.stop();
    goToResult();
  }, [attemptId, finishing, goToResult, outbox, toast]);

  const finishRef = useRef(finish);
  useEffect(() => {
    finishRef.current = finish;
  });
  const onExpire = useCallback(() => void finishRef.current(), []);

  const handleOutcome = useCallback(
    (outcome: ViolationOutcome | null | undefined, type: ViolationType) => {
      if (!outcome) return;
      if (outcome.action === "Terminated" || TERMINATED.includes(outcome.status)) end(outcome.status);
      else if (outcome.action === "Warned") setWarning({ type, warningsLeft: outcome.warningsLeft });
    },
    [end],
  );

  const hub = useExamHub({
    attemptId,
    tabId: `${tabId}:${hubGeneration}`.slice(0, 64),
    enabled: running,
    heartbeatSeconds: rules.heartbeatIntervalSeconds,
    heartbeat: () => ({
      visible: document.visibilityState === "visible",
      focused: document.hasFocus(),
      fullscreen: !!fullscreenElement(),
      position,
      clientTime: new Date().toISOString(),
    }),
    handlers: {
      onTerminated: (m) => end(m.reason),
      onWarning: (m) => setWarning({ type: m.type, warningsLeft: m.warningsLeft }),
      onTimeAdjusted: (m) => {
        setDeadline(Date.parse(m.deadlineAt));
        toast.show({ title: t("timeAdjusted"), tone: "info" });
      },
      onForceSubmit: () => void finish(),
      onQuestionExpired: (m) => {
        setExpired((prev) => new Set([...prev, m.position]));
        toast.show({ title: t("questionTimer.expiredToast", { number: m.position }), tone: "info" });
        setPosition((p) => (p === m.position && state && p < state.questionCount ? p + 1 : p));
      },
      onSessionPaused: (m) => {
        setPaused(m.paused);
        setPauseReason(m.paused ? (m.reason ?? null) : null);
        setDeadline(Date.parse(m.deadlineAt));
      },
      onClosed: () => {
        if (stopped.current) return;
        void stateQuery.refetch();
        window.setTimeout(() => !stopped.current && setHubGeneration((g) => g + 1), 5000);
      },
    },
  });

  const report = useCallback(
    (r: GuardReport) => {
      if (stopped.current) return;
      const body = {
        type: r.type,
        clientTimestamp: new Date().toISOString(),
        durationMs: r.durationMs ?? null,
        details: r.details ?? null,
      };
      void (async () => {
        let outcome = await hub.report(body).catch(() => undefined);
        if (outcome === undefined) outcome = await examApi.violation(attemptId, body).catch(() => null);
        handleOutcome(outcome, r.type);
      })();
    },
    [attemptId, handleOutcome, hub],
  );

  // While paused nothing is reported (the guard still watches, so the page is ready on resume). Practice is not locked.
  useExamGuard({ attemptId, rules, active: running && !finishing && !paused && !practice, report, tabId });

  // Current question (the server records timing on every GET).
  const questionQuery = useQuery({
    queryKey: examKeys.question(attemptId, position ?? 0),
    queryFn: ({ signal }) => examApi.question(attemptId, position ?? 1, signal),
    enabled: running && position !== null,
    gcTime: 0,
    staleTime: Infinity,
    retry: 2,
    refetchOnWindowFocus: false,
  });
  const question = questionQuery.data;
  const view = useMemo(() => (question ? toViewQuestion(question) : null), [question]);

  useEffect(() => {
    if (!question) return;
    setAnswers((prev) =>
      question.position in prev ? prev : { ...prev, [question.position]: toViewAnswer(question.savedAnswer) },
    );
  }, [question]);

  const headingRef = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (view) headingRef.current?.focus({ preventScroll: false });
  }, [view]);

  const onAnswer = (answer: ViewAnswer) => {
    if (!question || !running) return;
    const pos = question.position;
    const payload = toQuestionAnswer(question.type, answer);
    setAnswers((prev) => ({ ...prev, [pos]: answer }));
    // Practice answers are final once checked: they are sent by "Check answer", not autosaved.
    if (practice) return;
    setAnswered((prev) => {
      const next = new Set(prev);
      if (payload) next.add(pos);
      else next.delete(pos);
      return next;
    });
    outbox.queue(pos, payload);
  };

  const checkAnswer = async () => {
    if (!question || checking) return;
    const pos = question.position;
    const payload = toQuestionAnswer(question.type, answers[pos] ?? null);
    if (!payload) return;
    setChecking(true);
    try {
      const result = await examApi.save(attemptId, pos, payload);
      setAnswered((prev) => new Set([...prev, pos]));
      if (result.feedback) setFeedback((prev) => ({ ...prev, [pos]: result.feedback as Feedback }));
    } catch (error) {
      toast.show({ title: describeError(error).message, tone: "danger" });
    } finally {
      setChecking(false);
    }
  };

  // ---------- screens ----------

  if (ended) return <EndedScreen ended={ended} />;

  if (stateQuery.isError) {
    return (
      <ExamShell header={<Logo size="sm" />}>
        <CenteredMessage
          icon={<TriangleAlert className="size-10 text-danger" aria-hidden="true" />}
          title={t("openFailed")}
          text={describeError(stateQuery.error).message}
          action={<Button onClick={() => navigate("/student", { replace: true })}>{t("backHome")}</Button>}
        />
      </ExamShell>
    );
  }

  if (!state || position === null || deadline === null) {
    return (
      <ExamShell header={<Logo size="sm" />}>
        <div className="flex flex-col gap-3" aria-busy="true">
          <p className="text-sm text-muted">{t("loading")}</p>
          <Skeleton className="h-8 w-2/3" />
          <Skeleton className="h-40 w-full" />
        </div>
      </ExamShell>
    );
  }

  const count = state.questionCount;
  const linear = state.navigationMode === "Linear";
  const needsFullscreen = !practice && rules.requireFullscreen && !env.fullscreen;
  const connectionLost = hub.status === "reconnecting" || hub.status === "disconnected";
  const blocker: "fullscreen" | "hidden" | "paused" | "connection" | null =
    !env.visible && !practice
      ? "hidden"
      : needsFullscreen
        ? "fullscreen"
        : paused
          ? "paused"
          : connectionLost
            ? "connection"
            : null;
  const unanswered = Array.from({ length: count }, (_, i) => i + 1).filter((n) => !answered.has(n));
  const title = session?.testTitle ?? "";
  const pos = question?.position ?? position;
  const questionDeadline = question?.questionDeadlineAt ? Date.parse(question.questionDeadlineAt) : null;
  const locked = expired.has(pos) || (practice && !!feedback[pos]);
  const currentFeedback = feedback[pos];

  return (
    <ExamShell
      attributes={readingAttributes(reading)}
      header={
        <>
          <Logo size="sm" />
          <p className="hidden min-w-0 flex-1 truncate text-sm font-semibold text-fg sm:block">{title}</p>
          <p className="text-sm tabular-nums text-muted">{t("progress", { answered: answered.size, total: count })}</p>
          <ReadingMenu value={reading} onChange={setReading} />
          <ConnectionChip status={hub.status} />
          <CountdownTimer deadline={deadline} now={serverNow} onExpire={onExpire} />
          <Button
            size="sm"
            variant="secondary"
            onClick={() => setConfirmFinish(true)}
            disabled={finishing || !!blocker}
          >
            {t("finish")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4 lg:flex-row lg:items-start">
        <div className="relative min-w-0 flex-1">
          {blocker ? (
            <Blocker kind={blocker} pauseReason={pauseReason} />
          ) : (
            <div
              data-question
              className="relative select-none overflow-hidden rounded-[var(--radius-card)] border border-line bg-surface p-6 shadow-low [&_input]:select-text [&_textarea]:select-text"
            >
              {practice ? null : <Watermark text={session?.watermarkText ?? me.user.fullName} />}
              {questionDeadline && !locked ? (
                <div className="relative mb-2 flex justify-end">
                  <QuestionTimer
                    key={pos}
                    deadline={questionDeadline}
                    onExpire={() => setExpired((prev) => new Set([...prev, pos]))}
                  />
                </div>
              ) : null}
              <div ref={headingRef} tabIndex={-1} className="relative outline-none" aria-live="off">
                {view && question ? (
                  <QuestionView
                    question={view}
                    number={question.position}
                    answer={answers[question.position] ?? null}
                    onAnswer={onAnswer}
                    disabled={finishing || locked}
                  />
                ) : null}
                {view && practice && currentFeedback ? (
                  <PracticeFeedback question={view} feedback={currentFeedback} />
                ) : null}
                {view && practice && !currentFeedback ? (
                  <div className="mt-5 flex justify-end">
                    <Button
                      variant="secondary"
                      loading={checking}
                      disabled={!question || !toQuestionAnswer(question.type, answers[question.position] ?? null)}
                      onClick={() => void checkAnswer()}
                    >
                      {t("practice.check")}
                    </Button>
                  </div>
                ) : null}
                {view && question ? null : questionQuery.isError ? (
                  <p className="text-sm text-danger" role="alert">
                    {describeError(questionQuery.error).message}
                  </p>
                ) : (
                  <div className="flex flex-col gap-3" aria-busy="true">
                    <Skeleton className="h-6 w-1/2" />
                    <Skeleton className="h-32 w-full" />
                  </div>
                )}
              </div>
            </div>
          )}

          <div className="mt-4 flex flex-wrap items-center gap-3">
            <SaveChip status={outbox.status} />
            <span className="flex-1" />
            {!linear ? (
              <Button
                variant="secondary"
                disabled={position <= 1 || !!blocker}
                onClick={() => setPosition((p) => Math.max(1, (p ?? 1) - 1))}
              >
                {t("previous")}
              </Button>
            ) : null}
            {position < count ? (
              <Button disabled={!!blocker} onClick={() => setPosition((p) => Math.min(count, (p ?? 1) + 1))}>
                {t("next")}
              </Button>
            ) : (
              <Button disabled={!!blocker || finishing} onClick={() => setConfirmFinish(true)}>
                {t("finish")}
              </Button>
            )}
          </div>
          {outbox.stale ? (
            <p
              role="alert"
              className="mt-3 rounded-[var(--radius-control)] bg-warning-tint px-3 py-2 text-sm text-warning"
            >
              {t("save.stale")}
            </p>
          ) : null}
        </div>

        {!linear && !blocker ? (
          <Navigator count={count} current={position} answered={answered} onGo={setPosition} />
        ) : null}
      </div>

      <ConfirmDialog
        open={confirmFinish}
        onClose={() => setConfirmFinish(false)}
        onConfirm={finish}
        tone="primary"
        title={t("finishTitle")}
        confirmLabel={t("finishConfirm")}
        message={
          unanswered.length ? (
            <>
              {t("finishUnanswered", { count: unanswered.length })}{" "}
              <span className="font-semibold tabular-nums">{unanswered.join(", ")}</span>
            </>
          ) : (
            t("finishAllAnswered")
          )
        }
      />

      <Modal
        open={!!warning}
        onClose={() => undefined}
        dismissible={false}
        size="sm"
        title={t("warning.title")}
        footer={
          <Button
            onClick={() => {
              void enterFullscreen()
                .catch(() => undefined)
                .finally(() => setWarning(null));
            }}
          >
            {t("warning.return")}
          </Button>
        }
      >
        {warning ? (
          <div className="flex flex-col gap-2 text-sm">
            <p className="flex items-center gap-2 font-medium text-danger">
              <ShieldAlert className="size-5 shrink-0" aria-hidden="true" />
              {t(`violations.${warning.type}` as "violations.TabHidden", { defaultValue: t("violations.other") })}
            </p>
            <p className="text-fg">{t("warning.left", { count: warning.warningsLeft })}</p>
          </div>
        ) : null}
      </Modal>
    </ExamShell>
  );
}

function Blocker({
  kind,
  pauseReason,
}: {
  kind: "fullscreen" | "hidden" | "paused" | "connection";
  pauseReason?: string | null;
}) {
  const { t } = useTranslation("exam");
  const [error, setError] = useState(false);
  if (kind === "fullscreen") {
    return (
      <CenteredMessage
        icon={<Maximize className="size-10 text-primary" aria-hidden="true" />}
        title={t("blocked.fullscreenTitle")}
        text={error ? t("blocked.fullscreenRefused") : t("blocked.fullscreenText")}
        action={
          <Button
            onClick={() =>
              void enterFullscreen().then(
                () => setError(false),
                () => setError(true),
              )
            }
          >
            {t("blocked.fullscreenButton")}
          </Button>
        }
      />
    );
  }
  if (kind === "paused") {
    return (
      <CenteredMessage
        icon={<PauseCircle className="size-10 text-warning" aria-hidden="true" />}
        title={t("blocked.pausedTitle")}
        text={t("blocked.pausedText")}
        note={pauseReason ? `${t("blocked.pausedNote")}: ${pauseReason}` : undefined}
      />
    );
  }
  if (kind === "connection") {
    return (
      <CenteredMessage
        icon={<WifiOff className="size-10 text-warning" aria-hidden="true" />}
        title={t("blocked.connectionTitle")}
        text={t("blocked.connectionText")}
      />
    );
  }
  return (
    <CenteredMessage
      icon={<ShieldAlert className="size-10 text-danger" aria-hidden="true" />}
      title={t("blocked.hiddenTitle")}
      text={t("blocked.hiddenText")}
    />
  );
}

function CenteredMessage({
  icon,
  title,
  text,
  note,
  action,
}: {
  icon: React.ReactNode;
  title: string;
  text: string;
  note?: string | undefined;
  action?: React.ReactNode;
}) {
  return (
    <div
      role="status"
      className="mx-auto flex max-w-lg flex-col items-center gap-3 rounded-[var(--radius-card)] border border-line bg-surface px-6 py-12 text-center"
    >
      {icon}
      <h2 className="text-lg font-semibold text-fg">{title}</h2>
      <p className="text-sm leading-relaxed text-muted">{text}</p>
      {note ? <p className="text-sm font-medium text-fg">{note}</p> : null}
      {action ? <div className="mt-2">{action}</div> : null}
    </div>
  );
}

function EndedScreen({ ended }: { ended: Ended }) {
  const { t } = useTranslation("exam");
  const navigate = useNavigate();
  const key = (
    {
      TerminatedViolation: "violation",
      TerminatedConnectionLost: "connection",
      TerminatedByTeacher: "teacher",
      Voided: "voided",
    } as Record<string, string>
  )[ended.status];
  return (
    <ExamShell header={<Logo size="sm" />}>
      <CenteredMessage
        icon={<ShieldAlert className="size-10 text-danger" aria-hidden="true" />}
        title={t("ended.title")}
        text={`${t(`ended.${key ?? "violation"}` as "ended.violation")} ${t("ended.time", {
          time: ended.at.toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" }),
        })} ${t("ended.saved")}`}
        action={<Button onClick={() => navigate("/student", { replace: true })}>{t("backHome")}</Button>}
      />
    </ExamShell>
  );
}

function ConnectionChip({ status }: { status: string }) {
  const { t } = useTranslation("exam");
  const ok = status === "connected";
  return (
    <span
      className={cn("inline-flex items-center gap-1 text-xs", ok ? "text-success" : "text-warning")}
      title={ok ? t("connection.online") : t("connection.offline")}
    >
      {ok ? <Wifi className="size-4" aria-hidden="true" /> : <WifiOff className="size-4" aria-hidden="true" />}
      <span className="sr-only sm:not-sr-only">{ok ? t("connection.online") : t("connection.offline")}</span>
    </span>
  );
}

function SaveChip({ status }: { status: string }) {
  const { t } = useTranslation("exam");
  if (status === "idle") return null;
  const saved = status === "saved";
  const retry = status === "retrying";
  return (
    <span
      role="status"
      className={cn(
        "inline-flex items-center gap-1.5 text-sm transition-opacity duration-[var(--duration-fast)]",
        saved ? "text-success" : retry ? "text-warning" : "text-muted",
      )}
    >
      {saved ? (
        <CheckCircle2 className="size-4" aria-hidden="true" />
      ) : retry ? (
        <TriangleAlert className="size-4" aria-hidden="true" />
      ) : (
        <Loader2 className="size-4 animate-spin motion-reduce:animate-none" aria-hidden="true" />
      )}
      {saved ? t("save.saved") : retry ? t("save.retrying") : t("save.saving")}
    </span>
  );
}

function Navigator({
  count,
  current,
  answered,
  onGo,
}: {
  count: number;
  current: number;
  answered: Set<number>;
  onGo: (n: number) => void;
}) {
  const { t } = useTranslation("exam");
  return (
    <nav aria-label={t("navigator")} className="rounded-[var(--radius-card)] border border-line bg-surface p-4 lg:w-60">
      <h2 className="mb-3 text-sm font-semibold text-fg">{t("navigator")}</h2>
      <ol className="grid grid-cols-6 gap-1.5 lg:grid-cols-5">
        {Array.from({ length: count }, (_, i) => i + 1).map((n) => (
          <li key={n}>
            <button
              type="button"
              onClick={() => onGo(n)}
              aria-current={n === current ? "step" : undefined}
              aria-label={t(answered.has(n) ? "navAnswered" : "navUnanswered", { number: n })}
              className={cn(
                "flex h-9 w-full items-center justify-center rounded-[var(--radius-control)] border text-sm tabular-nums focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40",
                n === current && "border-primary ring-1 ring-primary",
                answered.has(n)
                  ? "border-primary bg-brand-50 font-semibold text-primary dark:bg-primary/10"
                  : "border-line text-fg",
              )}
            >
              {n}
            </button>
          </li>
        ))}
      </ol>
    </nav>
  );
}
