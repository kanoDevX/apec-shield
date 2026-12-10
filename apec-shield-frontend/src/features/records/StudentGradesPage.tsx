import "./locales";

import { GraduationCap } from "lucide-react";
import { useTranslation } from "react-i18next";

import { PageHeader } from "@/components/ui/Header";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useFormatDateTime } from "@/features/shared/hooks";
import { describeError } from "@/lib/errors";

import { type StudentModuleGrades, useMyGrades } from "./api";

/** `/student/grades` (ТЗ 11 §1): one card per module with the published items and the final grade. */
export function StudentGradesPage() {
  const { t } = useTranslation("records");
  const grades = useMyGrades();

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t("myGrades.title")} description={t("myGrades.description")} />
      {grades.isError ? (
        <ErrorState message={describeError(grades.error).message} onRetry={() => void grades.refetch()} />
      ) : grades.isPending ? (
        <div className="grid gap-4 md:grid-cols-2">
          <Skeleton className="h-48" />
          <Skeleton className="h-48" />
        </div>
      ) : grades.data.modules.length === 0 ? (
        <EmptyState icon={GraduationCap} title={t("myGrades.empty")} description={t("myGrades.emptyText")} />
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {grades.data.modules.map((m) => (
            <ModuleCard key={m.moduleId} module={m} />
          ))}
        </div>
      )}
    </div>
  );
}

function ModuleCard({ module: m }: { module: StudentModuleGrades }) {
  const { t } = useTranslation("records");
  const { date } = useFormatDateTime();
  return (
    <section
      aria-labelledby={`grades-${m.moduleId}`}
      className="flex flex-col gap-4 rounded-[var(--radius-card)] border border-line bg-surface p-5"
    >
      <header className="flex items-start justify-between gap-3">
        <div>
          <h2 id={`grades-${m.moduleId}`} className="font-semibold text-fg">
            {m.subjectName}
          </h2>
          <p className="text-sm text-muted">
            <span className="font-mono">{m.code}</span> · {m.semesterName}
          </p>
        </div>
        {m.final ? (
          <div
            className="text-right"
            aria-label={t("myGrades.finalLabel", { percent: m.final.percent, letter: m.final.letter })}
          >
            <p className="font-mono text-2xl font-semibold text-fg">{m.final.letter}</p>
            <p className="text-xs text-muted tabular-nums">
              {Math.round(m.final.percent * 10) / 10}% · {t("myGrades.gpa", { gpa: m.final.gpa.toFixed(2) })} ·{" "}
              {t("myGrades.traditional", { grade: m.final.traditional })}
            </p>
          </div>
        ) : (
          <p className="max-w-40 text-right text-xs text-muted">{t("myGrades.noFinal")}</p>
        )}
      </header>
      {m.items.length ? (
        <table className="w-full text-sm">
          <caption className="sr-only">{t("myGrades.caption", { module: m.subjectName })}</caption>
          <thead>
            <tr className="text-left text-xs text-muted">
              <th scope="col" className="pb-2 font-medium">
                {t("myGrades.test")}
              </th>
              <th scope="col" className="pb-2 text-right font-medium">
                {t("myGrades.weight")}
              </th>
              <th scope="col" className="pb-2 text-right font-medium">
                {t("myGrades.result")}
              </th>
            </tr>
          </thead>
          <tbody className="divide-y divide-line">
            {m.items.map((i) => (
              <tr key={i.testId}>
                <th scope="row" className="py-2 pr-3 text-left font-normal">
                  <span className="block text-fg">{i.title}</span>
                  <span className="text-xs text-muted">{t("myGrades.published", { date: date(i.publishedAt) })}</span>
                </th>
                <td className="py-2 text-right tabular-nums text-muted">{i.weight}%</td>
                <td className="py-2 text-right tabular-nums">
                  {i.percent === null ? (
                    <span className="text-muted">—</span>
                  ) : (
                    <>
                      <span className="text-fg">{Math.round(i.percent * 10) / 10}%</span>{" "}
                      <span className="font-mono font-semibold">{i.letter}</span>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : (
        <p className="text-sm text-muted">{t("myGrades.nothingYet")}</p>
      )}
    </section>
  );
}
