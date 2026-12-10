import { useMutation, useQueryClient } from "@tanstack/react-query";
import {
  ArrowLeft,
  CheckCircle2,
  CircleDashed,
  Clock,
  MinusCircle,
  RotateCcw,
  Square,
  Timer,
  XCircle,
} from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";
import { Bar, CartesianGrid, Cell, ComposedChart, ResponsiveContainer, Scatter, Tooltip, XAxis, YAxis } from "recharts";

import { RichText } from "@/components/editor/RichTextEditor";
import { type AttemptStatus as BadgeStatus, StatusBadge } from "@/components/ui/Badge";
import { Button, buttonClasses } from "@/components/ui/Button";
import { Switch } from "@/components/ui/Choice";
import { PageHeader } from "@/components/ui/Header";
import { DocumentsButton } from "@/features/records/DocumentsMenu";
import { Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { answerText } from "@/features/ai/integrity/signals";
import { IntegrityPanel } from "@/features/ai/integrity/IntegrityPanel";
import { useFormatDateTime } from "@/features/shared/hooks";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";

import {
  type AttemptDetail,
  type AttemptQuestion,
  resultKeys,
  resultsApi,
  TERMINATED_STATUSES,
  useAttempt,
  useTestStatistics,
} from "./api";
import { RestoreDialog, TimeActionDialog } from "./AttemptActions";
import { answerKeyText, CHART, formatDuration, formatPercent, VIOLATION_ICONS, violationLabel } from "./format";

/** `/teacher/attempts/:attemptId` (prompt 07 §2). */
export function AttemptDetailPage() {
  const { attemptId = "" } = useParams();
  const attempt = useAttempt(attemptId);
  if (attempt.isError) {
    return <ErrorState message={describeError(attempt.error).message} onRetry={() => void attempt.refetch()} />;
  }
  if (!attempt.data) {
    return (
      <div className="flex flex-col gap-4" aria-busy="true">
        <Skeleton className="h-10 w-1/2" />
        <Skeleton className="h-64" />
      </div>
    );
  }
  return <AttemptView attempt={attempt.data} />;
}

export function correctness(q: AttemptQuestion): "correct" | "wrong" | "partial" | "pending" | "unanswered" {
  if (!q.answer) return "unanswered";
  if (q.needsManualGrading && !q.manuallyGraded) return "pending";
  if (q.isCorrect === true) return "correct";
  if (q.isCorrect === false) return (q.pointsAwarded ?? 0) > 0 ? "partial" : "wrong";
  return "pending";
}

const CORRECTNESS_ICON = {
  correct: CheckCircle2,
  wrong: XCircle,
  partial: MinusCircle,
  pending: Clock,
  unanswered: CircleDashed,
} as const;
const CORRECTNESS_COLOR = {
  correct: CHART.primary,
  wrong: CHART.danger,
  partial: CHART.amber,
  pending: CHART.amber,
  unanswered: CHART.grey,
} as const;

function AttemptView({ attempt }: { attempt: AttemptDetail }) {
  const { t } = useTranslation("teacher");
  const { dateTime } = useFormatDateTime();
  const [dialog, setDialog] = useState<"restore" | "addTime" | "forceEnd" | null>(null);
  const terminated = TERMINATED_STATUSES.includes(attempt.status);
  const running = attempt.status === "InProgress" || attempt.status === "Paused";
  const start = Date.parse(attempt.startedAt);
  const end = attempt.endedAt ? Date.parse(attempt.endedAt) : Date.now();
  const limitSeconds = Math.max(0, (Date.parse(attempt.deadlineAt) - start) / 1000);
  const usedSeconds = Math.max(0, (Math.min(end, Date.parse(attempt.deadlineAt)) - start) / 1000);

  const scrollTo = (position: number) => {
    const el = document.getElementById(`answer-${position}`);
    el?.scrollIntoView({ block: "start" });
    el?.focus({ preventScroll: true });
  };

  return (
    <div className="flex flex-col gap-6">
      <Link to={`/teacher/tests/${attempt.testId}/results`} className={cn(buttonClasses("ghost", "sm"), "self-start")}>
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("attempt.back")}
      </Link>
      <PageHeader
        title={attempt.fullName}
        description={`${attempt.userName} · ${attempt.testTitle} · ${t("attempt.number", { number: attempt.attemptNumber })}`}
        actions={
          <div className="flex flex-wrap gap-2">
            {terminated ? (
              <DocumentsButton
                context={{ kind: "test", testId: attempt.testId, attemptId: attempt.attemptId, terminated: true }}
              />
            ) : null}
            {terminated ? (
              <Button onClick={() => setDialog("restore")}>
                <RotateCcw className="size-4" aria-hidden="true" />
                {t("attempt.restore.button")}
              </Button>
            ) : null}
            {running ? (
              <>
                <Button variant="secondary" onClick={() => setDialog("addTime")}>
                  <Timer className="size-4" aria-hidden="true" />
                  {t("attempt.addTime.button")}
                </Button>
                <Button variant="danger" onClick={() => setDialog("forceEnd")}>
                  <Square className="size-4" aria-hidden="true" />
                  {t("attempt.forceEnd.button")}
                </Button>
              </>
            ) : null}
          </div>
        }
      />

      <section className="grid gap-4 rounded-[var(--radius-card)] border border-line bg-surface p-5 md:grid-cols-[auto_1fr]">
        <ScoreRing percent={attempt.percent} pending={attempt.gradingStatus === "PendingManual"} />
        <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-2 lg:grid-cols-3">
          <Fact label={t("attempt.status")}>
            <span className="flex flex-wrap items-center gap-2">
              <StatusBadge status={attempt.status as BadgeStatus} />
              {attempt.endedReason ? <span className="text-muted">{attempt.endedReason}</span> : null}
            </span>
          </Fact>
          <Fact label={t("attempt.score")}>
            {attempt.score !== null ? `${attempt.score} / ${attempt.maxScore}` : "—"}
            {attempt.passed !== null ? (
              <span className={attempt.passed ? "ml-2 text-success" : "ml-2 text-danger"}>
                {attempt.passed ? t("attempt.passed") : t("attempt.failed")}
              </span>
            ) : null}
          </Fact>
          <Fact label={t("attempt.timeUsed")}>
            <span className="tabular-nums">
              {formatDuration(usedSeconds)} / {formatDuration(limitSeconds)}
            </span>
          </Fact>
          <Fact label={t("attempt.started")}>{dateTime(attempt.startedAt)}</Fact>
          <Fact label={t("attempt.ended")}>{attempt.endedAt ? dateTime(attempt.endedAt) : "—"}</Fact>
          <Fact label={t("attempt.violations")}>
            {attempt.violationCount} · {t("attempt.warnings", { count: attempt.warningCount })}
          </Fact>
          <Fact label={t("attempt.client")} wide>
            <span className="break-all text-muted">{attempt.startUserAgent ?? "—"}</span>
          </Fact>
        </dl>
      </section>

      <div className="grid gap-6 xl:grid-cols-[1fr_24rem]">
        <div className="flex min-w-0 flex-col gap-6">
          <TimingChart attempt={attempt} onPick={scrollTo} />
          <VisitStrip attempt={attempt} />
          <AnswersList attempt={attempt} />
        </div>
        <div className="flex flex-col gap-6">
          <ViolationTimeline attempt={attempt} />
          <IntegrityPanel
            attemptId={attempt.attemptId}
            report={attempt.integrity}
            onQuestion={(questionId) => {
              const q = attempt.questions.find((x) => x.questionId === questionId);
              if (q) scrollTo(q.position);
            }}
          />
          <RestoreHistory attempt={attempt} />
        </div>
      </div>

      <RestoreDialog
        open={dialog === "restore"}
        onClose={() => setDialog(null)}
        attemptId={attempt.attemptId}
        testId={attempt.testId}
        studentName={attempt.fullName}
        remainingSeconds={attempt.remainingSeconds}
        durationMinutes={Math.round(limitSeconds / 60)}
      />
      <TimeActionDialog
        open={dialog === "addTime" || dialog === "forceEnd"}
        kind={dialog === "forceEnd" ? "forceEnd" : "addTime"}
        onClose={() => setDialog(null)}
        attemptId={attempt.attemptId}
        testId={attempt.testId}
        studentName={attempt.fullName}
      />
    </div>
  );
}

function Fact({ label, children, wide }: { label: string; children: React.ReactNode; wide?: boolean }) {
  return (
    <div className={cn("flex flex-col gap-1", wide && "sm:col-span-2 lg:col-span-3")}>
      <dt className="text-xs font-medium text-muted">{label}</dt>
      <dd className="text-fg">{children}</dd>
    </div>
  );
}

/** Score ring: static SVG arc, number in the middle (no colour-only meaning). */
export function ScoreRing({ percent, pending }: { percent: number | null; pending?: boolean }) {
  const { t } = useTranslation("teacher");
  const r = 42;
  const c = 2 * Math.PI * r;
  const value = Math.max(0, Math.min(100, percent ?? 0));
  return (
    <figure
      className="flex flex-col items-center gap-1"
      aria-label={t("attempt.scoreRing", { value: formatPercent(percent) })}
    >
      <svg viewBox="0 0 100 100" className="size-28" aria-hidden="true">
        <circle cx="50" cy="50" r={r} fill="none" stroke="var(--color-line)" strokeWidth="8" />
        <circle
          cx="50"
          cy="50"
          r={r}
          fill="none"
          stroke="var(--color-primary)"
          strokeWidth="8"
          strokeLinecap="round"
          strokeDasharray={`${(c * value) / 100} ${c}`}
          transform="rotate(-90 50 50)"
        />
        <text x="50" y="55" textAnchor="middle" className="fill-fg font-mono text-lg font-semibold">
          {percent === null ? "—" : `${Math.round(percent)}%`}
        </text>
      </svg>
      {pending ? <figcaption className="text-xs text-warning">{t("attempt.pendingManual")}</figcaption> : null}
    </figure>
  );
}

/** Chart card with a "show as table" toggle (text alternative, prompt 07 acceptance). */
export function ChartCard({
  title,
  table,
  children,
  description,
}: {
  title: string;
  table: React.ReactNode;
  children: React.ReactNode;
  description?: string;
}) {
  const { t } = useTranslation("teacher");
  const [asTable, setAsTable] = useState(false);
  return (
    <section
      className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-5"
      aria-label={title}
    >
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="text-sm font-semibold text-fg">{title}</h2>
          {description ? <p className="text-xs text-muted">{description}</p> : null}
        </div>
        <Switch checked={asTable} onChange={setAsTable} label={t("charts.asTable")} />
      </div>
      {asTable ? <div className="overflow-x-auto">{table}</div> : children}
    </section>
  );
}

function TimingChart({ attempt, onPick }: { attempt: AttemptDetail; onPick: (position: number) => void }) {
  const { t } = useTranslation("teacher");
  const stats = useTestStatistics(attempt.testId);
  const medians = useMemo(
    () => new Map((stats.data?.items ?? []).map((i) => [i.questionId, i.medianTimeMs])),
    [stats.data],
  );
  const rows = attempt.questions.map((q) => {
    const median = medians.get(q.questionId);
    return {
      position: q.position,
      label: `${q.position}`,
      seconds: Math.round(q.totalTimeMs / 100) / 10,
      median: median === null || median === undefined ? null : Math.round(median / 100) / 10,
      state: correctness(q),
    };
  });
  // First render animates once; later data updates do not replay.
  const [animate] = useState(true);
  const height = Math.max(160, rows.length * 28 + 40);

  return (
    <ChartCard
      title={t("attempt.timing.title")}
      description={t("attempt.timing.description")}
      table={
        <table className="w-full text-sm">
          <thead className="text-left text-xs text-muted">
            <tr>
              <th className="py-1">{t("attempt.timing.question")}</th>
              <th className="py-1 text-right">{t("attempt.timing.seconds")}</th>
              <th className="py-1 text-right">{t("attempt.timing.median")}</th>
              <th className="py-1">{t("attempt.timing.result")}</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.position} className="border-t border-line">
                <td className="py-1">
                  <button
                    type="button"
                    className="text-primary underline-offset-2 hover:underline"
                    onClick={() => onPick(r.position)}
                  >
                    {t("attempt.questionN", { number: r.position })}
                  </button>
                </td>
                <td className="py-1 text-right tabular-nums">{r.seconds}</td>
                <td className="py-1 text-right tabular-nums">{r.median ?? "—"}</td>
                <td className="py-1">{t(`attempt.correctness.${r.state}`)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      }
    >
      <div style={{ height }}>
        <ResponsiveContainer width="100%" height="100%">
          <ComposedChart data={rows} layout="vertical" margin={{ left: 8, right: 16, top: 4, bottom: 4 }}>
            <CartesianGrid horizontal={false} stroke={CHART.line} />
            <XAxis type="number" unit=" s" stroke={CHART.grey} fontSize={12} />
            <YAxis type="category" dataKey="label" width={32} stroke={CHART.grey} fontSize={12} />
            <Tooltip
              formatter={(value, name) => [
                `${String(value)} s`,
                name === "median" ? t("attempt.timing.median") : t("attempt.timing.seconds"),
              ]}
              labelFormatter={(label) => t("attempt.questionN", { number: String(label) })}
            />
            <Bar
              dataKey="seconds"
              isAnimationActive={animate}
              cursor="pointer"
              onClick={(_data: unknown, index: number) => {
                const row = rows[index];
                if (row) onPick(row.position);
              }}
              barSize={14}
            >
              {rows.map((r) => (
                <Cell key={r.position} fill={CORRECTNESS_COLOR[r.state]} />
              ))}
            </Bar>
            <Scatter dataKey="median" fill={CHART.ink} shape="diamond" isAnimationActive={false} />
          </ComposedChart>
        </ResponsiveContainer>
      </div>
      <ul className="flex flex-wrap gap-4 text-xs text-muted">
        {(["correct", "partial", "wrong", "pending", "unanswered"] as const).map((k) => {
          const Icon = CORRECTNESS_ICON[k];
          return (
            <li key={k} className="flex items-center gap-1">
              <Icon className="size-3.5" style={{ color: CORRECTNESS_COLOR[k] }} aria-hidden="true" />
              {t(`attempt.correctness.${k}`)}
            </li>
          );
        })}
        <li className="flex items-center gap-1">◆ {t("attempt.timing.median")}</li>
      </ul>
    </ChartCard>
  );
}

/** Gantt-like strip of question visits over the attempt; violations as vertical lines. */
function VisitStrip({ attempt }: { attempt: AttemptDetail }) {
  const { t } = useTranslation("teacher");
  const start = Date.parse(attempt.startedAt);
  const end = Math.max(
    start + 1000,
    attempt.endedAt ? Date.parse(attempt.endedAt) : Date.now(),
    ...attempt.visits.map((v) => (v.leftAt ? Date.parse(v.leftAt) : Date.parse(v.enteredAt))),
  );
  const span = end - start;
  const pct = (iso: string) => ((Date.parse(iso) - start) / span) * 100;
  if (!attempt.visits.length) return null;
  return (
    <section
      className="flex flex-col gap-2 rounded-[var(--radius-card)] border border-line bg-surface p-5"
      aria-label={t("attempt.visits.title")}
    >
      <h2 className="text-sm font-semibold text-fg">{t("attempt.visits.title")}</h2>
      <div
        className="relative h-10 overflow-hidden rounded-[var(--radius-control)] bg-sunken"
        role="img"
        aria-label={t("attempt.visits.summary", {
          visits: attempt.visits.length,
          violations: attempt.violations.length,
        })}
      >
        {attempt.visits.map((v, i) => {
          const left = pct(v.enteredAt);
          const right = v.leftAt ? pct(v.leftAt) : left + 0.5;
          return (
            <span
              key={`${v.position}-${i}`}
              title={t("attempt.questionN", { number: v.position })}
              className={cn(
                "absolute inset-y-1 rounded-sm border border-surface",
                v.position % 2 ? "bg-primary/70" : "bg-primary/40",
              )}
              style={{ left: `${left}%`, width: `${Math.max(0.4, right - left)}%` }}
            />
          );
        })}
        {attempt.violations.map((v) => (
          <span
            key={v.id}
            title={violationLabel(v.type)}
            className={cn("absolute inset-y-0 w-0.5", v.action === "Terminated" ? "bg-danger" : "bg-warning")}
            style={{ left: `${pct(v.serverTimestamp)}%` }}
          />
        ))}
      </div>
      <p className="flex justify-between text-xs tabular-nums text-muted">
        <span>0:00</span>
        <span>{formatDuration(span / 1000)}</span>
      </p>
    </section>
  );
}

function ViolationTimeline({ attempt }: { attempt: AttemptDetail }) {
  const { t } = useTranslation("teacher");
  const { time } = useFormatDateTime();
  const events = [...attempt.violations].sort((a, b) => a.serverTimestamp.localeCompare(b.serverTimestamp));
  return (
    <section
      className="rounded-[var(--radius-card)] border border-line bg-surface p-5"
      aria-labelledby="violations-title"
    >
      <h2 id="violations-title" className="mb-3 text-sm font-semibold text-fg">
        {t("attempt.timeline.title")}
      </h2>
      {events.length === 0 ? (
        <p className="text-sm text-muted">{t("attempt.timeline.empty")}</p>
      ) : (
        <ol className="relative flex flex-col gap-3 border-l border-line pl-4">
          {events.map((e) => {
            const Icon = VIOLATION_ICONS[e.type] ?? CircleDashed;
            const ended = e.action === "Terminated";
            return (
              <li
                key={e.id}
                className={cn(
                  "relative rounded-[var(--radius-control)] px-2 py-1.5 text-sm",
                  ended && "bg-danger-tint",
                )}
              >
                <span
                  className={cn(
                    "absolute -left-[1.4rem] top-2 flex size-4 items-center justify-center rounded-full bg-surface",
                    ended ? "text-danger" : "text-muted",
                  )}
                >
                  <Icon className="size-3.5" aria-hidden="true" />
                </span>
                <span className={cn("font-medium", ended ? "text-danger" : "text-fg")}>{violationLabel(e.type)}</span>
                <span className="block text-xs text-muted">
                  <time dateTime={e.serverTimestamp}>{time(e.serverTimestamp)}</time>
                  {e.durationMs
                    ? ` · ${t("attempt.timeline.duration", { seconds: (e.durationMs / 1000).toFixed(1) })}`
                    : ""}
                  {" · "}
                  {t(`attempt.timeline.action.${e.action}`)}
                </span>
              </li>
            );
          })}
        </ol>
      )}
    </section>
  );
}

function RestoreHistory({ attempt }: { attempt: AttemptDetail }) {
  const { t } = useTranslation("teacher");
  const { dateTime } = useFormatDateTime();
  if (!attempt.restorations.length) return null;
  return (
    <section
      className="rounded-[var(--radius-card)] border border-line bg-surface p-5"
      aria-labelledby="restores-title"
    >
      <h2 id="restores-title" className="mb-3 text-sm font-semibold text-fg">
        {t("attempt.restores.title")}
      </h2>
      <ul className="flex flex-col gap-3 text-sm">
        {attempt.restorations.map((r) => (
          <li key={r.id} className="flex flex-col gap-0.5">
            <span className="font-medium text-fg">
              {t(`attempt.restores.mode.${r.mode}`)}
              {r.extraMinutes ? ` · +${t("attempt.minutes", { count: r.extraMinutes })}` : ""}
            </span>
            <span className="text-xs text-muted">
              {r.teacherName} · {dateTime(r.createdAt)}
            </span>
            <span className="text-fg">{r.reason}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}

function AnswersList({ attempt }: { attempt: AttemptDetail }) {
  const { t } = useTranslation("teacher");
  return (
    <section className="flex flex-col gap-3" aria-labelledby="answers-title">
      <h2 id="answers-title" className="text-base font-semibold text-fg">
        {t("attempt.answers")}
      </h2>
      <ol className="flex flex-col gap-3">
        {attempt.questions.map((q) => (
          <li key={q.questionId}>
            <AnswerCard attemptId={attempt.attemptId} testId={attempt.testId} q={q} />
          </li>
        ))}
      </ol>
    </section>
  );
}

export function AnswerCard({ attemptId, testId, q }: { attemptId: string; testId: string; q: AttemptQuestion }) {
  const { t } = useTranslation("teacher");
  const toast = useToast();
  const queryClient = useQueryClient();
  const state = correctness(q);
  const Icon = CORRECTNESS_ICON[state];
  const gradable = q.type === "Essay" || q.needsManualGrading;
  const [points, setPoints] = useState<number | null>(q.pointsAwarded);
  const [comment, setComment] = useState(q.teacherComment ?? "");
  const pointsOk = points !== null && points >= 0 && points <= q.maxPoints;

  const grade = useMutation({
    mutationFn: () =>
      resultsApi.grade(attemptId, [{ questionId: q.questionId, points: points ?? 0, comment: comment.trim() || null }]),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: resultKeys.attempt(attemptId) });
      void queryClient.invalidateQueries({ queryKey: resultKeys.listAll(testId) });
      toast.show({ title: t("attempt.graded"), tone: "success" });
    },
    onError: (error) => toast.show({ title: describeError(error).message, tone: "danger" }),
  });

  return (
    <article
      id={`answer-${q.position}`}
      tabIndex={-1}
      aria-label={t("attempt.questionN", { number: q.position })}
      className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-5 outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
    >
      <header className="flex flex-wrap items-center justify-between gap-2 text-sm">
        <span className="font-semibold text-muted">{t("attempt.questionN", { number: q.position })}</span>
        <span className="flex items-center gap-1.5" style={{ color: CORRECTNESS_COLOR[state] }}>
          <Icon className="size-4" aria-hidden="true" />
          <span>{t(`attempt.correctness.${state}`)}</span>
          <span className="tabular-nums text-fg">
            · {q.pointsAwarded ?? "—"} / {q.maxPoints}
          </span>
        </span>
      </header>
      <RichText html={q.text} className="text-sm text-fg" />
      <dl className="grid gap-3 text-sm sm:grid-cols-2">
        <div>
          <dt className="text-xs font-medium text-muted">{t("attempt.studentAnswer")}</dt>
          <dd className="whitespace-pre-wrap text-fg">{answerText(q, q.answer)}</dd>
        </div>
        <div>
          <dt className="text-xs font-medium text-muted">{t("attempt.correctAnswer")}</dt>
          <dd className="text-fg">{answerKeyText(q)}</dd>
        </div>
      </dl>
      <p className="text-xs tabular-nums text-muted">
        {t("attempt.stats", {
          time: formatDuration(q.totalTimeMs / 1000),
          visits: q.visitCount,
          changes: q.answerChangeCount,
        })}
      </p>
      {gradable ? (
        <form
          className="flex flex-col gap-3 rounded-[var(--radius-control)] bg-sunken p-3"
          onSubmit={(e) => {
            e.preventDefault();
            if (pointsOk) grade.mutate();
          }}
        >
          <div className="max-w-[10rem]">
            <NumberInput
              label={t("attempt.points", { max: q.maxPoints })}
              value={points}
              onChange={setPoints}
              min={0}
              max={q.maxPoints}
              step={0.5}
              decimals={2}
              error={points !== null && !pointsOk ? t("attempt.pointsRange", { max: q.maxPoints }) : undefined}
            />
          </div>
          <Textarea
            label={t("attempt.comment")}
            value={comment}
            rows={2}
            maxLength={2000}
            onChange={(e) => setComment(e.target.value)}
          />
          <Button type="submit" size="sm" className="self-start" loading={grade.isPending} disabled={!pointsOk}>
            {t("attempt.saveGrade")}
          </Button>
        </form>
      ) : q.teacherComment ? (
        <p className="text-sm text-fg">
          {t("attempt.comment")}: {q.teacherComment}
        </p>
      ) : null}
    </article>
  );
}
