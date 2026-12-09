import { useQuery } from "@tanstack/react-query";
import { ArrowLeft, ExternalLink, RotateCcw, Square, Timer, Volume2, VolumeX } from "lucide-react";
import { memo, useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";

import { type AttemptStatus as BadgeStatus, StatusBadge } from "@/components/ui/Badge";
import { Button, buttonClasses } from "@/components/ui/Button";
import { PageHeader } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { ProgressBar } from "@/components/ui/Progress";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { Tabs } from "@/components/ui/Tabs";
import { useToast } from "@/components/ui/Toast";
import { useFormatDateTime } from "@/features/shared/hooks";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";

import { type LiveAttempt, type LiveTest, resultKeys, resultsApi, TERMINATED_STATUSES } from "./api";
import { RestoreDialog, TimeActionDialog } from "./AttemptActions";
import { formatDuration, violationLabel } from "./format";
import { useMonitorHub } from "./useMonitorHub";

export type LiveFilter = "all" | "inProgress" | "terminated" | "notStarted";

export function applyFilter(list: LiveAttempt[], filter: LiveFilter): LiveAttempt[] {
  if (filter === "inProgress") return list.filter((a) => a.status === "InProgress" || a.status === "Paused");
  if (filter === "terminated") return list.filter((a) => TERMINATED_STATUSES.includes(a.status));
  if (filter === "notStarted") return [];
  return list;
}

/** Short beep with Web Audio (only when the teacher switched sound on). */
function beep() {
  try {
    const Ctx =
      window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!Ctx) return;
    const ctx = new Ctx();
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.frequency.value = 660;
    gain.gain.value = 0.05;
    osc.connect(gain).connect(ctx.destination);
    osc.start();
    osc.stop(ctx.currentTime + 0.15);
    osc.onended = () => void ctx.close();
  } catch {
    // audio is optional
  }
}

type Dialog = { kind: "addTime" | "forceEnd" | "restore" | "addTimeAll"; attempt: LiveAttempt | null } | null;

/** `/teacher/tests/:testId/live` (prompt 07 §3). */
export function LiveMonitorPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation("teacher");
  const toast = useToast();
  const { time } = useFormatDateTime();

  const snapshot = useQuery({
    queryKey: resultKeys.live(testId),
    queryFn: async () => ({ data: await resultsApi.live(testId), receivedAt: Date.now() }),
    refetchOnWindowFocus: false,
  });
  const [attempts, setAttempts] = useState<Map<string, LiveAttempt>>(new Map());
  const [flash, setFlash] = useState<Map<string, { type: string; key: number }>>(new Map());
  const [lastUpdate, setLastUpdate] = useState<string | null>(null);
  const [filter, setFilter] = useState<LiveFilter>("all");
  const [sound, setSound] = useState(false);
  const [dialog, setDialog] = useState<Dialog>(null);
  const soundRef = useRef(sound);
  soundRef.current = sound;
  const offset = snapshot.data ? Date.parse(snapshot.data.data.serverTime) - snapshot.data.receivedAt : 0;
  const test: LiveTest | undefined = snapshot.data?.data;

  useEffect(() => {
    if (!snapshot.data) return;
    setAttempts(new Map(snapshot.data.data.attempts.map((a) => [a.attemptId, a])));
    setLastUpdate(new Date().toISOString());
  }, [snapshot.data]);

  const patch = useCallback((id: string, change: (a: LiveAttempt) => LiveAttempt) => {
    setAttempts((prev) => {
      const current = prev.get(id);
      if (!current) return prev;
      const next = new Map(prev);
      next.set(id, change(current));
      return next;
    });
    setLastUpdate(new Date().toISOString());
  }, []);

  const attemptsRef = useRef(attempts);
  attemptsRef.current = attempts;

  const status = useMonitorHub(testId, {
    onJoined: () => void snapshot.refetch(),
    onAttemptChanged: (a) => {
      setAttempts((prev) => new Map(prev).set(a.attemptId, a));
      setLastUpdate(new Date().toISOString());
    },
    onProgress: (m) => patch(m.attemptId, (a) => ({ ...a, answered: m.answered, questionCount: m.questionCount })),
    onHeartbeat: (m) => patch(m.attemptId, (a) => ({ ...a, online: m.online, lastHeartbeatAt: m.at })),
    onEnded: (m) => patch(m.attemptId, (a) => ({ ...a, status: m.status, online: false })),
    onViolation: (m) => {
      const name = attemptsRef.current.get(m.attemptId)?.fullName ?? "";
      patch(m.attemptId, (a) => ({
        ...a,
        violationCount: a.violationCount + 1,
        warningCount: a.warningCount + (m.action === "Warned" ? 1 : 0),
        status: m.action === "Terminated" ? "TerminatedViolation" : a.status,
      }));
      setFlash((prev) => new Map(prev).set(m.attemptId, { type: m.type, key: Date.now() }));
      toast.show({
        title: t("live.violationToast", { name, type: violationLabel(m.type) }),
        tone: m.action === "Terminated" ? "danger" : "warning",
      });
      if (soundRef.current) beep();
    },
  });
  const list = useMemo(() => [...attempts.values()].sort((a, b) => a.fullName.localeCompare(b.fullName)), [attempts]);
  const counters = useMemo(
    () => ({
      total: test?.assignedStudents ?? 0,
      active: list.filter((a) => a.status === "InProgress" || a.status === "Paused").length,
      terminated: list.filter((a) => TERMINATED_STATUSES.includes(a.status)).length,
      notStarted: test?.notStarted ?? 0,
      finished: test
        ? Math.max(
            test.finished,
            list.filter((a) => a.status === "Submitted" || a.status === "AutoSubmittedTimeout").length,
          )
        : 0,
    }),
    [list, test],
  );
  const shown = applyFilter(list, filter);

  if (snapshot.isError && !test) {
    return <ErrorState message={describeError(snapshot.error).message} onRetry={() => void snapshot.refetch()} />;
  }

  return (
    <div className="flex flex-col gap-6">
      <Link to={`/teacher/tests/${testId}/results`} className={cn(buttonClasses("ghost", "sm"), "self-start")}>
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("results.title")}
      </Link>
      <PageHeader
        title={test?.title ?? t("live.title")}
        description={t("live.title")}
        actions={
          <div className="flex flex-wrap items-center gap-2">
            <span role="status" className={cn("text-sm", status === "live" ? "text-success" : "text-warning")}>
              {t(`live.status.${status}`)}
              {lastUpdate ? ` · ${t("live.lastUpdate", { time: time(lastUpdate) })}` : ""}
            </span>
            <IconButton
              label={sound ? t("live.soundOff") : t("live.soundOn")}
              icon={
                sound ? (
                  <Volume2 className="size-4" aria-hidden="true" />
                ) : (
                  <VolumeX className="size-4" aria-hidden="true" />
                )
              }
              onClick={() => setSound((s) => !s)}
              aria-pressed={sound}
            />
            <Button variant="secondary" size="sm" onClick={() => setDialog({ kind: "addTimeAll", attempt: null })}>
              <Timer className="size-4" aria-hidden="true" />
              {t("live.addTimeAll.button")}
            </Button>
          </div>
        }
      />

      <dl className="grid grid-cols-2 gap-3 sm:grid-cols-5">
        {(
          [
            ["total", counters.total],
            ["active", counters.active],
            ["notStarted", counters.notStarted],
            ["terminated", counters.terminated],
            ["finished", counters.finished],
          ] as const
        ).map(([key, value]) => (
          <div key={key} className="rounded-[var(--radius-card)] border border-line bg-surface p-4">
            <dt className="text-sm text-muted">{t(`live.counters.${key}`)}</dt>
            <dd
              className={cn(
                "mt-1 font-mono text-2xl font-semibold tabular-nums",
                key === "terminated" && value ? "text-danger" : "text-fg",
              )}
            >
              {test ? value : "—"}
            </dd>
          </div>
        ))}
      </dl>

      <Tabs<LiveFilter>
        label={t("live.filter")}
        value={filter}
        onChange={setFilter}
        items={[
          { value: "all", label: t("live.filters.all"), count: list.length },
          { value: "inProgress", label: t("live.filters.inProgress"), count: counters.active },
          { value: "terminated", label: t("live.filters.terminated"), count: counters.terminated },
          { value: "notStarted", label: t("live.filters.notStarted"), count: counters.notStarted },
        ]}
      >
        {() =>
          !test ? (
            <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
              {Array.from({ length: 8 }, (_, i) => (
                <Skeleton key={i} className="h-36" />
              ))}
            </div>
          ) : filter === "notStarted" ? (
            <EmptyState
              title={t("live.notStartedTitle", { count: counters.notStarted })}
              description={t("live.notStartedText")}
            />
          ) : shown.length === 0 ? (
            <EmptyState title={t("live.empty")} />
          ) : (
            <ul className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4" aria-label={t("live.students")}>
              {shown.map((a) => (
                <li key={a.attemptId} className="[contain-intrinsic-size:auto_10rem] [content-visibility:auto]">
                  <LiveTile
                    attempt={a}
                    offsetMs={offset}
                    flash={flash.get(a.attemptId)}
                    onAction={(kind) => setDialog({ kind, attempt: a })}
                  />
                </li>
              ))}
            </ul>
          )
        }
      </Tabs>

      {dialog?.kind === "restore" && dialog.attempt ? (
        <RestoreDialog
          open
          onClose={() => setDialog(null)}
          attemptId={dialog.attempt.attemptId}
          testId={testId}
          studentName={dialog.attempt.fullName}
          remainingSeconds={dialog.attempt.remainingSeconds}
          durationMinutes={Math.round(
            (Date.parse(dialog.attempt.deadlineAt) - Date.parse(dialog.attempt.startedAt)) / 60000,
          )}
        />
      ) : null}
      {dialog && dialog.kind !== "restore" ? (
        <TimeActionDialog
          open
          onClose={() => setDialog(null)}
          kind={dialog.kind === "forceEnd" ? "forceEnd" : "addTime"}
          attemptId={dialog.kind === "addTimeAll" ? null : (dialog.attempt?.attemptId ?? null)}
          testId={testId}
          studentName={dialog.attempt?.fullName ?? ""}
        />
      ) : null}
    </div>
  );
}

/** Remaining seconds on the server clock (offset from the snapshot). */
function useRemaining(deadlineAt: string, offsetMs: number, running: boolean): number {
  const compute = () => Math.max(0, (Date.parse(deadlineAt) - (Date.now() + offsetMs)) / 1000);
  const [left, setLeft] = useState(compute);
  useEffect(() => {
    setLeft(compute());
    if (!running) return;
    const id = window.setInterval(() => setLeft(compute()), 1000);
    return () => window.clearInterval(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- compute reads the same inputs
  }, [deadlineAt, offsetMs, running]);
  return left;
}

export const LiveTile = memo(function LiveTile({
  attempt: a,
  offsetMs,
  flash,
  onAction,
}: {
  attempt: LiveAttempt;
  offsetMs: number;
  flash: { type: string; key: number } | undefined;
  onAction: (kind: "addTime" | "forceEnd" | "restore") => void;
}) {
  const { t } = useTranslation("teacher");
  const running = a.status === "InProgress" || a.status === "Paused";
  const terminated = TERMINATED_STATUSES.includes(a.status);
  const left = useRemaining(a.deadlineAt, offsetMs, running);
  return (
    <article
      key={flash?.key}
      aria-label={a.fullName}
      className={cn(
        "flex h-full flex-col gap-2 rounded-[var(--radius-card)] border bg-surface p-4",
        terminated ? "border-danger" : "border-line",
        flash && "violation-flash",
      )}
    >
      <header className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <h3 className="truncate font-medium text-fg">{a.fullName}</h3>
          <p className="flex items-center gap-1.5 text-xs text-muted">
            <span
              className={cn("size-2 rounded-full", a.online ? "bg-success" : "bg-line-strong")}
              aria-hidden="true"
            />
            {a.online ? t("live.online") : t("live.offline")}
          </p>
        </div>
        <StatusBadge status={a.status as BadgeStatus} />
      </header>
      <ProgressBar
        value={a.questionCount ? (a.answered / a.questionCount) * 100 : 0}
        label={t("live.progress", { answered: a.answered, total: a.questionCount })}
      />
      <p className="flex justify-between text-xs tabular-nums text-muted">
        <span>{t("live.progress", { answered: a.answered, total: a.questionCount })}</span>
        <span className="font-mono">{running ? formatDuration(left) : "—"}</span>
      </p>
      {a.violationCount ? (
        <p className="text-xs text-danger">
          {t("live.violations", { count: a.violationCount })}
          {flash ? ` · ${violationLabel(flash.type)}` : ""}
        </p>
      ) : null}
      <div className="mt-auto flex flex-wrap gap-1 pt-1">
        {running ? (
          <>
            <IconButton
              size="sm"
              label={t("attempt.addTime.button")}
              icon={<Timer className="size-4" aria-hidden="true" />}
              onClick={() => onAction("addTime")}
            />
            <IconButton
              size="sm"
              label={t("attempt.forceEnd.button")}
              icon={<Square className="size-4" aria-hidden="true" />}
              onClick={() => onAction("forceEnd")}
            />
          </>
        ) : null}
        {terminated ? (
          <IconButton
            size="sm"
            label={t("attempt.restore.button")}
            icon={<RotateCcw className="size-4" aria-hidden="true" />}
            onClick={() => onAction("restore")}
          />
        ) : null}
        <Link
          to={`/teacher/attempts/${a.attemptId}`}
          className={buttonClasses("ghost", "sm")}
          aria-label={t("live.open", { name: a.fullName })}
        >
          <ExternalLink className="size-4" aria-hidden="true" />
        </Link>
      </div>
    </article>
  );
});
