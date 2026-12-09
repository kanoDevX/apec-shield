import { ArrowLeft, Check, TriangleAlert } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";

import { buttonClasses } from "@/components/ui/Button";
import { PageHeader } from "@/components/ui/Header";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";
import { i18n } from "@/lib/i18n";
import { richTextToPlain } from "@/lib/sanitize";

import { type ItemStatistics, type ScoreSummary, type TestStatistics, useTestStatistics } from "./api";
import { ChartCard } from "./AttemptDetailPage";
import { CHART, formatDuration, formatPercent } from "./format";

const tr = (key: string, values?: Record<string, unknown>): string =>
  i18n.t(key as never, values as never) as unknown as string;

/**
 * Plain-language explanation of why a question should be reviewed (prompt 07 §4). Built from the numbers so the
 * teacher sees "Only 12% answered correctly…", plus the server's review codes.
 */
export function reviewNotes(item: ItemStatistics): string[] {
  const notes: string[] = [];
  const p = item.difficulty;
  const codes = new Set(item.reviewReasons);
  if (codes.has("TOO_HARD") || (p !== null && p < 0.3)) {
    notes.push(tr("teacher:stats.notes.tooHard", { percent: Math.round((p ?? 0) * 100) }));
  }
  if (codes.has("TOO_EASY") || (p !== null && p > 0.95)) {
    notes.push(tr("teacher:stats.notes.tooEasy", { percent: Math.round((p ?? 1) * 100) }));
  }
  if (codes.has("LOW_DISCRIMINATION")) notes.push(tr("teacher:stats.notes.lowDiscrimination"));
  for (const code of codes) {
    if (!["TOO_HARD", "TOO_EASY", "LOW_DISCRIMINATION"].includes(code))
      notes.push(tr("teacher:stats.notes.other", { code }));
  }
  return notes;
}

/** `/teacher/tests/:testId/statistics` (prompt 07 §4). */
export function StatisticsPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation("teacher");
  const stats = useTestStatistics(testId);
  return (
    <div className="flex flex-col gap-6">
      <Link to={`/teacher/tests/${testId}/results`} className={cn(buttonClasses("ghost", "sm"), "self-start")}>
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("results.title")}
      </Link>
      {stats.isError ? (
        <ErrorState message={describeError(stats.error).message} onRetry={() => void stats.refetch()} />
      ) : !stats.data ? (
        <Skeleton className="h-96" />
      ) : (
        <StatisticsView stats={stats.data} />
      )}
    </div>
  );
}

function StatisticsView({ stats }: { stats: TestStatistics }) {
  const { t } = useTranslation("teacher");
  const s = stats.scores;
  return (
    <>
      <PageHeader title={stats.title} description={t("stats.title")} />
      {s.count === 0 ? (
        <EmptyState title={t("stats.emptyTitle")} description={t("stats.emptyText")} />
      ) : (
        <>
          <dl className="grid grid-cols-2 gap-3 sm:grid-cols-4">
            <Stat label={t("stats.completed")} value={String(stats.completed)} />
            <Stat label={t("stats.mean")} value={formatPercent(s.mean, 1)} />
            <Stat label={t("stats.passRate")} value={formatPercent(s.passRate)} />
            <Stat label={t("stats.avgDuration")} value={formatDuration(stats.averageDurationSeconds)} />
          </dl>
          <div className="grid gap-6 lg:grid-cols-2">
            <Histogram stats={stats} />
            <div className="flex flex-col gap-6">
              <SpreadCard scores={s} />
              <PassDonut scores={s} />
            </div>
          </div>
          <ItemTable items={stats.items} />
          <Distractors items={stats.items} />
        </>
      )}
    </>
  );
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-[var(--radius-card)] border border-line bg-surface p-4">
      <dt className="text-sm text-muted">{label}</dt>
      <dd className="mt-1 font-mono text-2xl font-semibold tabular-nums text-fg">{value}</dd>
    </div>
  );
}

function Histogram({ stats }: { stats: TestStatistics }) {
  const { t } = useTranslation("teacher");
  const [animate] = useState(true);
  const rows = stats.histogram.map((b) => ({
    range: `${b.fromPercent}–${b.toPercent}`,
    count: b.count,
    from: b.fromPercent,
  }));
  return (
    <ChartCard
      title={t("stats.histogram")}
      description={t("stats.histogramHint", { pass: stats.passingPercent })}
      table={
        <table className="w-full text-sm">
          <thead className="text-left text-xs text-muted">
            <tr>
              <th className="py-1">{t("stats.range")}</th>
              <th className="py-1 text-right">{t("stats.students")}</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.range} className="border-t border-line">
                <td className="py-1">{r.range}%</td>
                <td className="py-1 text-right tabular-nums">{r.count}</td>
              </tr>
            ))}
          </tbody>
        </table>
      }
    >
      <div className="h-64">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={rows} margin={{ top: 16, right: 8, left: 0, bottom: 0 }}>
            <CartesianGrid vertical={false} stroke={CHART.line} />
            <XAxis dataKey="range" stroke={CHART.grey} fontSize={11} />
            <YAxis allowDecimals={false} stroke={CHART.grey} fontSize={11} width={28} />
            <Tooltip formatter={(v) => [String(v), t("stats.students")]} />
            <Bar dataKey="count" isAnimationActive={animate} label={{ position: "top", fontSize: 11, fill: CHART.ink }}>
              {rows.map((r) => (
                <Cell key={r.range} fill={r.from >= stats.passingPercent ? CHART.primary : CHART.grey} />
              ))}
            </Bar>
          </BarChart>
        </ResponsiveContainer>
      </div>
    </ChartCard>
  );
}

/** Box-plot-like strip: min, median, max (and mean) on a 0–100 % scale, every value also written out. */
function SpreadCard({ scores }: { scores: ScoreSummary }) {
  const { t } = useTranslation("teacher");
  const pos = (v: number | null) => `${Math.max(0, Math.min(100, v ?? 0))}%`;
  return (
    <section
      className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-5"
      aria-labelledby="spread-title"
    >
      <h2 id="spread-title" className="text-sm font-semibold text-fg">
        {t("stats.spread")}
      </h2>
      <div className="relative h-8" aria-hidden="true">
        <div className="absolute inset-x-0 top-1/2 h-px bg-line" />
        <div
          className="absolute top-1/2 h-3 -translate-y-1/2 rounded-sm bg-brand-200 dark:bg-primary/30"
          style={{ left: pos(scores.min), width: `calc(${pos(scores.max)} - ${pos(scores.min)})` }}
        />
        <div className="absolute top-0 h-8 w-0.5 bg-primary" style={{ left: pos(scores.median) }} />
        <div
          className="absolute top-1/2 size-2.5 -translate-x-1/2 -translate-y-1/2 rotate-45 bg-fg"
          style={{ left: pos(scores.mean) }}
        />
      </div>
      <dl className="grid grid-cols-5 gap-2 text-center text-xs">
        {(
          [
            ["min", scores.min],
            ["median", scores.median],
            ["mean", scores.mean],
            ["max", scores.max],
            ["stdDev", scores.stdDev],
          ] as const
        ).map(([k, v]) => (
          <div key={k}>
            <dt className="text-muted">{t(`stats.${k}`)}</dt>
            <dd className="font-mono tabular-nums text-fg">
              {k === "stdDev" ? (v?.toFixed(1) ?? "—") : formatPercent(v, 1)}
            </dd>
          </div>
        ))}
      </dl>
    </section>
  );
}

function PassDonut({ scores }: { scores: ScoreSummary }) {
  const { t } = useTranslation("teacher");
  const rate = scores.passRate ?? 0;
  const data = [
    { name: t("stats.passed"), value: rate, fill: CHART.primary },
    { name: t("stats.notPassed"), value: 100 - rate, fill: CHART.grey },
  ];
  return (
    <section
      className="flex items-center gap-4 rounded-[var(--radius-card)] border border-line bg-surface p-5"
      aria-label={t("stats.passRate")}
    >
      <div className="size-28" aria-hidden="true">
        <ResponsiveContainer width="100%" height="100%">
          <PieChart>
            <Pie
              data={data}
              dataKey="value"
              innerRadius="65%"
              outerRadius="100%"
              startAngle={90}
              endAngle={-270}
              isAnimationActive={false}
            >
              {data.map((d) => (
                <Cell key={d.name} fill={d.fill} />
              ))}
            </Pie>
          </PieChart>
        </ResponsiveContainer>
      </div>
      <div>
        <p className="font-mono text-2xl font-semibold tabular-nums text-fg">{formatPercent(scores.passRate)}</p>
        <p className="text-sm text-muted">{t("stats.passRateText", { count: scores.count })}</p>
      </div>
    </section>
  );
}

function ItemTable({ items }: { items: ItemStatistics[] }) {
  const { t } = useTranslation(["teacher"]);
  const fmt = (v: number | null, digits = 2) => (v === null ? "—" : v.toFixed(digits));
  return (
    <section className="flex flex-col gap-3" aria-labelledby="items-title">
      <h2 id="items-title" className="text-base font-semibold text-fg">
        {t("stats.items")}
      </h2>
      <p className="text-sm text-muted">{t("stats.itemsHint")}</p>
      <div className="card overflow-x-auto">
        <table className="w-full text-sm">
          <caption className="sr-only">{t("stats.items")}</caption>
          <thead className="bg-sunken/60 text-left text-xs text-muted">
            <tr>
              <th className="px-3 py-2">#</th>
              <th className="px-3 py-2">{t("stats.question")}</th>
              <th className="px-3 py-2">{t("stats.type")}</th>
              <th className="px-3 py-2 text-right">
                <abbr title={t("stats.pHelp")}>{t("stats.p")}</abbr>
              </th>
              <th className="px-3 py-2 text-right">
                <abbr title={t("stats.dHelp")}>{t("stats.d")}</abbr>
              </th>
              <th className="px-3 py-2 text-right">{t("stats.time")}</th>
              <th className="px-3 py-2">{t("stats.review")}</th>
            </tr>
          </thead>
          <tbody>
            {items.map((item) => {
              const notes = reviewNotes(item);
              return (
                <tr key={item.questionId} className="border-t border-line">
                  <td className="px-3 py-2 tabular-nums text-muted">{item.orderIndex + 1}</td>
                  <td className="max-w-md truncate px-3 py-2 text-fg" title={richTextToPlain(item.text)}>
                    {richTextToPlain(item.text)}
                  </td>
                  <td className="px-3 py-2 text-muted">
                    {t(`types.${item.type}.name` as "stats.p", { defaultValue: item.type })}
                  </td>
                  <td className="px-3 py-2 text-right tabular-nums">{fmt(item.difficulty)}</td>
                  <td className="px-3 py-2 text-right tabular-nums">{fmt(item.discrimination)}</td>
                  <td className="px-3 py-2 text-right tabular-nums">
                    {formatDuration(item.averageTimeMs === null ? null : item.averageTimeMs / 1000)} /{" "}
                    {formatDuration(item.medianTimeMs === null ? null : item.medianTimeMs / 1000)}
                  </td>
                  <td className="px-3 py-2">
                    {notes.length ? (
                      <div className="flex min-w-[14rem] flex-col gap-0.5">
                        <span className="inline-flex items-center gap-1 font-medium text-warning">
                          <TriangleAlert className="size-4" aria-hidden="true" />
                          {t("stats.check")}
                        </span>
                        {notes.map((n) => (
                          <span key={n} className="text-xs text-muted">
                            {n}
                          </span>
                        ))}
                      </div>
                    ) : (
                      <span className="text-muted">—</span>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function Distractors({ items }: { items: ItemStatistics[] }) {
  const { t } = useTranslation("teacher");
  const choice = items.filter((i) => i.options.length > 0);
  if (!choice.length) return null;
  return (
    <section className="flex flex-col gap-3" aria-labelledby="distractors-title">
      <h2 id="distractors-title" className="text-base font-semibold text-fg">
        {t("stats.distractors")}
      </h2>
      <div className="grid gap-4 lg:grid-cols-2">
        {choice.map((item) => {
          const total = item.options.reduce((sum, o) => sum + o.count, 0);
          return (
            <article
              key={item.questionId}
              className="flex flex-col gap-2 rounded-[var(--radius-card)] border border-line bg-surface p-4"
            >
              <h3 className="truncate text-sm font-medium text-fg" title={richTextToPlain(item.text)}>
                {item.orderIndex + 1}. {richTextToPlain(item.text)}
              </h3>
              <ul className="flex flex-col gap-1.5">
                {item.options.map((o) => {
                  const pct = total ? Math.round((o.count / total) * 100) : 0;
                  return (
                    <li key={o.optionId} className="grid grid-cols-[1fr_auto] items-center gap-x-3 text-xs">
                      <span className="flex items-center gap-1 truncate text-fg">
                        {o.isCorrect ? (
                          <Check className="size-3.5 shrink-0 text-success" aria-label={t("stats.correctOption")} />
                        ) : null}
                        {richTextToPlain(o.text)}
                      </span>
                      <span className="tabular-nums text-muted">
                        {pct}% ({o.count})
                      </span>
                      <span className="col-span-2 h-2 overflow-hidden rounded-full bg-sunken" aria-hidden="true">
                        <span
                          className={cn("block h-full", o.isCorrect ? "bg-primary" : "bg-ink-500 dark:bg-ink-300")}
                          style={{ width: `${pct}%` }}
                        />
                      </span>
                    </li>
                  );
                })}
              </ul>
            </article>
          );
        })}
      </div>
    </section>
  );
}
