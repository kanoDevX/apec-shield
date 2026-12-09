import { BookOpen, CalendarClock, FolderOpen, Plus, Radio as LiveIcon, Users } from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate } from "react-router";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Switch } from "@/components/ui/Choice";
import { PageHeader } from "@/components/ui/Header";
import { Input } from "@/components/ui/Input";
import { Pagination } from "@/components/ui/Pagination";
import { SpotlightCard } from "@/components/ui/SpotlightCard";
import { Card, EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useDebounced, useFormatDateTime } from "@/features/shared/hooks";
import { describeError } from "@/lib/errors";
import { utcIsoToZonedInput, zonedInputToUtcIso } from "@/lib/time";

import { type Module, type TodayTest, useModules, useToday } from "./api";
import { ModuleDialog } from "./dialogs";

function ModuleCard({ module }: { module: Module }) {
  const { t } = useTranslation("teacher");
  const format = useFormatDateTime();
  return (
    <SpotlightCard className={module.isArchived ? "opacity-70" : undefined}>
      <Link
        to={`/teacher/modules/${module.id}`}
        className="relative flex h-full flex-col gap-4 p-5 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
      >
        <div className="flex items-start justify-between gap-3">
          <div className="flex min-w-0 flex-col gap-1">
            <span className="font-mono text-xs text-muted">{module.code}</span>
            <h3 className="line-clamp-2 text-base font-semibold text-fg">{module.subjectName}</h3>
          </div>
          {module.activeAttemptCount > 0 ? (
            <Badge tone="success" dot>
              {t("home.activeNow", { count: module.activeAttemptCount })}
            </Badge>
          ) : module.isArchived ? (
            <Badge>{t("home.archived")}</Badge>
          ) : null}
        </div>
        <dl className="mt-auto grid grid-cols-2 gap-3 text-sm">
          <div className="flex items-center gap-2">
            <BookOpen className="size-4 text-muted" aria-hidden="true" />
            <dt className="sr-only">{t("home.tests")}</dt>
            <dd className="tabular-nums">{t("home.testsCount", { count: module.testCount })}</dd>
          </div>
          <div className="flex items-center gap-2">
            <Users className="size-4 text-muted" aria-hidden="true" />
            <dt className="sr-only">{t("home.students")}</dt>
            <dd className="tabular-nums">{t("home.studentsCount", { count: module.studentCount })}</dd>
          </div>
        </dl>
        <p className="text-xs text-muted">
          {module.semesterName ? `${module.semesterName} · ` : ""}
          {t("home.created", { date: format.date(module.createdAt) })}
        </p>
      </Link>
    </SpotlightCard>
  );
}

function TodayRow({ test }: { test: TodayTest }) {
  const { t } = useTranslation("teacher");
  const format = useFormatDateTime();
  return (
    <li className="flex flex-wrap items-center gap-3 py-3">
      <span className="w-28 font-mono text-sm tabular-nums text-muted">
        {format.time(test.availableFrom)}–{format.time(test.availableUntil)}
      </span>
      <span className="flex min-w-0 flex-1 flex-col">
        <Link
          to={`/teacher/tests/${test.testId}/edit`}
          className="truncate text-sm font-medium text-fg hover:underline"
        >
          {test.title}
        </Link>
        <span className="truncate text-xs text-muted">{test.moduleName}</span>
      </span>
      {test.isOpen ? (
        <Badge tone="success" dot>
          {t("home.openNow")}
        </Badge>
      ) : (
        <Badge tone="info">{t("home.startsAt", { time: format.time(test.availableFrom) })}</Badge>
      )}
      {test.activeAttemptCount > 0 ? (
        <Link
          to={`/teacher/tests/${test.testId}/monitor`}
          className="inline-flex items-center gap-1.5 rounded-full bg-brand-50 px-2.5 py-0.5 text-xs font-medium text-primary hover:bg-brand-100 dark:bg-primary/15"
        >
          <LiveIcon className="size-3.5" aria-hidden="true" />
          {t("home.monitor", { count: test.activeAttemptCount })}
        </Link>
      ) : null}
    </li>
  );
}

/** End of today in the college zone (the "Today" panel window). */
function endOfToday(timeZone: string): string {
  const day = utcIsoToZonedInput(new Date().toISOString(), timeZone).slice(0, 10);
  const end = zonedInputToUtcIso(`${day}T23:59`, timeZone);
  return end ?? new Date(Date.now() + 24 * 3600 * 1000).toISOString();
}

/** `/teacher`: my modules (grid) and today's tests. */
export function TeacherHome() {
  const { t } = useTranslation(["teacher", "common"]);
  const navigate = useNavigate();
  const format = useFormatDateTime();
  const [search, setSearch] = useState("");
  const debounced = useDebounced(search.trim());
  const [showArchived, setShowArchived] = useState(false);
  const [page, setPage] = useState(1);
  const [creating, setCreating] = useState(false);
  const modules = useModules({ search: debounced || undefined, includeArchived: showArchived, page, pageSize: 24 });
  const until = useMemo(() => endOfToday(format.timeZone), [format.timeZone]);
  const today = useToday(until);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t("teacher:home.title")}
        description={t("teacher:home.description")}
        actions={
          <Button leftIcon={<Plus className="size-4" aria-hidden="true" />} onClick={() => setCreating(true)}>
            {t("teacher:home.newModule")}
          </Button>
        }
      />

      <Card title={t("teacher:home.today")} description={t("teacher:home.todayText")} padded={false}>
        {today.isPending ? (
          <div className="flex flex-col gap-2 p-5">
            <Skeleton className="h-6 w-full" />
            <Skeleton className="h-6 w-2/3" />
          </div>
        ) : today.isError ? (
          <div className="p-5">
            <ErrorState message={describeError(today.error).message} onRetry={() => void today.refetch()} />
          </div>
        ) : today.data.length === 0 ? (
          <p className="flex items-center gap-2 px-5 py-4 text-sm text-muted">
            <CalendarClock className="size-4" aria-hidden="true" />
            {t("teacher:home.todayEmpty")}
          </p>
        ) : (
          <ul className="divide-y divide-line px-5">
            {today.data.map((test) => (
              <TodayRow key={test.testId} test={test} />
            ))}
          </ul>
        )}
      </Card>

      <section aria-labelledby="my-modules" className="flex flex-col gap-4">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <h2 id="my-modules" className="text-lg font-semibold">
            {t("teacher:home.myModules")}
          </h2>
          <div className="flex flex-wrap items-center gap-4">
            <Input
              label={t("teacher:home.search")}
              hideLabel
              type="search"
              placeholder={t("teacher:home.search")}
              value={search}
              onChange={(e) => {
                setSearch(e.target.value);
                setPage(1);
              }}
              containerClassName="w-full sm:w-72"
            />
            <Switch
              checked={showArchived}
              onChange={(v) => {
                setShowArchived(v);
                setPage(1);
              }}
              label={t("teacher:home.showArchived")}
            />
          </div>
        </div>
        {modules.isError ? (
          <ErrorState message={describeError(modules.error).message} onRetry={() => void modules.refetch()} />
        ) : modules.isPending ? (
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
            {[0, 1, 2].map((i) => (
              <Skeleton key={i} className="h-40" />
            ))}
          </div>
        ) : modules.data.items.length === 0 ? (
          <EmptyState
            icon={FolderOpen}
            title={debounced ? t("teacher:home.noMatches") : t("teacher:home.empty")}
            description={debounced ? undefined : t("teacher:home.emptyText")}
            action={
              debounced ? undefined : (
                <Button leftIcon={<Plus className="size-4" aria-hidden="true" />} onClick={() => setCreating(true)}>
                  {t("teacher:home.newModule")}
                </Button>
              )
            }
          />
        ) : (
          <>
            <ul className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
              {modules.data.items.map((m) => (
                <li key={m.id}>
                  <ModuleCard module={m} />
                </li>
              ))}
            </ul>
            {modules.data.totalCount > modules.data.pageSize ? (
              <Pagination
                page={modules.data.page}
                pageSize={modules.data.pageSize}
                total={modules.data.totalCount}
                onPageChange={setPage}
              />
            ) : null}
          </>
        )}
      </section>

      <ModuleDialog
        open={creating}
        onClose={() => setCreating(false)}
        onCreated={(m) => {
          setCreating(false);
          void modules.refetch();
          void navigate(`/teacher/modules/${m.id}`);
        }}
      />
    </div>
  );
}
