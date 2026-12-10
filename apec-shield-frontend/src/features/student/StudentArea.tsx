import {
  CalendarClock,
  CheckCircle2,
  DoorOpen,
  ClipboardList,
  Clock,
  GraduationCap,
  Percent,
  PlayCircle,
  UserRound,
} from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { Badge, type Tone } from "@/components/ui/Badge";
import { buttonClasses } from "@/components/ui/Button";
import { PageHeader } from "@/components/ui/Header";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { RoleLayout } from "@/features/auth/components/RoleLayout";
import { useFeature } from "@/features/shared/features";
import { useFormatDateTime } from "@/features/shared/hooks";
import { serverNow } from "@/lib/server-clock";

import { type StudentTestState, type StudentTestSummary, useMyGradebook, useMyTests } from "./api";

/** Student area shell (lazy chunk). No AI features anywhere in it. */
export function StudentLayout() {
  const { t } = useTranslation("student");
  return (
    <RoleLayout
      nav={[
        {
          label: t("nav.group"),
          items: [
            { to: "/student", label: t("nav.dashboard"), icon: ClipboardList, end: true },
            { to: "/student/grades", label: t("nav.grades"), icon: GraduationCap },
            { to: "/student/profile", label: t("nav.profile"), icon: UserRound },
          ],
        },
      ]}
    />
  );
}

export const STATE_TONE: Record<StudentTestState, Tone> = {
  Upcoming: "neutral",
  Available: "brand",
  InProgress: "info",
  ResumeAllowed: "brand",
  Completed: "success",
  Terminated: "danger",
  Missed: "neutral",
};

/** Ticks every second on the server clock. */
export function useServerNow(intervalMs = 1000): number {
  const [now, setNow] = useState(serverNow);
  useEffect(() => {
    const id = window.setInterval(() => setNow(serverNow()), intervalMs);
    return () => window.clearInterval(id);
  }, [intervalMs]);
  return now;
}

export function formatCountdown(ms: number): string {
  const total = Math.max(0, Math.floor(ms / 1000));
  const days = Math.floor(total / 86400);
  const h = Math.floor((total % 86400) / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${days ? `${days}d ` : ""}${pad(h)}:${pad(m)}:${pad(s)}`;
}

export function StudentHome() {
  const { t } = useTranslation("student");
  const tests = useMyTests();
  const gradebook = useMyGradebook();
  const sessionsOn = useFeature("ExamSessions");

  const groups = useMemo(() => {
    const map = new Map<string, StudentTestSummary[]>();
    for (const test of tests.data ?? []) {
      const list = map.get(test.moduleName) ?? [];
      list.push(test);
      map.set(test.moduleName, list);
    }
    return [...map.entries()].sort(([a], [b]) => a.localeCompare(b));
  }, [tests.data]);

  const kpi = useMemo(() => {
    const list = tests.data ?? [];
    const percents = (gradebook.data?.modules ?? [])
      .flatMap((m) => m.items)
      .map((i) => i.percent)
      .filter((p): p is number => typeof p === "number");
    return {
      upcoming: list.filter((x) => x.state === "Upcoming" || x.state === "Available").length,
      completed: list.filter((x) => x.state === "Completed").length,
      average: percents.length ? Math.round(percents.reduce((a, b) => a + b, 0) / percents.length) : null,
    };
  }, [tests.data, gradebook.data]);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t("home.title")}
        actions={
          sessionsOn ? (
            <Link to="/student/join" className={buttonClasses("primary")}>
              <DoorOpen className="size-4" aria-hidden="true" />
              {t("home.joinSession")}
            </Link>
          ) : null
        }
      />

      <dl className="grid gap-3 sm:grid-cols-3">
        <Kpi icon={CalendarClock} label={t("home.kpiUpcoming")} value={tests.data ? String(kpi.upcoming) : "—"} />
        <Kpi icon={CheckCircle2} label={t("home.kpiCompleted")} value={tests.data ? String(kpi.completed) : "—"} />
        <Kpi icon={Percent} label={t("home.kpiAverage")} value={kpi.average === null ? "—" : `${kpi.average}%`} />
      </dl>

      {tests.isPending ? (
        <div className="grid gap-3 md:grid-cols-2">
          <Skeleton className="h-36" />
          <Skeleton className="h-36" />
        </div>
      ) : tests.isError ? (
        <ErrorState onRetry={() => void tests.refetch()} />
      ) : groups.length === 0 ? (
        <EmptyState title={t("home.emptyTitle")} description={t("home.text")} icon={ClipboardList} />
      ) : (
        groups.map(([module, list]) => (
          <section key={module} className="flex flex-col gap-3" aria-labelledby={`m-${module}`}>
            <h2 id={`m-${module}`} className="text-base font-semibold text-fg">
              {module}
            </h2>
            <ul className="grid gap-3 md:grid-cols-2">
              {list.map((test) => (
                <li key={test.id}>
                  <TestCard test={test} />
                </li>
              ))}
            </ul>
          </section>
        ))
      )}
    </div>
  );
}

function Kpi({ icon: Icon, label, value }: { icon: typeof Clock; label: string; value: string }) {
  return (
    <div className="flex items-center gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-4">
      <span className="flex size-10 items-center justify-center rounded-[var(--radius-control)] bg-brand-50 text-primary dark:bg-primary/10">
        <Icon className="size-5" aria-hidden="true" />
      </span>
      <div>
        <dt className="text-sm text-muted">{label}</dt>
        <dd className="font-mono text-xl font-semibold tabular-nums text-fg">{value}</dd>
      </div>
    </div>
  );
}

export function TestCard({ test }: { test: StudentTestSummary }) {
  const { t } = useTranslation("student");
  const { dateTime } = useFormatDateTime();
  const now = useServerNow();
  const opensIn = Date.parse(test.availableFrom) - now;
  const canOpen = ["Available", "InProgress", "ResumeAllowed"].includes(test.state);
  const resume = test.state === "InProgress" || test.state === "ResumeAllowed";

  return (
    <article className="flex h-full flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-4">
      <div className="flex items-start justify-between gap-3">
        <h3 className="font-semibold text-fg">{test.title}</h3>
        <Badge tone={STATE_TONE[test.state]}>{t(`state.${test.state}`)}</Badge>
      </div>
      <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm text-muted">
        <span>{t("card.duration", { count: test.durationMinutes })}</span>
        <span>{t("card.attempts", { used: test.attemptsUsed, allowed: test.attemptsAllowed })}</span>
        <span>{t("card.until", { date: dateTime(test.availableUntil) })}</span>
      </p>
      {test.state === "Upcoming" && opensIn > 0 ? (
        <p className="text-sm text-fg">
          {t("card.opensIn")} <span className="font-mono tabular-nums">{formatCountdown(opensIn)}</span>
        </p>
      ) : null}
      {test.state === "ResumeAllowed" ? <p className="text-sm text-primary">{t("card.restored")}</p> : null}
      {test.state === "Terminated" ? <p className="text-sm text-danger">{t("card.terminated")}</p> : null}
      {canOpen ? (
        <Link to={`/student/tests/${test.id}`} className={buttonClasses("primary", "sm", "mt-auto self-start")}>
          <PlayCircle className="size-4" aria-hidden="true" />
          {resume ? t("card.continue") : t("card.open")}
        </Link>
      ) : null}
    </article>
  );
}
