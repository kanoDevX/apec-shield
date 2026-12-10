import "./locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { CheckCheck, CheckCircle2, ChevronDown, MessageSquareWarning, XCircle } from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { useParams } from "react-router";

import { RichText } from "@/components/editor/RichTextEditor";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { Tabs } from "@/components/ui/Tabs";
import { useToast } from "@/components/ui/Toast";
import { answerText } from "@/features/ai/integrity/signals";
import { resultKeys, useAttempt } from "@/features/results/api";
import { answerKeyText } from "@/features/results/format";
import { useFormatDateTime } from "@/features/shared/hooks";
import { useTest } from "@/features/teacher/api";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";

import { type Appeal, APPEAL_TEXT_MAX, recordKeys, recordsApi } from "./api";
import { APPEAL_TONE } from "./appealTone";

type Filter = "open" | "resolved";

/** `/teacher/tests/:testId/appeals` (ТЗ 11 §3): inbox of student appeals; accept (with regrade) or reject. */
export function AppealsPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["records", "common"]);
  const test = useTest(testId);
  const [filter, setFilter] = useState<Filter>("open");
  const appeals = useQuery({
    queryKey: recordKeys.appeals(testId, ""),
    queryFn: () => recordsApi.appeals(testId, ""),
  });
  const open = (appeals.data ?? []).filter((a) => a.status === "Open");
  const resolved = (appeals.data ?? []).filter((a) => a.status !== "Open");

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        breadcrumbs={[
          { label: test.data?.title ?? "…", to: `/teacher/tests/${testId}/results` },
          { label: t("records:appeals.title") },
        ]}
        title={t("records:appeals.title")}
        description={t("records:appeals.description")}
      />
      {appeals.isError ? (
        <ErrorState message={describeError(appeals.error).message} onRetry={() => void appeals.refetch()} />
      ) : (
        <Tabs<Filter>
          label={t("records:appeals.filter")}
          value={filter}
          onChange={setFilter}
          items={[
            { value: "open", label: t("records:appeals.open"), count: open.length },
            { value: "resolved", label: t("records:appeals.resolved"), count: resolved.length },
          ]}
        >
          {(value) =>
            appeals.isPending ? (
              <Skeleton className="h-40 w-full" />
            ) : (value === "open" ? open : resolved).length === 0 ? (
              <EmptyState
                icon={MessageSquareWarning}
                title={value === "open" ? t("records:appeals.emptyOpen") : t("records:appeals.emptyResolved")}
                description={t("records:appeals.emptyText")}
              />
            ) : (
              <ul className="flex flex-col gap-3">
                {(value === "open" ? open : resolved).map((a) => (
                  <AppealCard
                    key={a.id}
                    appeal={a}
                    openOnQuestion={open.filter((o) => o.questionId === a.questionId).length}
                  />
                ))}
              </ul>
            )
          }
        </Tabs>
      )}
    </div>
  );
}

function AppealCard({ appeal, openOnQuestion }: { appeal: Appeal; openOnQuestion: number }) {
  const { t } = useTranslation(["records", "teacher"]);
  const { dateTime } = useFormatDateTime();
  const [expanded, setExpanded] = useState(appeal.status === "Open");
  const [resolving, setResolving] = useState<"Accept" | "Reject" | null>(null);
  const [acceptAll, setAcceptAll] = useState(false);

  return (
    <li className="rounded-[var(--radius-card)] border border-line bg-surface">
      <div className="flex flex-wrap items-center gap-3 px-5 py-4">
        <div className="mr-auto min-w-0">
          <p className="font-medium text-fg">
            {appeal.studentName}
            <span className="font-normal text-muted">
              {" "}
              · {t("records:appeals.question", { number: appeal.questionPosition ?? "?" })}
            </span>
          </p>
          <p className="text-xs text-muted">{dateTime(appeal.createdAt)}</p>
        </div>
        <Badge tone={APPEAL_TONE[appeal.status]} dot>
          {t(`records:appeals.status.${appeal.status}`)}
        </Badge>
        <Button
          variant="ghost"
          size="sm"
          aria-expanded={expanded}
          onClick={() => setExpanded((e) => !e)}
          rightIcon={
            <ChevronDown className={cn("size-4 transition-transform", expanded && "rotate-180")} aria-hidden="true" />
          }
        >
          {expanded ? t("records:appeals.hide") : t("records:appeals.show")}
        </Button>
      </div>
      <blockquote className="mx-5 mb-4 border-l-2 border-primary/40 pl-3 text-sm whitespace-pre-wrap text-fg">
        {appeal.text}
      </blockquote>
      {expanded ? <AppealContext appeal={appeal} /> : null}
      {appeal.status !== "Open" ? (
        <p className="border-t border-line px-5 py-3 text-sm text-muted">
          {t("records:appeals.resolvedBy", {
            name: appeal.resolvedByName ?? "—",
            time: appeal.resolvedAt ? dateTime(appeal.resolvedAt) : "—",
          })}
          {appeal.pointsBefore !== null && appeal.pointsAfter !== null && appeal.pointsBefore !== appeal.pointsAfter
            ? ` · ${t("records:appeals.points", { before: appeal.pointsBefore, after: appeal.pointsAfter })}`
            : ""}
          {appeal.reply ? <span className="mt-1 block text-fg">{appeal.reply}</span> : null}
        </p>
      ) : (
        <div className="flex flex-wrap gap-2 border-t border-line px-5 py-3">
          <Button
            size="sm"
            leftIcon={<CheckCircle2 className="size-4" aria-hidden="true" />}
            onClick={() => setResolving("Accept")}
          >
            {t("records:appeals.accept")}
          </Button>
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<XCircle className="size-4" aria-hidden="true" />}
            onClick={() => setResolving("Reject")}
          >
            {t("records:appeals.reject")}
          </Button>
          <Button
            size="sm"
            variant="ghost"
            className="ml-auto"
            leftIcon={<CheckCheck className="size-4" aria-hidden="true" />}
            onClick={() => setAcceptAll(true)}
          >
            {t("records:appeals.acceptAll")}
          </Button>
        </div>
      )}
      {resolving ? <ResolveDialog appeal={appeal} decision={resolving} onClose={() => setResolving(null)} /> : null}
      <AcceptAllDialog
        appeal={appeal}
        open={acceptAll}
        openOnQuestion={openOnQuestion}
        onClose={() => setAcceptAll(false)}
      />
    </li>
  );
}

/** The question, the student's answer and the correct answer, from the attempt (loaded when expanded). */
function AppealContext({ appeal }: { appeal: Appeal }) {
  const { t } = useTranslation(["records", "teacher"]);
  const attempt = useAttempt(appeal.attemptId);
  const q = attempt.data?.questions.find((x) => x.questionId === appeal.questionId);
  if (attempt.isPending) return <Skeleton className="mx-5 mb-4 h-24" />;
  if (!q) return null;
  return (
    <div className="mx-5 mb-4 flex flex-col gap-3 rounded-[var(--radius-control)] bg-sunken p-4 text-sm">
      <RichText html={q.text} className="text-fg" />
      <dl className="grid gap-3 sm:grid-cols-3">
        <div>
          <dt className="text-xs font-medium text-muted">{t("teacher:attempt.studentAnswer")}</dt>
          <dd className="whitespace-pre-wrap text-fg">{answerText(q, q.answer)}</dd>
        </div>
        <div>
          <dt className="text-xs font-medium text-muted">{t("teacher:attempt.correctAnswer")}</dt>
          <dd className="text-fg">{answerKeyText(q)}</dd>
        </div>
        <div>
          <dt className="text-xs font-medium text-muted">{t("records:appeals.pointsNow")}</dt>
          <dd className="tabular-nums text-fg">
            {q.pointsAwarded ?? "—"} / {q.maxPoints}
          </dd>
        </div>
      </dl>
    </div>
  );
}

function ResolveDialog({
  appeal,
  decision,
  onClose,
}: {
  appeal: Appeal;
  decision: "Accept" | "Reject";
  onClose: () => void;
}) {
  const { t } = useTranslation(["records", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const attempt = useAttempt(appeal.attemptId);
  const maxPoints = useMemo(
    () => attempt.data?.questions.find((q) => q.questionId === appeal.questionId)?.maxPoints ?? null,
    [attempt.data, appeal.questionId],
  );
  const [regrade, setRegrade] = useState(true);
  const [points, setPoints] = useState<number | null>(null);
  const [reply, setReply] = useState("");
  const accept = decision === "Accept";
  const pointsOk =
    !accept || !regrade || (points !== null && points >= 0 && (maxPoints === null || points <= maxPoints));
  const replyOk = accept || reply.trim().length > 0;

  const resolve = useMutation({
    mutationFn: () =>
      recordsApi.resolve(appeal.id, {
        decision,
        reply: reply.trim() || null,
        regrade: accept && regrade && points !== null ? { points } : null,
      }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: recordKeys.appealsAll(appeal.testId) });
      void queryClient.invalidateQueries({ queryKey: resultKeys.attempt(appeal.attemptId) });
      void queryClient.invalidateQueries({ queryKey: resultKeys.listAll(appeal.testId) });
      toast.show({ title: accept ? t("records:appeals.accepted") : t("records:appeals.rejected"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });

  return (
    <Modal
      open
      onClose={onClose}
      title={accept ? t("records:appeals.acceptTitle") : t("records:appeals.rejectTitle")}
      description={t("records:appeals.resolveFor", { name: appeal.studentName })}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            variant={accept ? "primary" : "danger"}
            loading={resolve.isPending}
            disabled={!pointsOk || !replyOk}
            onClick={() => resolve.mutate()}
          >
            {accept ? t("records:appeals.accept") : t("records:appeals.reject")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {accept ? (
          <>
            <Checkbox
              checked={regrade}
              onChange={(e) => setRegrade(e.target.checked)}
              label={t("records:appeals.regrade")}
              description={t("records:appeals.regradeHint")}
            />
            {regrade ? (
              <div className="max-w-[12rem]">
                <NumberInput
                  label={
                    maxPoints === null
                      ? t("records:appeals.newPoints")
                      : t("records:appeals.newPointsMax", { max: maxPoints })
                  }
                  value={points}
                  onChange={setPoints}
                  min={0}
                  {...(maxPoints === null ? {} : { max: maxPoints })}
                  step={0.5}
                  decimals={2}
                />
              </div>
            ) : null}
          </>
        ) : null}
        <Textarea
          label={accept ? t("records:appeals.replyOptional") : t("records:appeals.reply")}
          hint={accept ? undefined : t("records:appeals.replyHint")}
          required={!accept}
          rows={4}
          maxLength={APPEAL_TEXT_MAX}
          value={reply}
          onChange={(e) => setReply(e.target.value)}
        />
      </div>
    </Modal>
  );
}

function AcceptAllDialog({
  appeal,
  open,
  openOnQuestion,
  onClose,
}: {
  appeal: Appeal;
  open: boolean;
  openOnQuestion: number;
  onClose: () => void;
}) {
  const { t } = useTranslation("records");
  const toast = useToast();
  const queryClient = useQueryClient();
  const [reply, setReply] = useState("");
  return (
    <ConfirmDialog
      open={open}
      onClose={onClose}
      tone="primary"
      title={t("appeals.acceptAllTitle", { number: appeal.questionPosition ?? "?" })}
      message={
        <span className="flex flex-col gap-2">
          <span>{t("appeals.acceptAllText")}</span>
          <span className="rounded-[var(--radius-control)] bg-sunken px-3 py-2 text-fg">
            {t("appeals.acceptAllImpact", { count: openOnQuestion })}
          </span>
        </span>
      }
      confirmLabel={t("appeals.acceptAllConfirm")}
      onConfirm={async () => {
        try {
          const result = await recordsApi.acceptForAll(appeal.testId, appeal.questionId, reply.trim() || null);
          void queryClient.invalidateQueries({ queryKey: recordKeys.appealsAll(appeal.testId) });
          void queryClient.invalidateQueries({ queryKey: resultKeys.listAll(appeal.testId) });
          toast.show({
            title: t("appeals.acceptAllDone", {
              changed: result.changed,
              attempts: result.attempts,
              resolved: result.appealsResolved,
            }),
            tone: "success",
          });
        } catch (e) {
          toast.show({ title: describeError(e).message, tone: "danger" });
        }
        onClose();
      }}
    >
      <Textarea
        label={t("appeals.replyOptional")}
        rows={3}
        maxLength={APPEAL_TEXT_MAX}
        value={reply}
        onChange={(e) => setReply(e.target.value)}
      />
    </ConfirmDialog>
  );
}
