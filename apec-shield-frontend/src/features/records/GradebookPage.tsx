import "./locales";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import {
  AlertTriangle,
  Ban,
  Clock,
  Download,
  Hourglass,
  Lock,
  MessageSquareWarning,
  Pencil,
  Printer,
  Scale,
  Send,
  Undo2,
} from "lucide-react";
import { type ReactNode, useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog, Drawer, Modal } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { Select, Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { Tooltip } from "@/components/ui/Tooltip";
import { useModule } from "@/features/teacher/api";
import { cn } from "@/lib/cn";
import { saveResponse } from "@/lib/download";
import { describeError } from "@/lib/errors";
import { currentLanguage } from "@/lib/i18n";

import {
  ADJUST_COMMENT_MAX,
  AGGREGATIONS,
  type GradeAggregation,
  type GradeBadge,
  type GradebookFull,
  type GradebookItem,
  type GradebookRow,
  recordKeys,
  recordsApi,
  useGradebookFull,
  weightSum,
} from "./api";
import { DocumentsButton } from "./DocumentsMenu";

const BADGE_ICON: Record<Exclude<GradeBadge, "Missing">, typeof Clock> = {
  InProgress: Clock,
  PendingGrading: Hourglass,
  Violation: AlertTriangle,
  Terminated: Ban,
  AppealOpen: MessageSquareWarning,
};
const BADGE_COLOR: Record<Exclude<GradeBadge, "Missing">, string> = {
  InProgress: "text-info",
  PendingGrading: "text-warning",
  Violation: "text-warning",
  Terminated: "text-danger",
  AppealOpen: "text-info",
};

const pct = (value: number) => `${Math.round(value * 10) / 10}%`;

/** `/teacher/modules/:moduleId/gradebook` (ТЗ 11 §1): students × tests, weighted final grade, publish, adjust, export. */
export function GradebookPage() {
  const { moduleId = "" } = useParams();
  const { t } = useTranslation(["records", "common"]);
  const module = useModule(moduleId);
  const gradebook = useGradebookFull(moduleId);
  const [weightsOpen, setWeightsOpen] = useState(false);
  const [adjusting, setAdjusting] = useState<GradebookRow | null>(null);
  const [publishing, setPublishing] = useState<{ item: GradebookItem; publish: boolean } | null>(null);
  const toast = useToast();
  const queryClient = useQueryClient();
  const canGrade = module.data ? module.data.myRole !== "Viewer" : false;

  const exportFile = useMutation({
    mutationFn: async () => {
      const response = await recordsApi.exportGradebook(moduleId, currentLanguage());
      return saveResponse(response, "gradebook.xlsx");
    },
    onSuccess: (name) => toast.show({ title: t("records:gradebook.exported", { name }), tone: "success" }),
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });

  const publish = async (item: GradebookItem, on: boolean) => {
    try {
      const result = await recordsApi.publish(moduleId, item.testId, on);
      await queryClient.invalidateQueries({ queryKey: recordKeys.gradebook(moduleId) });
      toast.show({
        title: on
          ? t("records:gradebook.published", { count: result.notifiedStudents })
          : t("records:gradebook.unpublished"),
        tone: "success",
      });
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setPublishing(null);
    }
  };

  const title = module.data?.subjectName ?? "…";

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        breadcrumbs={[
          { label: t("records:gradebook.crumbModules"), to: "/teacher" },
          { label: title, to: `/teacher/modules/${moduleId}` },
          { label: t("records:gradebook.title") },
        ]}
        title={t("records:gradebook.title")}
        description={t("records:gradebook.description")}
        actions={
          <div className="flex flex-wrap gap-2 print:hidden">
            {canGrade ? (
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<Scale className="size-4" aria-hidden="true" />}
                onClick={() => setWeightsOpen(true)}
                disabled={!gradebook.data}
              >
                {t("records:gradebook.weights")}
              </Button>
            ) : null}
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Download className="size-4" aria-hidden="true" />}
              loading={exportFile.isPending}
              onClick={() => exportFile.mutate()}
            >
              {t("records:gradebook.export")}
            </Button>
            <Button
              variant="ghost"
              size="sm"
              leftIcon={<Printer className="size-4" aria-hidden="true" />}
              onClick={() => window.print()}
            >
              {t("records:gradebook.print")}
            </Button>
          </div>
        }
      />

      {gradebook.isError ? (
        <ErrorState message={describeError(gradebook.error).message} onRetry={() => void gradebook.refetch()} />
      ) : !gradebook.data ? (
        <Skeleton className="h-80 w-full" />
      ) : (
        <>
          <WeightNotice gradebook={gradebook.data} />
          {gradebook.data.items.length === 0 || gradebook.data.students.length === 0 ? (
            <EmptyState
              icon={Scale}
              title={t("records:gradebook.empty")}
              description={t("records:gradebook.emptyText")}
            />
          ) : (
            <GradeGrid
              gradebook={gradebook.data}
              canGrade={canGrade}
              moduleId={moduleId}
              onAdjust={setAdjusting}
              onPublish={(item, on) => setPublishing({ item, publish: on })}
            />
          )}
          <Legend />
          {weightsOpen ? (
            <WeightsDrawer moduleId={moduleId} gradebook={gradebook.data} onClose={() => setWeightsOpen(false)} />
          ) : null}
          {adjusting ? <AdjustDialog moduleId={moduleId} row={adjusting} onClose={() => setAdjusting(null)} /> : null}
        </>
      )}

      <ConfirmDialog
        open={!!publishing}
        onClose={() => setPublishing(null)}
        onConfirm={() => (publishing ? publish(publishing.item, publishing.publish) : undefined)}
        tone="primary"
        title={
          publishing?.publish
            ? t("records:gradebook.publishTitle", { title: publishing.item.title })
            : t("records:gradebook.unpublishTitle", { title: publishing?.item.title ?? "" })
        }
        message={publishing?.publish ? t("records:gradebook.publishText") : t("records:gradebook.unpublishText")}
        confirmLabel={publishing?.publish ? t("records:gradebook.publish") : t("records:gradebook.unpublish")}
      />
    </div>
  );
}

function WeightNotice({ gradebook }: { gradebook: GradebookFull }) {
  const { t } = useTranslation("records");
  const sum = weightSum(gradebook.items);
  if (!gradebook.items.length) return null;
  return (
    <p
      className={cn(
        "flex flex-wrap items-center gap-2 rounded-[var(--radius-control)] px-4 py-2.5 text-sm print:hidden",
        sum === 100 ? "bg-sunken text-muted" : "bg-warning/10 text-fg",
      )}
    >
      <Scale className={cn("size-4", sum === 100 ? "text-primary" : "text-warning")} aria-hidden="true" />
      <span>
        {t("gradebook.weightSum", { sum })} · {t("gradebook.scale", { name: gradebook.scale.name })}
      </span>
      {sum !== 100 ? <span className="font-medium">{t("gradebook.notFinal")}</span> : null}
    </p>
  );
}

function GradeGrid({
  gradebook,
  canGrade,
  moduleId,
  onAdjust,
  onPublish,
}: {
  gradebook: GradebookFull;
  canGrade: boolean;
  moduleId: string;
  onAdjust: (row: GradebookRow) => void;
  onPublish: (item: GradebookItem, publish: boolean) => void;
}) {
  const { t } = useTranslation(["records", "teacher"]);
  const items = useMemo(() => [...gradebook.items].sort((a, b) => a.position - b.position), [gradebook.items]);
  const th = "border-b border-line bg-surface px-3 py-2 text-left align-bottom text-xs font-semibold text-muted";

  return (
    // A scrollable region must be reachable by keyboard (axe: scrollable-region-focusable).
    // eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex
    <div className="card max-h-[70vh] overflow-auto print:max-h-none print:overflow-visible" tabIndex={0}>
      <table className="w-max min-w-full border-separate border-spacing-0 text-sm">
        <caption className="sr-only">{t("records:gradebook.caption")}</caption>
        <thead className="sticky top-0 z-20">
          <tr>
            <th scope="col" className={cn(th, "sticky left-0 z-10 min-w-56 border-r")}>
              {t("records:gradebook.student")}
            </th>
            {items.map((item) => (
              <th key={item.testId} scope="col" className={cn(th, "min-w-32")}>
                <span className="flex flex-col gap-1">
                  <Link
                    to={`/teacher/tests/${item.testId}/results`}
                    className="line-clamp-2 max-w-40 font-semibold text-fg hover:underline"
                  >
                    {item.title}
                  </Link>
                  <span className="flex items-center gap-1.5 font-normal tabular-nums">
                    {t("records:gradebook.weightShort", { weight: item.weight })} ·{" "}
                    {t(`records:aggregation.${item.aggregation}`)}
                  </span>
                  <span className="flex items-center gap-1 font-normal">
                    {item.gradesPublishedAt ? (
                      <Badge tone="success" dot>
                        {t("records:gradebook.publishedBadge")}
                      </Badge>
                    ) : (
                      <Badge icon={Lock}>{t("records:gradebook.hiddenBadge")}</Badge>
                    )}
                    {canGrade ? (
                      <Tooltip
                        content={
                          item.gradesPublishedAt ? t("records:gradebook.unpublish") : t("records:gradebook.publish")
                        }
                      >
                        <button
                          type="button"
                          className="rounded p-1 text-muted hover:bg-sunken hover:text-fg print:hidden"
                          aria-label={`${item.gradesPublishedAt ? t("records:gradebook.unpublish") : t("records:gradebook.publish")}: ${item.title}`}
                          onClick={() => onPublish(item, !item.gradesPublishedAt)}
                        >
                          {item.gradesPublishedAt ? (
                            <Undo2 className="size-3.5" aria-hidden="true" />
                          ) : (
                            <Send className="size-3.5" aria-hidden="true" />
                          )}
                        </button>
                      </Tooltip>
                    ) : null}
                  </span>
                </span>
              </th>
            ))}
            <th scope="col" className={cn(th, "border-l text-right")}>
              {t("records:gradebook.weighted")}
            </th>
            <th scope="col" className={cn(th, "text-center")}>
              {t("records:gradebook.letter")}
            </th>
            <th scope="col" className={cn(th, "text-right")}>
              {t("records:gradebook.gpa")}
            </th>
            <th scope="col" className={cn(th, "text-center")}>
              {t("records:gradebook.traditional")}
            </th>
            <th scope="col" className={cn(th, "print:hidden")}>
              <span className="sr-only">{t("records:gradebook.actions")}</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {gradebook.students.map((row) => (
            <tr key={row.studentId} className="group [content-visibility:auto] [contain-intrinsic-size:auto_52px]">
              <th
                scope="row"
                className="sticky left-0 z-10 border-r border-b border-line bg-surface px-3 py-2 text-left font-normal group-hover:bg-sunken"
              >
                <span className="flex flex-col">
                  <span className="font-medium text-fg">{row.fullName}</span>
                  <span className="text-xs text-muted">
                    {row.userName}
                    {row.groupName ? ` · ${row.groupName}` : ""}
                  </span>
                </span>
              </th>
              {items.map((item) => (
                <GradeCell
                  key={item.testId}
                  cell={row.cells.find((c) => c.testId === item.testId)}
                  testId={item.testId}
                  userName={row.userName}
                />
              ))}
              <td className="border-b border-l border-line px-3 py-2 text-right tabular-nums group-hover:bg-sunken">
                <span className="inline-flex items-center gap-1">
                  {row.isAdjusted ? (
                    <Tooltip content={t("records:gradebook.adjustedTip", { comment: row.adjustmentComment ?? "" })}>
                      <Pencil className="size-3.5 text-info" aria-label={t("records:gradebook.adjusted")} role="img" />
                    </Tooltip>
                  ) : null}
                  <span className="font-semibold text-fg">{pct(row.final.percent)}</span>
                </span>
              </td>
              <td className="border-b border-line px-3 py-2 text-center font-mono font-semibold group-hover:bg-sunken">
                {row.final.letter}
              </td>
              <td className="border-b border-line px-3 py-2 text-right tabular-nums group-hover:bg-sunken">
                {row.final.gpa.toFixed(2)}
              </td>
              <td className="border-b border-line px-3 py-2 text-center tabular-nums group-hover:bg-sunken">
                {row.final.traditional}
              </td>
              <td className="border-b border-line px-2 py-1 group-hover:bg-sunken print:hidden">
                <span className="flex items-center justify-end gap-1">
                  {canGrade ? (
                    <Button variant="ghost" size="sm" onClick={() => onAdjust(row)}>
                      {t("records:gradebook.adjust")}
                    </Button>
                  ) : null}
                  <DocumentsButton
                    compact
                    context={{ kind: "student", moduleId, studentId: row.studentId, name: row.fullName }}
                  />
                </span>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function GradeCell({
  cell,
  testId,
  userName,
}: {
  cell: GradebookRow["cells"][number] | undefined;
  testId: string;
  userName: string;
}) {
  const { t } = useTranslation("records");
  const badges = (cell?.badges ?? []).filter((b): b is Exclude<GradeBadge, "Missing"> => b !== "Missing");
  const label =
    cell?.percent === null || cell?.percent === undefined
      ? t("gradebook.noGrade")
      : `${pct(cell.percent)} ${cell.letter ?? ""}`;
  const content: ReactNode =
    cell?.percent === null || cell?.percent === undefined ? (
      <span className="text-muted">—</span>
    ) : (
      <>
        <span className="tabular-nums text-fg">{pct(cell.percent)}</span>
        <span className="font-mono text-xs font-semibold text-muted">{cell.letter}</span>
      </>
    );
  return (
    <td className="border-b border-line px-3 py-2 group-hover:bg-sunken">
      <Link
        to={`/teacher/tests/${testId}/results?search=${encodeURIComponent(userName)}`}
        className="flex items-center gap-1.5 rounded px-1 py-0.5 hover:bg-primary/5 focus-visible:outline-2"
        aria-label={`${label}${badges.length ? ` — ${badges.map((b) => t(`badges.${b}`)).join(", ")}` : ""}`}
      >
        {content}
        {badges.map((b) => {
          const Icon = BADGE_ICON[b];
          return <Icon key={b} className={cn("size-3.5", BADGE_COLOR[b])} aria-hidden="true" />;
        })}
      </Link>
    </td>
  );
}

function Legend() {
  const { t } = useTranslation("records");
  return (
    <ul className="flex flex-wrap gap-x-5 gap-y-2 text-xs text-muted" aria-label={t("gradebook.legend")}>
      {(Object.keys(BADGE_ICON) as (keyof typeof BADGE_ICON)[]).map((b) => {
        const Icon = BADGE_ICON[b];
        return (
          <li key={b} className="flex items-center gap-1.5">
            <Icon className={cn("size-3.5", BADGE_COLOR[b])} aria-hidden="true" />
            {t(`badges.${b}`)}
          </li>
        );
      })}
      <li className="flex items-center gap-1.5">
        <Pencil className="size-3.5 text-info" aria-hidden="true" />
        {t("gradebook.adjusted")}
      </li>
      <li className="flex items-center gap-1.5">
        <Lock className="size-3.5" aria-hidden="true" />
        {t("gradebook.hiddenBadge")}
      </li>
    </ul>
  );
}

function WeightsDrawer({
  moduleId,
  gradebook,
  onClose,
}: {
  moduleId: string;
  gradebook: GradebookFull;
  onClose: () => void;
}) {
  const { t } = useTranslation(["records", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [rows, setRows] = useState(() =>
    [...gradebook.items]
      .sort((a, b) => a.position - b.position)
      .map((i) => ({ testId: i.testId, title: i.title, weight: i.weight, aggregation: i.aggregation })),
  );
  const sum = weightSum(rows);
  const save = useMutation({
    mutationFn: () =>
      recordsApi.saveItems(moduleId, {
        items: rows.map(({ testId, weight, aggregation }) => ({ testId, weight, aggregation })),
      }),
    onSuccess: (saved) => {
      queryClient.setQueryData(recordKeys.gradebook(moduleId), saved);
      toast.show({ title: t("records:weights.saved"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  const set = (index: number, patch: Partial<(typeof rows)[number]>) =>
    setRows((r) => r.map((row, i) => (i === index ? { ...row, ...patch } : row)));

  return (
    <Drawer
      open
      onClose={onClose}
      size="lg"
      title={t("records:weights.title")}
      description={t("records:weights.description")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button loading={save.isPending} onClick={() => save.mutate()}>
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <ul className="flex flex-col divide-y divide-line">
          {rows.map((row, index) => (
            <li key={row.testId} className="grid grid-cols-[1fr_8rem_9rem] items-end gap-3 py-3">
              <span className="pb-2 text-sm font-medium text-fg">{row.title}</span>
              <NumberInput
                label={t("records:weights.weight")}
                value={row.weight}
                onChange={(v) => set(index, { weight: v ?? 0 })}
                min={0}
                max={100}
                step={5}
                decimals={2}
                unit="%"
              />
              <Select
                label={t("records:weights.aggregation")}
                value={row.aggregation}
                onChange={(e) => set(index, { aggregation: e.target.value as GradeAggregation })}
                options={AGGREGATIONS.map((a) => ({ value: a, label: t(`records:aggregation.${a}`) }))}
              />
            </li>
          ))}
        </ul>
        <div
          role="status"
          className={cn(
            "flex items-center justify-between rounded-[var(--radius-control)] px-4 py-3 text-sm",
            sum === 100 ? "bg-primary/10 text-fg" : "bg-warning/10 text-fg",
          )}
        >
          <span>{t("records:weights.sum")}</span>
          <span className={cn("font-semibold tabular-nums", sum === 100 ? "text-primary" : "text-warning")}>
            {sum}% / 100%
          </span>
        </div>
        {sum !== 100 ? <p className="text-sm text-muted">{t("records:weights.sumHint")}</p> : null}
      </div>
    </Drawer>
  );
}

function AdjustDialog({ moduleId, row, onClose }: { moduleId: string; row: GradebookRow; onClose: () => void }) {
  const { t } = useTranslation(["records", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [value, setValue] = useState<number | null>(row.adjustedPercent ?? Math.round(row.weightedPercent * 10) / 10);
  const [comment, setComment] = useState("");
  const valid = value !== null && value >= 0 && value <= 100 && comment.trim().length > 0;

  const mutate = useMutation({
    mutationFn: (remove: boolean) =>
      recordsApi.adjust(moduleId, row.studentId, {
        adjustedPercent: remove ? null : value,
        comment: comment.trim() || null,
        remove,
      }),
    onSuccess: (_, remove) => {
      void queryClient.invalidateQueries({ queryKey: recordKeys.gradebook(moduleId) });
      toast.show({ title: remove ? t("records:adjust.removed") : t("records:adjust.saved"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });

  return (
    <Modal
      open
      onClose={onClose}
      title={t("records:adjust.title", { name: row.fullName })}
      description={t("records:adjust.description")}
      footer={
        <>
          {row.isAdjusted ? (
            <Button variant="ghost" className="mr-auto" loading={mutate.isPending} onClick={() => mutate.mutate(true)}>
              {t("records:adjust.remove")}
            </Button>
          ) : null}
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button loading={mutate.isPending} disabled={!valid} onClick={() => mutate.mutate(false)}>
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <dl className="grid grid-cols-2 gap-3 rounded-[var(--radius-control)] bg-sunken p-3 text-sm">
          <div>
            <dt className="text-xs text-muted">{t("records:adjust.calculated")}</dt>
            <dd className="font-semibold tabular-nums">{pct(row.weightedPercent)}</dd>
          </div>
          <div>
            <dt className="text-xs text-muted">{t("records:adjust.current")}</dt>
            <dd className="font-semibold tabular-nums">
              {pct(row.final.percent)} · {row.final.letter}
            </dd>
          </div>
        </dl>
        {row.isAdjusted ? (
          <section
            className="rounded-[var(--radius-control)] border border-line p-3 text-sm"
            aria-label={t("records:adjust.trail")}
          >
            <p className="text-xs font-medium text-muted">{t("records:adjust.trail")}</p>
            <p className="mt-1 text-fg">
              {t("records:adjust.trailLine", {
                percent: row.adjustedPercent ?? 0,
                comment: row.adjustmentComment ?? "—",
              })}
            </p>
            <p className="mt-1 text-xs text-muted">{t("records:adjust.trailAudit")}</p>
          </section>
        ) : null}
        <div className="max-w-[12rem]">
          <NumberInput
            label={t("records:adjust.value")}
            value={value}
            onChange={setValue}
            min={0}
            max={100}
            step={1}
            decimals={2}
            unit="%"
          />
        </div>
        <Textarea
          label={t("records:adjust.comment")}
          hint={t("records:adjust.commentHint")}
          required
          rows={3}
          maxLength={ADJUST_COMMENT_MAX}
          value={comment}
          onChange={(e) => setComment(e.target.value)}
        />
      </div>
    </Modal>
  );
}
