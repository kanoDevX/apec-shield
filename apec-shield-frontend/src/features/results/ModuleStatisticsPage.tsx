import { ArrowLeft } from "lucide-react";
import { useMemo } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";

import { buttonClasses } from "@/components/ui/Button";
import { PageHeader } from "@/components/ui/Header";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useFormatDateTime } from "@/features/shared/hooks";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";

import { type Gradebook, useGradebook, useModuleStatistics } from "./api";
import { formatPercent } from "./format";

/** Sequential green scale brand-50 → brand-700; text colour flips for contrast. Numbers are always printed. */
export function heatClass(percent: number | null): string {
  if (percent === null) return "bg-sunken text-muted";
  if (percent < 20) return "bg-brand-50 text-fg";
  if (percent < 40) return "bg-brand-100 text-fg";
  if (percent < 55) return "bg-brand-200 text-fg";
  if (percent < 70) return "bg-brand-300 text-fg";
  if (percent < 85) return "bg-brand-500 text-white";
  return "bg-brand-700 text-white";
}

export const AT_RISK_PERCENT = 50;

export function studentsAtRisk(gradebook: Gradebook) {
  return gradebook.students
    .map((s) => {
      const scored = s.cells.filter((c) => c.percent !== null);
      const low = scored.filter((c) => (c.percent ?? 0) < AT_RISK_PERCENT).length;
      return { ...s, low, scored: scored.length };
    })
    .filter((s) => s.scored > 0 && (s.weightedPercent < AT_RISK_PERCENT || s.low >= 2))
    .sort((a, b) => a.weightedPercent - b.weightedPercent);
}

/** `/teacher/modules/:moduleId/statistics` (prompt 07 §4). */
export function ModuleStatisticsPage() {
  const { moduleId = "" } = useParams();
  const { t } = useTranslation("teacher");
  const { date } = useFormatDateTime();
  const stats = useModuleStatistics(moduleId);
  const gradebook = useGradebook(moduleId);
  const risk = useMemo(() => (gradebook.data ? studentsAtRisk(gradebook.data) : []), [gradebook.data]);

  return (
    <div className="flex flex-col gap-6">
      <Link to={`/teacher/modules/${moduleId}`} className={cn(buttonClasses("ghost", "sm"), "self-start")}>
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("stats.backToModule")}
      </Link>
      {stats.isError ? (
        <ErrorState message={describeError(stats.error).message} onRetry={() => void stats.refetch()} />
      ) : !stats.data ? (
        <Skeleton className="h-96" />
      ) : (
        <>
          <PageHeader
            title={`${stats.data.subjectName} · ${stats.data.code}`}
            description={t("stats.moduleTitle", { students: stats.data.students })}
          />
          <dl className="grid grid-cols-2 gap-3 sm:grid-cols-4">
            {(
              [
                ["tests", String(stats.data.tests.length)],
                ["students", String(stats.data.students)],
                ["mean", formatPercent(stats.data.overall.mean, 1)],
                ["passRate", formatPercent(stats.data.overall.passRate)],
              ] as const
            ).map(([k, v]) => (
              <div key={k} className="rounded-[var(--radius-card)] border border-line bg-surface p-4">
                <dt className="text-sm text-muted">{t(`stats.module.${k}`)}</dt>
                <dd className="mt-1 font-mono text-2xl font-semibold tabular-nums text-fg">{v}</dd>
              </div>
            ))}
          </dl>

          <section className="flex flex-col gap-3" aria-labelledby="tests-title">
            <h2 id="tests-title" className="text-base font-semibold text-fg">
              {t("stats.module.overview")}
            </h2>
            <div className="card overflow-x-auto">
              <table className="w-full text-sm">
                <caption className="sr-only">{t("stats.module.overview")}</caption>
                <thead className="bg-sunken/60 text-left text-xs text-muted">
                  <tr>
                    <th className="px-3 py-2">{t("stats.module.test")}</th>
                    <th className="px-3 py-2">{t("stats.module.window")}</th>
                    <th className="px-3 py-2 text-right">{t("stats.module.completed")}</th>
                    <th className="px-3 py-2 text-right">{t("stats.module.terminated")}</th>
                    <th className="px-3 py-2 text-right">{t("stats.mean")}</th>
                    <th className="px-3 py-2 text-right">{t("stats.passRate")}</th>
                  </tr>
                </thead>
                <tbody>
                  {stats.data.tests.map((test) => (
                    <tr key={test.testId} className="border-t border-line">
                      <td className="px-3 py-2">
                        <Link
                          to={`/teacher/tests/${test.testId}/statistics`}
                          className="font-medium text-primary hover:underline"
                        >
                          {test.title}
                        </Link>
                      </td>
                      <td className="px-3 py-2 text-muted">
                        {date(test.availableFrom)} – {date(test.availableUntil)}
                      </td>
                      <td className="px-3 py-2 text-right tabular-nums">
                        {test.completed} / {test.started}
                      </td>
                      <td className={cn("px-3 py-2 text-right tabular-nums", test.terminated && "text-danger")}>
                        {test.terminated}
                      </td>
                      <td className="px-3 py-2 text-right tabular-nums">{formatPercent(test.scores.mean, 1)}</td>
                      <td className="px-3 py-2 text-right tabular-nums">{formatPercent(test.scores.passRate)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>

          {gradebook.data ? (
            <>
              <Heatmap gradebook={gradebook.data} />
              <section className="flex flex-col gap-3" aria-labelledby="risk-title">
                <h2 id="risk-title" className="text-base font-semibold text-fg">
                  {t("stats.module.atRisk")}
                </h2>
                <p className="text-sm text-muted">{t("stats.module.atRiskHint", { percent: AT_RISK_PERCENT })}</p>
                {risk.length === 0 ? (
                  <p className="text-sm text-fg">{t("stats.module.noRisk")}</p>
                ) : (
                  <ul className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
                    {risk.map((s) => (
                      <li
                        key={s.studentId}
                        className="rounded-[var(--radius-card)] border border-line bg-surface p-3 text-sm"
                      >
                        <p className="font-medium text-fg">{s.fullName}</p>
                        <p className="text-muted">
                          {formatPercent(s.weightedPercent, 1)} · {t("stats.module.lowTests", { count: s.low })}
                        </p>
                      </li>
                    ))}
                  </ul>
                )}
              </section>
            </>
          ) : null}
        </>
      )}
    </div>
  );
}

function Heatmap({ gradebook }: { gradebook: Gradebook }) {
  const { t } = useTranslation("teacher");
  const items = [...gradebook.items].sort((a, b) => a.position - b.position);
  if (!items.length || !gradebook.students.length) {
    return <EmptyState title={t("stats.module.heatmapEmpty")} />;
  }
  return (
    <section className="flex flex-col gap-3" aria-labelledby="heat-title">
      <h2 id="heat-title" className="text-base font-semibold text-fg">
        {t("stats.module.heatmap")}
      </h2>
      <div className="card overflow-x-auto">
        <table className="w-full border-separate border-spacing-0.5 text-xs">
          <caption className="sr-only">{t("stats.module.heatmap")}</caption>
          <thead>
            <tr>
              <th className="px-2 py-1 text-left text-muted">{t("stats.module.student")}</th>
              {items.map((i) => (
                <th
                  key={i.testId}
                  className="max-w-[8rem] truncate px-2 py-1 text-left font-medium text-muted"
                  title={i.title}
                >
                  {i.title}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {gradebook.students.map((s) => {
              const cells = new Map(s.cells.map((c) => [c.testId, c]));
              return (
                <tr key={s.studentId}>
                  <th scope="row" className="whitespace-nowrap px-2 py-1 text-left font-normal text-fg">
                    {s.fullName}
                  </th>
                  {items.map((i) => {
                    const p = cells.get(i.testId)?.percent ?? null;
                    return (
                      <td
                        key={i.testId}
                        className={cn("rounded-sm px-2 py-1 text-center font-mono tabular-nums", heatClass(p))}
                      >
                        {p === null ? "—" : Math.round(p)}
                      </td>
                    );
                  })}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </section>
  );
}
