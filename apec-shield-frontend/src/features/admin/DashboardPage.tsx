import { ArrowRight, FileSpreadsheet, Plus, UserPlus } from "lucide-react";
import type { ReactNode } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { buttonClasses } from "@/components/ui/Button";
import { PageHeader } from "@/components/ui/Header";
import { Card, ErrorState, Skeleton } from "@/components/ui/States";
import { useCurrentUser } from "@/features/auth/guards";
import { describeError } from "@/lib/errors";
import { currentLocaleTag } from "@/lib/i18n";
import { useCountTo } from "@/lib/motion/useCountTo";
import { cn } from "@/lib/cn";

import { useGroups, useOverview } from "./api";
import { useFormatDateTime } from "./shared";

function Kpi({ label, value, detail, tone }: { label: string; value: number; detail?: ReactNode; tone?: "danger" }) {
  const ref = useCountTo<HTMLSpanElement>(value, { locale: currentLocaleTag() });
  return (
    <div className="card flex flex-col gap-1 p-4">
      <span className="text-sm text-muted">{label}</span>
      <span
        ref={ref}
        className={cn(
          "font-display text-3xl font-semibold tabular-nums",
          tone === "danger" && value > 0 && "text-danger",
        )}
      />
      {detail ? <span className="text-xs text-muted">{detail}</span> : null}
    </div>
  );
}

function TodayCard({ title, text, to }: { title: string; text: string; to: string }) {
  const { t } = useTranslation("admin");
  return (
    <Card title={title}>
      <div className="flex flex-col gap-3">
        <p className="text-sm text-muted">{text}</p>
        <Link
          to={to}
          className="inline-flex items-center gap-1 self-start text-sm font-medium text-primary hover:underline"
        >
          {t("dashboard.viewAll")}
          <ArrowRight className="size-4" aria-hidden="true" />
        </Link>
      </div>
    </Card>
  );
}

/** `/admin`: greeting, KPI row, "Today" cards and quick actions (R4 layout; no charts). */
export function DashboardPage() {
  const { t } = useTranslation("admin");
  const me = useCurrentUser();
  const overview = useOverview();
  const groups = useGroups();
  const format = useFormatDateTime();
  const data = overview.data;
  const firstName = me.user.fullName.split(/\s+/)[1] ?? me.user.fullName;

  return (
    <div className="flex flex-col gap-8">
      <PageHeader
        title={t("dashboard.greeting", { name: firstName })}
        description={t("dashboard.subtitle")}
        meta={data ? t("dashboard.updatedAt", { time: format.time(data.generatedAt) }) : undefined}
        actions={
          <div className="flex flex-wrap gap-2">
            <Link to="/admin/users?create=Teacher" className={buttonClasses("primary")}>
              <UserPlus className="size-4" aria-hidden="true" />
              {t("dashboard.quick.createTeacher")}
            </Link>
            <Link to="/admin/users/import" className={buttonClasses("secondary")}>
              <FileSpreadsheet className="size-4" aria-hidden="true" />
              {t("dashboard.quick.importStudents")}
            </Link>
            <Link to="/admin/groups?create=1" className={buttonClasses("secondary")}>
              <Plus className="size-4" aria-hidden="true" />
              {t("dashboard.quick.createGroup")}
            </Link>
          </div>
        }
      />

      {overview.isError ? (
        <ErrorState
          message={describeError(overview.error).message}
          traceId={describeError(overview.error).traceId}
          onRetry={() => void overview.refetch()}
        />
      ) : !data ? (
        <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-6">
          {Array.from({ length: 6 }, (_, i) => (
            <Skeleton key={i} className="h-24" />
          ))}
        </div>
      ) : (
        <>
          <section
            aria-label={t("dashboard.subtitle")}
            className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-6"
          >
            <Kpi label={t("dashboard.kpi.teachers")} value={data.teachers} />
            <Kpi label={t("dashboard.kpi.students")} value={data.students} />
            <Kpi label={t("dashboard.kpi.groups")} value={groups.data?.length ?? 0} />
            <Kpi label={t("dashboard.kpi.activeAttempts")} value={data.activeAttempts} />
            <Kpi
              label={t("dashboard.kpi.aiQueue")}
              value={data.aiJobsQueued}
              detail={t("dashboard.aiQueueDetail", {
                processing: data.aiJobsProcessing,
                failed: data.aiJobsFailedLast24Hours,
              })}
            />
            <Kpi label={t("dashboard.kpi.lockedOut")} value={data.lockedOutUsers} tone="danger" />
          </section>

          <section className="flex flex-col gap-3">
            <h2 className="text-lg font-semibold">{t("dashboard.today")}</h2>
            <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
              <TodayCard
                title={t("dashboard.lockedTitle")}
                text={
                  data.lockedOutUsers
                    ? t("dashboard.lockedText", { count: data.lockedOutUsers })
                    : t("dashboard.lockedNone")
                }
                to="/admin/users?status=locked"
              />
              <TodayCard
                title={t("dashboard.inactiveTitle")}
                text={t("dashboard.inactiveText", { count: data.inactiveUsers })}
                to="/admin/users?status=inactive"
              />
              <TodayCard
                title={t("dashboard.minorsTitle")}
                text={
                  data.minorsWithoutGuardianConsent
                    ? t("dashboard.minorsText", { count: data.minorsWithoutGuardianConsent })
                    : t("dashboard.minorsNone")
                }
                to="/admin/guardian-consents"
              />
              <TodayCard
                title={t("dashboard.aiFailedTitle")}
                text={
                  data.aiJobsFailedLast24Hours
                    ? t("dashboard.aiFailedText", { count: data.aiJobsFailedLast24Hours })
                    : t("dashboard.aiFailedNone")
                }
                to="/admin/audit?action=AI_JOB_FAILED"
              />
            </div>
          </section>
        </>
      )}
    </div>
  );
}
