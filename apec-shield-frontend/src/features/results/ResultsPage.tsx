import {
  ArrowLeft,
  BarChart3,
  Download,
  Flag,
  MessageSquareWarning,
  NotebookPen,
  Radio,
  ScanSearch,
  Search,
} from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";

import { type AttemptStatus as BadgeStatus, RiskBadge, StatusBadge } from "@/components/ui/Badge";
import { Button, buttonClasses } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { PageHeader } from "@/components/ui/Header";
import { DocumentsButton } from "@/features/records/DocumentsMenu";
import { Input, Select } from "@/components/ui/Input";
import { Pagination } from "@/components/ui/Pagination";
import { ErrorState } from "@/components/ui/States";
import { type Column, type SortState, Table } from "@/components/ui/Table";
import { useToast } from "@/components/ui/Toast";
import type { RiskLevel } from "@/features/ai/api";
import { useTerms } from "@/features/sessions/api";
import { TimeAdjustmentBadge } from "@/features/sessions/TimeAdjustmentBadge";
import { useDebounced, useFormatDateTime } from "@/features/shared/hooks";
import { cn } from "@/lib/cn";
import { saveResponse } from "@/lib/download";
import { describeError } from "@/lib/errors";
import { currentLanguage, LANGUAGES } from "@/lib/i18n";
import { useCountTo } from "@/lib/motion/useCountTo";
import type { Language } from "@/lib/preferences";

import { type ResultRow, resultsApi, TERMINATED_STATUSES, useResults, useTestStatistics } from "./api";
import { formatDuration, formatPercent } from "./format";

export const STATUS_FILTERS = [
  "",
  "NotStarted",
  "InProgress",
  "Submitted",
  "AutoSubmittedTimeout",
  "TerminatedViolation",
  "TerminatedConnectionLost",
  "TerminatedByTeacher",
  "ResumeAllowed",
  "Voided",
] as const;

/** `/teacher/tests/:testId/results` (prompt 07 §1). */
export function ResultsPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["teacher", "common"]);
  const { t: tr } = useTranslation("records");
  const navigate = useNavigate();
  const { dateTime } = useFormatDateTime();

  const [initial] = useSearchParams();
  // The gradebook links here with ?search=<login> (a cell has no attempt id).
  const [search, setSearch] = useState(() => initial.get("search") ?? "");
  const [status, setStatus] = useState("");
  const [risk, setRisk] = useState<RiskLevel | "">("");
  const [flagged, setFlagged] = useState(false);
  const [sort, setSort] = useState<SortState>(null);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const debounced = useDebounced(search, 300);

  const query = {
    search: debounced.trim() || undefined,
    status: status || undefined,
    risk: risk || undefined,
    flagged: flagged || undefined,
    sort: sort?.key,
    descending: sort?.direction === "desc" || undefined,
    page,
    pageSize,
  };
  const results = useResults(testId, query);
  const stats = useTestStatistics(testId);
  const data = results.data;
  const termsQuery = useTerms(testId);
  const terms = useMemo(() => new Map((termsQuery.data ?? []).map((x) => [x.studentId, x])), [termsQuery.data]);

  const columns = useMemo<Column<ResultRow>[]>(
    () => [
      {
        key: "name",
        header: t("results.columns.name"),
        sortable: true,
        cell: (r) => (
          <span className="flex flex-col">
            <span className="flex flex-wrap items-center gap-2 font-medium text-fg">
              {r.fullName}
              {terms.get(r.studentId) ? (
                <TimeAdjustmentBadge
                  multiplier={terms.get(r.studentId)?.timeMultiplier ?? 1}
                  extraMinutes={terms.get(r.studentId)?.accommodationMinutes ?? 0}
                />
              ) : null}
            </span>
            <span className="text-xs text-muted">{r.userName}</span>
          </span>
        ),
      },
      {
        key: "status",
        header: t("results.columns.status"),
        sortable: true,
        cell: (r) => <StatusBadge status={(r.status ?? "NotStarted") as BadgeStatus} />,
      },
      {
        key: "startedAt",
        header: t("results.columns.started"),
        sortable: true,
        hideBelow: "lg",
        cell: (r) => (r.startedAt ? dateTime(r.startedAt) : "—"),
      },
      {
        key: "duration",
        header: t("results.columns.duration"),
        hideBelow: "md",
        align: "right",
        cell: (r) => <span className="tabular-nums">{formatDuration(r.durationSeconds)}</span>,
      },
      {
        key: "score",
        header: t("results.columns.score"),
        sortable: true,
        align: "right",
        cell: (r) =>
          r.gradingStatus === "PendingManual" ? (
            <span className="text-warning">{t("results.pendingManual")}</span>
          ) : r.score !== null ? (
            <span className="tabular-nums">
              {r.score} / {r.maxScore} <span className="text-muted">({formatPercent(r.percent)})</span>
            </span>
          ) : (
            "—"
          ),
      },
      {
        key: "passed",
        header: t("results.columns.passed"),
        hideBelow: "md",
        cell: (r) =>
          r.passed === null ? (
            "—"
          ) : r.passed ? (
            t("results.yes")
          ) : (
            <span className="text-danger">{t("results.no")}</span>
          ),
      },
      {
        key: "violations",
        header: t("results.columns.violations"),
        sortable: true,
        align: "right",
        cell: (r) => (
          <span
            className={cn(
              "inline-flex items-center gap-1 tabular-nums",
              r.violationCount ? "text-danger" : "text-muted",
            )}
          >
            {r.flagged ? <Flag className="size-3.5" aria-label={t("results.flagged")} /> : null}
            {r.violationCount}
          </span>
        ),
      },
      {
        key: "risk",
        header: t("results.columns.risk"),
        sortable: true,
        cell: (r) => (r.attemptId ? <RiskBadge level={r.riskLevel ?? "NotAnalysed"} /> : "—"),
      },
      {
        key: "restores",
        header: t("results.columns.restores"),
        hideBelow: "lg",
        align: "right",
        cell: (r) => <span className="tabular-nums">{r.restoreCount || "—"}</span>,
      },
    ],
    [t, dateTime, terms],
  );

  if (results.isError && !data) {
    return <ErrorState message={describeError(results.error).message} onRetry={() => void results.refetch()} />;
  }

  return (
    <div className="flex flex-col gap-6">
      <Link to={`/teacher/tests/${testId}/edit`} className={cn(buttonClasses("ghost", "sm"), "self-start")}>
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("results.backToTest")}
      </Link>
      <PageHeader
        title={data?.title ?? t("results.title")}
        description={t("results.title")}
        actions={
          <div className="flex flex-wrap gap-2">
            <Link to={`/teacher/tests/${testId}/live`} className={buttonClasses("secondary", "sm")}>
              <Radio className="size-4" aria-hidden="true" />
              {t("live.title")}
            </Link>
            <Link to={`/teacher/tests/${testId}/statistics`} className={buttonClasses("secondary", "sm")}>
              <BarChart3 className="size-4" aria-hidden="true" />
              {t("stats.title")}
            </Link>
            <Link to={`/teacher/tests/${testId}/integrity`} className={buttonClasses("secondary", "sm")}>
              <ScanSearch className="size-4" aria-hidden="true" />
              {t("results.analyseClass")}
            </Link>
            <Link to={`/teacher/tests/${testId}/appeals`} className={buttonClasses("secondary", "sm")}>
              <MessageSquareWarning className="size-4" aria-hidden="true" />
              {tr("links.appeals")}
            </Link>
            <Link to={`/teacher/tests/${testId}/essays`} className={buttonClasses("secondary", "sm")}>
              <NotebookPen className="size-4" aria-hidden="true" />
              {tr("links.essays")}
            </Link>
            <DocumentsButton context={{ kind: "test", testId }} />
          </div>
        }
      />

      <SummaryTiles
        tiles={[
          { label: t("results.kpi.assigned"), value: data?.assigned },
          { label: t("results.kpi.submitted"), value: data?.finished },
          { label: t("results.kpi.inProgress"), value: data ? Math.max(0, data.started - data.finished) : undefined },
          { label: t("results.kpi.terminated"), value: stats.data?.terminated, tone: "danger" },
          { label: t("results.kpi.notStarted"), value: data ? Math.max(0, data.assigned - data.started) : undefined },
          { label: t("results.kpi.average"), value: stats.data?.scores.mean ?? undefined, suffix: "%", decimals: 1 },
          {
            label: t("results.kpi.passRate"),
            value: stats.data?.scores.passRate ?? undefined,
            suffix: "%",
            decimals: 0,
          },
          { label: t("results.kpi.pendingManual"), value: data?.pendingManual, tone: "warning" },
        ]}
      />

      <Table
        caption={t("results.title")}
        columns={columns}
        rows={data?.rows.items ?? []}
        getRowId={(r) => r.attemptId ?? r.studentId}
        loading={results.isPending}
        sort={sort}
        onSortChange={(s) => {
          setSort(s);
          setPage(1);
        }}
        onRowClick={(r) => r.attemptId && navigate(`/teacher/attempts/${r.attemptId}`)}
        empty={t("results.empty")}
        toolbar={
          <>
            <div className="w-full max-w-xs">
              <Input
                label={t("results.search")}
                hideLabel
                placeholder={t("results.search")}
                leftIcon={<Search className="size-4" aria-hidden="true" />}
                value={search}
                onChange={(e) => {
                  setSearch(e.target.value);
                  setPage(1);
                }}
              />
            </div>
            <Select
              label={t("results.columns.status")}
              hideLabel
              value={status}
              onChange={(e) => {
                setStatus(e.target.value);
                setPage(1);
              }}
              options={STATUS_FILTERS.map((s) => ({
                value: s,
                label: s ? t(`results.statusFilter.${s}`) : t("results.allStatuses"),
              }))}
            />
            <Select
              label={t("results.columns.risk")}
              hideLabel
              value={risk}
              onChange={(e) => {
                setRisk(e.target.value as RiskLevel | "");
                setPage(1);
              }}
              options={[
                { value: "", label: t("results.allRisks") },
                { value: "High", label: t("common:risk.high") },
                { value: "Medium", label: t("common:risk.medium") },
                { value: "Low", label: t("common:risk.low") },
              ]}
            />
            <Checkbox
              checked={flagged}
              onChange={(e) => {
                setFlagged(e.target.checked);
                setPage(1);
              }}
              label={t("results.flaggedOnly")}
            />
            <span className="flex-1" />
            <ExportControl testId={testId} />
          </>
        }
        footer={
          data ? (
            <Pagination
              page={page}
              pageSize={pageSize}
              total={data.rows.totalCount}
              onPageChange={setPage}
              onPageSizeChange={(n) => {
                setPageSize(n);
                setPage(1);
              }}
            />
          ) : null
        }
      />
    </div>
  );
}

type Tile = {
  label: string;
  value: number | undefined;
  suffix?: string;
  decimals?: number;
  tone?: "danger" | "warning";
};

export function SummaryTiles({ tiles }: { tiles: Tile[] }) {
  return (
    <dl className="grid grid-cols-2 gap-3 sm:grid-cols-4">
      {tiles.map((tile) => (
        <div key={tile.label} className="rounded-[var(--radius-card)] border border-line bg-surface p-4">
          <dt className="text-sm text-muted">{tile.label}</dt>
          <dd
            className={cn(
              "mt-1 font-mono text-2xl font-semibold tabular-nums",
              tile.tone === "danger" && tile.value
                ? "text-danger"
                : tile.tone === "warning" && tile.value
                  ? "text-warning"
                  : "text-fg",
            )}
          >
            {tile.value === undefined ? (
              "—"
            ) : (
              <CountTo value={tile.value} suffix={tile.suffix ?? ""} decimals={tile.decimals ?? 0} />
            )}
          </dd>
        </div>
      ))}
    </dl>
  );
}

function CountTo({ value, suffix, decimals }: { value: number; suffix: string; decimals: number }) {
  const ref = useCountTo<HTMLSpanElement>(value, { decimals, suffix });
  return <span ref={ref} />;
}

function ExportControl({ testId }: { testId: string }) {
  const { t } = useTranslation("teacher");
  const toast = useToast();
  const [lang, setLang] = useState<Language>(currentLanguage());
  const [busy, setBusy] = useState<"xlsx" | "csv" | null>(null);

  const run = async (format: "xlsx" | "csv") => {
    setBusy(format);
    try {
      const response = await resultsApi.exportFile(testId, format, lang);
      const name = await saveResponse(response, `results.${format}`);
      toast.show({ title: t("results.exported", { name }), tone: "success" });
    } catch (error) {
      toast.show({ title: describeError(error).message, tone: "danger" });
    } finally {
      setBusy(null);
    }
  };

  return (
    <div className="flex items-center gap-2">
      <Select
        label={t("results.exportLanguage")}
        hideLabel
        value={lang}
        onChange={(e) => setLang(e.target.value as Language)}
        options={LANGUAGES.map((l) => ({ value: l, label: t(`results.languages.${l}`) }))}
      />
      <Button size="sm" variant="secondary" loading={busy === "xlsx"} onClick={() => void run("xlsx")}>
        <Download className="size-4" aria-hidden="true" />
        Excel
      </Button>
      <Button size="sm" variant="secondary" loading={busy === "csv"} onClick={() => void run("csv")}>
        <Download className="size-4" aria-hidden="true" />
        CSV
      </Button>
    </div>
  );
}

export function isTerminated(status: string | null | undefined): boolean {
  return !!status && (TERMINATED_STATUSES as readonly string[]).includes(status);
}
