import { useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, Equal, ScanSearch, Users } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";

import { RiskBadge } from "@/components/ui/Badge";
import { Button, buttonClasses } from "@/components/ui/Button";
import { Drawer } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { type Column, Table } from "@/components/ui/Table";
import { useToast } from "@/components/ui/Toast";
import { useFormatDateTime } from "@/features/shared/hooks";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";
import { richTextToPlain } from "@/lib/sanitize";

import "../locales";
import {
  aiApi,
  aiKeys,
  type AttemptDetail,
  type CohortPair,
  parsePairs,
  useAttemptDetail,
  useIntegrityReports,
  useTestResults,
} from "../api";
import { useJobPolling } from "../useJobPolling";
import { IntegrityDisclaimer, IntegrityPanel } from "./IntegrityPanel";
import { answerKeyOf, answerText } from "./signals";

type Row = CohortPair & { nameA: string; nameB: string; key: string };

const pct = (v: number) => `${Math.round(v * 100)}%`;

type Match = "sameWrong" | "same" | "different";

export function compareAnswers(a: AttemptDetail, b: AttemptDetail) {
  return a.questions.map((qa) => {
    const qb = b.questions.find((q) => q.questionId === qa.questionId) ?? null;
    const keyA = answerKeyOf(qa.answer);
    const keyB = qb ? answerKeyOf(qb.answer) : null;
    let match: Match = "different";
    if (keyA !== null && keyA === keyB)
      match = qa.isCorrect === false && qb?.isCorrect === false ? "sameWrong" : "same";
    return { question: qa, other: qb, match };
  });
}

function ComparisonDrawer({ row, onClose }: { row: Row | null; onClose: () => void }) {
  const { t } = useTranslation(["ai", "teacher"]);
  const a = useAttemptDetail(row?.attemptIdA ?? null);
  const b = useAttemptDetail(row?.attemptIdB ?? null);
  const items = a.data && b.data ? compareAnswers(a.data, b.data) : [];
  const error = a.error ?? b.error;

  return (
    <Drawer
      open={!!row}
      onClose={onClose}
      size="xl"
      title={row ? t("ai:cohort.compareTitle", { a: row.nameA, b: row.nameB }) : ""}
      description={t("ai:cohort.compareText")}
    >
      {row ? (
        <div className="flex flex-col gap-4">
          <IntegrityDisclaimer />
          <div className="flex flex-wrap gap-2 text-xs">
            <span className="rounded-full bg-warning-tint px-2 py-0.5 font-medium text-fg">
              {t("ai:cohort.legendSameWrong")}
            </span>
            <span className="rounded-full bg-brand-50 px-2 py-0.5 font-medium text-fg dark:bg-primary/15">
              {t("ai:cohort.legendSame")}
            </span>
          </div>
          {error ? <ErrorState message={describeError(error).message} /> : null}
          {!a.data || !b.data ? (
            error ? null : (
              <Skeleton className="h-64 w-full" />
            )
          ) : (
            <ol className="flex flex-col gap-3">
              <li className="grid grid-cols-2 gap-3 px-3 text-sm font-semibold" aria-hidden="true">
                <span>{row.nameA}</span>
                <span>{row.nameB}</span>
              </li>
              {items.map(({ question, other, match }) => (
                <li
                  key={question.questionId}
                  className={cn(
                    "rounded-[var(--radius-control)] border border-line p-3",
                    match === "sameWrong" && "border-warning/50 bg-warning-tint",
                    match === "same" && "bg-brand-50 dark:bg-primary/10",
                  )}
                >
                  <p className="mb-2 text-sm font-medium">
                    {t("teacher:builder.questionN", { number: question.position })}:{" "}
                    {richTextToPlain(question.text).slice(0, 160)}
                  </p>
                  {match !== "different" ? (
                    <p className="mb-2 inline-flex items-center gap-1 text-xs font-semibold">
                      <Equal className="size-3.5" aria-hidden="true" />
                      {match === "sameWrong" ? t("ai:cohort.markerSameWrong") : t("ai:cohort.markerSame")}
                    </p>
                  ) : null}
                  <div className="grid grid-cols-2 gap-3 text-sm">
                    {[
                      { q: question, name: row.nameA },
                      { q: other, name: row.nameB },
                    ].map(({ q, name }) => (
                      <div key={name} className="flex flex-col gap-1">
                        <span className="sr-only">{name}</span>
                        <span className="whitespace-pre-line break-words">
                          {q ? answerText(q, q.answer) : t("ai:cohort.noAnswer")}
                        </span>
                        {q && q.isCorrect !== null ? (
                          <span className={cn("text-xs", q.isCorrect ? "text-success" : "text-danger")}>
                            {q.isCorrect ? t("ai:cohort.correct") : t("ai:cohort.wrong")} ·{" "}
                            {Math.round(q.totalTimeMs / 1000)} s
                          </span>
                        ) : null}
                      </div>
                    ))}
                  </div>
                </li>
              ))}
            </ol>
          )}
          <div className="flex flex-wrap gap-2">
            <Link to={`/teacher/attempts/${row.attemptIdA}/integrity`} className={buttonClasses("secondary", "sm")}>
              {t("ai:cohort.openAttempt", { name: row.nameA })}
            </Link>
            <Link to={`/teacher/attempts/${row.attemptIdB}/integrity`} className={buttonClasses("secondary", "sm")}>
              {t("ai:cohort.openAttempt", { name: row.nameB })}
            </Link>
          </div>
        </div>
      ) : null}
    </Drawer>
  );
}

/** `/teacher/tests/:testId/integrity`: suspicious pairs of the class. */
export function CohortPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["ai", "common"]);
  const toast = useToast();
  const format = useFormatDateTime();
  const queryClient = useQueryClient();
  const reports = useIntegrityReports(testId);
  const results = useTestResults(testId);
  const [jobId, setJobId] = useState<string | null>(null);
  const [starting, setStarting] = useState(false);
  const [open, setOpen] = useState<Row | null>(null);
  const { state } = useJobPolling(jobId);

  useEffect(() => {
    if (state.kind === "done" || state.kind === "failed" || state.kind === "timeout") {
      setJobId(null);
      void queryClient.invalidateQueries({ queryKey: aiKeys.reports(testId) });
      if (state.kind !== "done") toast.show({ title: t("ai:cohort.analyseFailed"), tone: "danger" });
    }
  }, [state, testId, queryClient, toast, t]);

  const cohort = (reports.data ?? []).filter((r) => r.kind === "Cohort")[0] ?? null;
  const names = useMemo(() => {
    const map = new Map<string, string>();
    for (const r of results.data?.rows.items ?? []) if (r.attemptId) map.set(r.attemptId, r.fullName);
    return map;
  }, [results.data]);

  const rows: Row[] = useMemo(
    () =>
      (cohort ? parsePairs(cohort.report.signalsJson) : []).map((p, i) => ({
        ...p,
        key: `${p.attemptIdA}-${p.attemptIdB}-${i}`,
        nameA: names.get(p.attemptIdA) ?? t("ai:cohort.studentN", { number: 1 }),
        nameB: names.get(p.attemptIdB) ?? t("ai:cohort.studentN", { number: 2 }),
      })),
    [cohort, names, t],
  );

  const analyse = async () => {
    setStarting(true);
    try {
      const { jobId: id } = await aiApi.analyseCohort(testId);
      setJobId(id);
    } catch (error) {
      toast.show({ title: describeError(error).message, tone: "danger" });
    } finally {
      setStarting(false);
    }
  };

  const columns: Column<Row>[] = [
    { key: "a", header: t("ai:cohort.columns.a"), cell: (r) => <span className="font-medium">{r.nameA}</span> },
    { key: "b", header: t("ai:cohort.columns.b"), cell: (r) => <span className="font-medium">{r.nameB}</span> },
    { key: "level", header: t("ai:cohort.columns.level"), cell: (r) => <RiskBadge level={r.level} /> },
    {
      key: "shared",
      header: t("ai:cohort.columns.shared"),
      align: "right",
      cell: (r) => (
        <span className="tabular-nums">
          {r.sharedWrongAnswers} ({pct(r.sharedWrongRate)})
        </span>
      ),
    },
    {
      key: "sync",
      header: t("ai:cohort.columns.sync"),
      align: "right",
      hideBelow: "sm",
      cell: (r) => <span className="tabular-nums">{pct(r.answerSyncScore)}</span>,
    },
    {
      key: "essay",
      header: t("ai:cohort.columns.essay"),
      align: "right",
      hideBelow: "md",
      cell: (r) =>
        r.essaySimilarity === null ? (
          <span className="text-muted">—</span>
        ) : (
          <span className="tabular-nums">{pct(r.essaySimilarity)}</span>
        ),
    },
    {
      key: "open",
      header: <span className="sr-only">{t("ai:cohort.columns.compare")}</span>,
      headerText: t("ai:cohort.columns.compare"),
      align: "right",
      cell: (r) => (
        <Button size="sm" variant="secondary" onClick={() => setOpen(r)}>
          {t("ai:cohort.compare")}
        </Button>
      ),
    },
  ];

  const analysing = jobId !== null;

  return (
    <div className="flex flex-col gap-6">
      <Link to={`/teacher/tests/${testId}/edit`} className={cn(buttonClasses("ghost", "sm"), "self-start")}>
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("ai:cohort.back")}
      </Link>
      <PageHeader
        title={t("ai:cohort.title")}
        description={results.data ? results.data.title : undefined}
        actions={
          <Button
            leftIcon={<ScanSearch className="size-4" aria-hidden="true" />}
            loading={starting || analysing}
            onClick={() => void analyse()}
          >
            {analysing ? t("ai:cohort.analysing") : t("ai:cohort.analyse")}
          </Button>
        }
      />
      <IntegrityDisclaimer />
      {reports.isError ? (
        <ErrorState message={describeError(reports.error).message} onRetry={() => void reports.refetch()} />
      ) : (
        <>
          {cohort ? (
            <p className="whitespace-pre-line text-sm text-fg">
              {cohort.report.summaryText}
              <span className="mt-1 block text-xs text-muted">
                {t("ai:integrity.generated", { date: format.dateTime(cohort.report.generatedAt) })}
              </span>
            </p>
          ) : null}
          <Table
            caption={t("ai:cohort.title")}
            columns={columns}
            rows={rows}
            getRowId={(r) => r.key}
            loading={reports.isPending}
            empty={
              <EmptyState
                icon={Users}
                title={cohort ? t("ai:cohort.noPairs") : t("ai:cohort.notAnalysed")}
                description={cohort ? t("ai:cohort.noPairsText") : t("ai:cohort.notAnalysedText")}
              />
            }
          />
        </>
      )}
      <ComparisonDrawer row={open} onClose={() => setOpen(null)} />
    </div>
  );
}

/** `/teacher/attempts/:attemptId/integrity` until the attempt detail page (prompt 07) hosts the panel. */
export function AttemptIntegrityPage() {
  const { attemptId = "" } = useParams();
  const { t } = useTranslation("ai");
  const attempt = useAttemptDetail(attemptId);
  if (attempt.isError)
    return <ErrorState message={describeError(attempt.error).message} onRetry={() => void attempt.refetch()} />;
  if (!attempt.data) return <Skeleton className="h-64 w-full" />;
  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <Link
        to={`/teacher/tests/${attempt.data.testId}/integrity`}
        className={cn(buttonClasses("ghost", "sm"), "self-start")}
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("cohort.title")}
      </Link>
      <PageHeader title={attempt.data.fullName} description={attempt.data.userName} />
      <IntegrityPanel attemptId={attemptId} report={attempt.data.integrity} />
    </div>
  );
}
