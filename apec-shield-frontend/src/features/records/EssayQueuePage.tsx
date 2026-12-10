import "./locales";
import "@/features/bank/locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ChevronLeft, ChevronRight, Info, NotebookPen, Sparkles } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { useParams, useSearchParams } from "react-router";

import { Button } from "@/components/ui/Button";
import { PageHeader } from "@/components/ui/Header";
import { Select } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { AiPill } from "@/features/bank/parts";
import { AnswerCard } from "@/features/results/AttemptDetailPage";
import { resultKeys, resultsApi, useAttempt } from "@/features/results/api";
import { useFeature } from "@/features/shared/features";
import { teacherApi, teacherKeys, useTest } from "@/features/teacher/api";
import { describeError } from "@/lib/errors";
import { richTextToPlain } from "@/lib/sanitize";

import { type EssaySuggestion, recordKeys, recordsApi } from "./api";

/** Next/previous index for J/K, clamped to the queue. */
export function stepQueue(index: number, length: number, key: string): number {
  if (length === 0) return 0;
  if (key === "j" || key === "J") return Math.min(index + 1, length - 1);
  if (key === "k" || key === "K") return Math.max(index - 1, 0);
  return index;
}

/**
 * `/teacher/tests/:testId/essays` (ТЗ 11 §4): one essay question across all students. J / K move instantly
 * (no slide); the AI panel is a hint, the teacher's points are the grade.
 */
export function EssayQueuePage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["records", "common"]);
  const [params, setParams] = useSearchParams();
  const assistOn = useFeature("AiEssayAssist");
  const test = useTest(testId);
  const questions = useQuery({
    queryKey: teacherKeys.questions(testId),
    queryFn: ({ signal }) => teacherApi.questions(testId, signal),
  });
  const essays = useMemo(() => (questions.data ?? []).filter((q) => q.type === "Essay"), [questions.data]);
  const questionId = params.get("question") ?? essays[0]?.id ?? "";

  const attempts = useQuery({
    queryKey: [...resultKeys.listAll(testId), "essay-queue"],
    queryFn: () => resultsApi.list(testId, { page: 1, pageSize: 100, sort: "name" }),
  });
  const queue = useMemo(
    () => (attempts.data?.rows.items ?? []).filter((r) => r.attemptId && r.status && r.status !== "InProgress"),
    [attempts.data],
  );
  const [index, setIndex] = useState(0);
  const current = queue[Math.min(index, Math.max(queue.length - 1, 0))];

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const target = e.target as HTMLElement | null;
      if (
        target &&
        (target.closest("input, textarea, select, [contenteditable=true]") || e.ctrlKey || e.metaKey || e.altKey)
      )
        return;
      if (e.key !== "j" && e.key !== "J" && e.key !== "k" && e.key !== "K") return;
      e.preventDefault();
      setIndex((i) => stepQueue(i, queue.length, e.key));
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [queue.length]);

  if (questions.isError)
    return <ErrorState message={describeError(questions.error).message} onRetry={() => void questions.refetch()} />;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        breadcrumbs={[
          { label: test.data?.title ?? "…", to: `/teacher/tests/${testId}/results` },
          { label: t("records:essays.title") },
        ]}
        title={t("records:essays.title")}
        description={t("records:essays.description")}
      />
      {questions.isPending || attempts.isPending ? (
        <Skeleton className="h-64 w-full" />
      ) : essays.length === 0 ? (
        <EmptyState
          icon={NotebookPen}
          title={t("records:essays.noEssays")}
          description={t("records:essays.noEssaysText")}
        />
      ) : (
        <>
          <div className="flex flex-wrap items-end gap-3">
            <div className="w-full max-w-md">
              <Select
                label={t("records:essays.question")}
                value={questionId}
                onChange={(e) => {
                  setIndex(0);
                  setParams({ question: e.target.value }, { replace: true });
                }}
                options={essays.map((q, i) => ({
                  value: q.id,
                  label: `${i + 1}. ${richTextToPlain(q.text).slice(0, 80)}`,
                }))}
              />
            </div>
            <div className="ml-auto flex items-center gap-2" aria-live="polite">
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<ChevronLeft className="size-4" aria-hidden="true" />}
                disabled={index <= 0}
                onClick={() => setIndex((i) => stepQueue(i, queue.length, "k"))}
              >
                {t("records:essays.prev")}
              </Button>
              <span className="text-sm tabular-nums text-muted">
                {t("records:essays.position", { n: queue.length ? index + 1 : 0, total: queue.length })}
              </span>
              <Button
                variant="secondary"
                size="sm"
                rightIcon={<ChevronRight className="size-4" aria-hidden="true" />}
                disabled={index >= queue.length - 1}
                onClick={() => setIndex((i) => stepQueue(i, queue.length, "j"))}
              >
                {t("records:essays.next")}
              </Button>
            </div>
          </div>
          <p className="text-xs text-muted">{t("records:essays.keys")}</p>
          {assistOn ? (
            <p className="flex items-start gap-2 rounded-[var(--radius-control)] border border-info/30 bg-info/5 px-4 py-3 text-sm text-fg">
              <Info className="mt-0.5 size-4 shrink-0 text-info" aria-hidden="true" />
              {t("records:essays.banner")}
            </p>
          ) : null}
          {current?.attemptId ? (
            <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_22rem]">
              <EssayAnswer
                attemptId={current.attemptId}
                testId={testId}
                questionId={questionId}
                name={current.fullName}
              />
              {assistOn ? (
                <SuggestionPanel testId={testId} questionId={questionId} attemptId={current.attemptId} />
              ) : null}
            </div>
          ) : (
            <EmptyState icon={NotebookPen} title={t("records:essays.noAttempts")} />
          )}
        </>
      )}
    </div>
  );
}

function EssayAnswer({
  attemptId,
  testId,
  questionId,
  name,
}: {
  attemptId: string;
  testId: string;
  questionId: string;
  name: string;
}) {
  const { t } = useTranslation("records");
  const attempt = useAttempt(attemptId);
  const q = attempt.data?.questions.find((x) => x.questionId === questionId);
  return (
    <section aria-label={t("essays.answerOf", { name })} className="flex flex-col gap-2">
      <h2 className="text-base font-semibold text-fg">{name}</h2>
      {attempt.isPending ? (
        <Skeleton className="h-48" />
      ) : q ? (
        // Keyed by attempt so the points field never carries over between students.
        <AnswerCard key={attemptId} attemptId={attemptId} testId={testId} q={q} />
      ) : (
        <p className="text-sm text-muted">{t("essays.notInAttempt")}</p>
      )}
    </section>
  );
}

function SuggestionPanel({ testId, questionId, attemptId }: { testId: string; questionId: string; attemptId: string }) {
  const { t } = useTranslation("records");
  const toast = useToast();
  const queryClient = useQueryClient();
  const suggestions = useQuery({
    queryKey: recordKeys.essays(testId, questionId),
    queryFn: () => recordsApi.essaySuggestions(testId, questionId),
    enabled: !!questionId,
  });
  const suggestion = (suggestions.data ?? []).find((s) => s.attemptId === attemptId);
  const request = useMutation({
    mutationFn: () => recordsApi.requestEssayAssist(testId, questionId),
    onSuccess: () => toast.show({ title: t("essays.requested"), tone: "info" }),
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });

  return (
    <aside
      aria-label={t("essays.aiPanel")}
      className="flex h-fit flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-4"
    >
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-sm font-semibold text-fg">{t("essays.aiPanel")}</h2>
        <AiPill />
      </div>
      {suggestions.isPending ? (
        <Skeleton className="h-24" />
      ) : suggestion ? (
        <SuggestionBody
          key={suggestion.id}
          suggestion={suggestion}
          onDone={() => {
            void queryClient.invalidateQueries({ queryKey: recordKeys.essays(testId, questionId) });
            void queryClient.invalidateQueries({ queryKey: resultKeys.attempt(attemptId) });
          }}
        />
      ) : (
        <>
          <p className="text-sm text-muted">{t("essays.noSuggestion")}</p>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Sparkles className="size-4" aria-hidden="true" />}
            loading={request.isPending}
            onClick={() => request.mutate()}
          >
            {t("essays.request")}
          </Button>
        </>
      )}
    </aside>
  );
}

function SuggestionBody({ suggestion: s, onDone }: { suggestion: EssaySuggestion; onDone: () => void }) {
  const { t } = useTranslation("records");
  const toast = useToast();
  const [editing, setEditing] = useState(false);
  const [ignored, setIgnored] = useState(false);
  const [points, setPoints] = useState<number | null>(s.suggestedPoints);
  const accept = useMutation({
    mutationFn: (value: number | null) => recordsApi.acceptSuggestion(s.id, value, null),
    onSuccess: () => {
      toast.show({ title: t("essays.accepted"), tone: "success" });
      onDone();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });

  if (ignored) return <p className="text-sm text-muted">{t("essays.ignored")}</p>;
  return (
    <div className="flex flex-col gap-3 text-sm">
      <p className="text-2xl font-semibold tabular-nums text-fg">
        {s.suggestedPoints} <span className="text-base font-normal text-muted">/ {s.maxPoints}</span>
      </p>
      <p className="text-fg">{s.justification}</p>
      {s.rubricMatches.length ? (
        <ul className="flex flex-col gap-2" aria-label={t("essays.rubric")}>
          {s.rubricMatches.map((m) => (
            <li key={m.criterion} className="rounded-[var(--radius-control)] bg-sunken px-3 py-2">
              <span className="flex justify-between gap-2 font-medium">
                {m.criterion}
                <span className="tabular-nums">{m.points}</span>
              </span>
              {m.evidenceQuote ? <q className="text-xs text-muted">{m.evidenceQuote}</q> : null}
            </li>
          ))}
        </ul>
      ) : null}
      {s.acceptedAt ? (
        <p className="font-medium text-success">
          {t("essays.alreadyAccepted", { points: s.acceptedPoints ?? s.suggestedPoints })}
        </p>
      ) : editing ? (
        <div className="flex items-end gap-2">
          <div className="w-32">
            <NumberInput
              label={t("essays.points", { max: s.maxPoints })}
              value={points}
              onChange={setPoints}
              min={0}
              max={s.maxPoints}
              step={0.5}
              decimals={2}
            />
          </div>
          <Button
            size="sm"
            loading={accept.isPending}
            disabled={points === null || points < 0 || points > s.maxPoints}
            onClick={() => accept.mutate(points)}
          >
            {t("essays.save")}
          </Button>
        </div>
      ) : (
        <div className="flex flex-wrap gap-2">
          <Button size="sm" loading={accept.isPending} onClick={() => accept.mutate(null)}>
            {t("essays.accept")}
          </Button>
          <Button size="sm" variant="secondary" onClick={() => setEditing(true)}>
            {t("essays.editAccept")}
          </Button>
          <Button size="sm" variant="ghost" onClick={() => setIgnored(true)}>
            {t("essays.ignore")}
          </Button>
        </div>
      )}
    </div>
  );
}
