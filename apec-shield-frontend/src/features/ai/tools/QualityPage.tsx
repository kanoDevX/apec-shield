import { useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertOctagon, ArrowLeft, Info, Lightbulb, ShieldCheck, Sparkles, TriangleAlert } from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";

import { Badge, type Tone } from "@/components/ui/Badge";
import { Button, buttonClasses } from "@/components/ui/Button";
import { PageHeader } from "@/components/ui/Header";
import { Select } from "@/components/ui/Input";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useFeature, useFeatures } from "@/features/shared/features";
import { useFormatDateTime } from "@/features/shared/hooks";
import { useQuestions, useTest } from "@/features/teacher/api";
import { describeError } from "@/lib/errors";
import gsap from "gsap";

import { prefersReducedMotion } from "@/lib/motion/setup";
import { duration, ease, stagger } from "@/lib/motion/tokens";

import "../locales";
import { aiApi, parseQualityIssues, type QualityIssue, type RiskLevel } from "../api";
import { useJobPolling } from "../useJobPolling";
import { AiBadge, JobProgress } from "./shared";

const ORDER: RiskLevel[] = ["High", "Medium", "Low"];
const TONE: Record<RiskLevel, Tone> = { High: "danger", Medium: "warning", Low: "info" };
const ICON = { High: AlertOctagon, Medium: TriangleAlert, Low: Info } as const;

/** AI quality review of a test: issues grouped High → Medium → Low; "Open in editor" goes to the question. */
export function QualityPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["ai", "teacher", "common"]);
  const [params, setParams] = useSearchParams();
  const jobId = params.get("job");
  const test = useTest(testId);
  const questions = useQuestions(testId);
  const features = useFeatures();
  const enabled = useFeature("AiQualityReview");
  const queryClient = useQueryClient();
  const format = useFormatDateTime();
  const { state, retry, stop } = useJobPolling(jobId);
  const reports = useQuery({
    queryKey: ["ai", "quality", testId],
    queryFn: ({ signal }) => aiApi.qualityReports(testId, signal),
    enabled: enabled && !!testId,
  });
  const [reportId, setReportId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (state.kind === "done") void queryClient.invalidateQueries({ queryKey: ["ai", "quality", testId] });
  }, [state.kind, queryClient, testId]);

  const back = (
    <Link to={`/teacher/tests/${testId}/edit`} className={buttonClasses("ghost", "sm")}>
      <ArrowLeft className="size-4" aria-hidden="true" />
      {t("ai:import.back")}
    </Link>
  );

  const numbers = useMemo(() => {
    const sorted = [...(questions.data ?? [])].sort((a, b) => a.orderIndex - b.orderIndex);
    return new Map(sorted.map((q, i) => [q.id, i + 1]));
  }, [questions.data]);

  if (test.isError)
    return <ErrorState message={describeError(test.error).message} onRetry={() => void test.refetch()} />;
  if (!test.data || features.isPending) return <Skeleton className="h-64 w-full" />;
  if (!enabled)
    return (
      <div className="mx-auto flex max-w-2xl flex-col gap-6">
        {back}
        <EmptyState icon={ShieldCheck} title={t("ai:unavailable")} />
      </div>
    );

  const run = async () => {
    setBusy(true);
    setError(null);
    try {
      const job = await aiApi.qualityReview(testId);
      setReportId(null);
      setParams({ job: job.jobId }, { replace: true });
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const waiting = jobId && state.kind !== "idle" && state.kind !== "done";
  const list = reports.data ?? [];
  const shown =
    state.kind === "done" && !reportId
      ? { issues: parseQualityIssues(state.job.result), createdAt: state.job.completedAt, model: state.job.modelUsed }
      : (() => {
          const r = list.find((x) => x.id === reportId) ?? list[0];
          return r ? { issues: parseQualityIssues(r.issues), createdAt: r.createdAt, model: r.modelUsed } : null;
        })();
  const editable = test.data.status === "Draft" && test.data.attemptCount === 0;

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      {back}
      <PageHeader
        title={t("ai:tools.quality.title", { title: test.data.title })}
        description={t("ai:tools.quality.description")}
        actions={
          <div className="flex items-center gap-2">
            <AiBadge />
            <Button
              onClick={() => void run()}
              loading={busy}
              disabled={!!waiting}
              leftIcon={<Sparkles className="size-4" aria-hidden="true" />}
            >
              {t("ai:tools.quality.run")}
            </Button>
          </div>
        }
      />
      {error ? (
        <p
          role="alert"
          className="rounded-[var(--radius-card)] border border-danger/40 bg-danger-tint px-4 py-3 text-sm"
        >
          {error}
        </p>
      ) : null}
      {waiting ? (
        <JobProgress
          state={state}
          line={t("ai:tools.quality.progress")}
          onRetry={retry}
          onCancel={() => {
            stop();
            setParams({}, { replace: true });
          }}
        />
      ) : null}
      {list.length > 1 ? (
        <div className="w-72">
          <Select
            label={t("ai:tools.quality.history")}
            value={reportId ?? (state.kind === "done" ? "" : (list[0]?.id ?? ""))}
            onChange={(e) => setReportId(e.target.value || null)}
            options={[
              ...(state.kind === "done" ? [{ value: "", label: "—" }] : []),
              ...list.map((r) => ({ value: r.id, label: format.dateTime(r.createdAt) })),
            ]}
          />
        </div>
      ) : null}
      {!waiting && shown ? (
        <Issues
          issues={shown.issues}
          meta={[
            shown.createdAt ? format.dateTime(shown.createdAt) : null,
            shown.model ? t("ai:tools.quality.model", { model: shown.model }) : null,
          ]
            .filter(Boolean)
            .join(" · ")}
          numberOf={(id) => (id ? (numbers.get(id) ?? null) : null)}
          testId={testId}
          editable={editable}
        />
      ) : null}
      {!waiting && !shown && reports.isSuccess ? (
        <EmptyState icon={ShieldCheck} title={t("ai:tools.quality.none")} />
      ) : null}
    </div>
  );
}

function Issues({
  issues,
  meta,
  numberOf,
  testId,
  editable,
}: {
  issues: QualityIssue[];
  meta: string;
  numberOf: (id: string | null) => number | null;
  testId: string;
  editable: boolean;
}) {
  const { t } = useTranslation(["ai", "common"]);
  const navigate = useNavigate();
  const root = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const el = root.current;
    if (!el || prefersReducedMotion()) return;
    const ctx = gsap.context(() => {
      gsap.from("[data-issue]", {
        opacity: 0,
        y: 8,
        duration: duration.medium,
        ease: ease.entrance,
        stagger: stagger.list,
      });
    }, el);
    return () => ctx.revert();
  }, [issues]);

  if (issues.length === 0)
    return <EmptyState icon={ShieldCheck} title={t("ai:tools.quality.noIssues")} description={meta} />;

  return (
    <div ref={root} className="flex flex-col gap-6">
      <p className="text-sm text-muted">
        {t("ai:tools.quality.count", { count: issues.length })} · {meta}
      </p>
      {ORDER.map((level) => {
        const group = issues.filter((i) => i.severity === level);
        if (group.length === 0) return null;
        const Icon = ICON[level];
        return (
          <section key={level} aria-labelledby={`sev-${level}`} className="flex flex-col gap-3">
            <h2 id={`sev-${level}`} className="flex items-center gap-2 text-base font-semibold">
              <Badge tone={TONE[level]} icon={Icon}>
                {t(`ai:tools.quality.severity.${level}`)}
              </Badge>
              <span className="text-sm font-normal text-muted tabular">{group.length}</span>
            </h2>
            <ul className="flex flex-col gap-3">
              {group.map((issue, i) => {
                const number = numberOf(issue.questionId);
                return (
                  <li key={`${issue.code}-${i}`} data-issue className="card flex flex-col gap-2 p-4">
                    <div className="flex flex-wrap items-center gap-2 text-sm">
                      <span className="font-semibold">
                        {number ? t("ai:tools.quality.question", { number }) : t("ai:tools.quality.general")}
                      </span>
                      <code className="rounded bg-sunken px-1.5 py-0.5 font-mono text-xs text-muted">{issue.code}</code>
                    </div>
                    <p className="text-sm text-fg">{issue.message}</p>
                    {issue.suggestion ? (
                      <p className="flex gap-2 rounded-[var(--radius-control)] bg-brand-50/70 px-3 py-2 text-sm dark:bg-primary/10">
                        <Lightbulb className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
                        <span>
                          <span className="font-medium">{t("ai:tools.quality.suggestion")}: </span>
                          {issue.suggestion}
                        </span>
                      </p>
                    ) : null}
                    {number && issue.questionId ? (
                      <Button
                        size="sm"
                        variant="secondary"
                        className="self-start"
                        title={editable ? undefined : t("ai:tools.quality.readOnly")}
                        onClick={() => void navigate(`/teacher/tests/${testId}/edit?question=${issue.questionId}`)}
                      >
                        {t("ai:tools.quality.apply")}
                      </Button>
                    ) : null}
                  </li>
                );
              })}
            </ul>
          </section>
        );
      })}
    </div>
  );
}
