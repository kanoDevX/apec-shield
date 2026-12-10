import { useQueryClient } from "@tanstack/react-query";
import {
  AlertTriangle,
  ArrowLeft,
  Check,
  CircleAlert,
  Copy,
  Eye,
  Loader2,
  Lock,
  Settings2,
  ScanSearch,
  Sparkles,
  BarChart3,
  ClipboardList,
  Radio,
  Languages,
  Library,
  DoorOpen,
  UserCog,
  ShieldCheck,
  Timer,
} from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";

import { Button, buttonClasses } from "@/components/ui/Button";
import { Modal } from "@/components/ui/Dialog";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { AddFromBankModal } from "@/features/bank/AddFromBankModal";
import { DrawRules } from "@/features/bank/DrawRules";
import "@/features/bank/locales";
import { StartSessionDialog } from "@/features/sessions/StartSessionDialog";
import { useFeature } from "@/features/shared/features";
import { useFormatDateTime } from "@/features/shared/hooks";
import { type FieldError, isApiError } from "@/lib/api";
import { cn } from "@/lib/cn";
import { describeError, fieldErrorMessage } from "@/lib/errors";

import { type Question, type QuestionType, type Test, teacherApi, teacherKeys, useQuestions, useTest } from "../api";
import { LanguageBadge, TestStatusBadge } from "../TestStatusBadge";
import { QuestionEditor, useStarterTexts } from "./QuestionEditor";
import { AddQuestionMenu, QuestionList } from "./QuestionList";
import { type QuestionDraft, starterDraft, toRequest } from "./questionModel";
import { TestSettingsPanel } from "./TestSettingsPanel";
import type { SaveStatus } from "./useAutosave";

const UNDO_MS = 5000;
const RANK: Record<SaveStatus, number> = {
  conflict: 6,
  error: 5,
  saving: 4,
  pending: 3,
  invalid: 2,
  saved: 1,
  idle: 0,
};

function SaveChip({ status }: { status: SaveStatus }) {
  const { t } = useTranslation("teacher");
  const view: Record<SaveStatus, { icon: React.ReactNode; text: string; className: string }> = {
    idle: {
      icon: <Check className="size-3.5" aria-hidden="true" />,
      text: t("builder.status.saved"),
      className: "text-muted",
    },
    saved: {
      icon: <Check className="size-3.5" aria-hidden="true" />,
      text: t("builder.status.saved"),
      className: "text-success",
    },
    pending: {
      icon: <Loader2 className="size-3.5 animate-spin" aria-hidden="true" />,
      text: t("builder.status.saving"),
      className: "text-muted",
    },
    saving: {
      icon: <Loader2 className="size-3.5 animate-spin" aria-hidden="true" />,
      text: t("builder.status.saving"),
      className: "text-muted",
    },
    invalid: {
      icon: <CircleAlert className="size-3.5" aria-hidden="true" />,
      text: t("builder.status.invalid"),
      className: "text-warning",
    },
    conflict: {
      icon: <AlertTriangle className="size-3.5" aria-hidden="true" />,
      text: t("builder.status.conflict"),
      className: "text-danger",
    },
    error: {
      icon: <AlertTriangle className="size-3.5" aria-hidden="true" />,
      text: t("builder.status.error"),
      className: "text-danger",
    },
  };
  const v = view[status];
  return (
    // Fixed width: the chip never shifts the layout; text changes fade in place.
    <span
      role="status"
      aria-live="polite"
      className={cn(
        "inline-flex min-w-36 items-center gap-1.5 text-xs font-medium transition-colors duration-[var(--duration-fast)]",
        v.className,
      )}
    >
      {v.icon}
      <span key={status} className="animate-[toast-in_var(--duration-fast)_var(--ease-entrance)]">
        {v.text}
      </span>
    </span>
  );
}

/** `questions[3]` (server publish problem) → order index 3. */
function questionIndex(field: string): number | null {
  const m = /^questions\[(\d+)\]/i.exec(field);
  return m ? Number(m[1]) : null;
}

export function TestBuilderPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["teacher", "common", "bank", "sessions"]);
  const toast = useToast();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const [fromBank, setFromBank] = useState(false);
  const aiGenerate = useFeature("AiQuestionGeneration");
  const aiTranslate = useFeature("AiTranslation");
  const aiQuality = useFeature("AiQualityReview");
  const sessionsOn = useFeature("ExamSessions");
  const [startSession, setStartSession] = useState(false);
  const queryClient = useQueryClient();
  const format = useFormatDateTime();
  const starters = useStarterTexts();
  const testQuery = useTest(testId);
  const questionsQuery = useQuestions(testId);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [statuses, setStatuses] = useState<Record<string, SaveStatus>>({});
  const [problemCounts, setProblemCounts] = useState<Record<string, number>>({});
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [publishProblems, setPublishProblems] = useState<FieldError[] | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [hidden, setHidden] = useState<ReadonlySet<string>>(new Set());
  const deleteTimers = useRef(new Map<string, number>());

  const test = testQuery.data;
  const questions = useMemo(
    () => [...(questionsQuery.data ?? [])].sort((a, b) => a.orderIndex - b.orderIndex).filter((q) => !hidden.has(q.id)),
    [questionsQuery.data, hidden],
  );
  const selected = questions.find((q) => q.id === selectedId) ?? questions[0] ?? null;

  // `?question=` (from the quality review) opens that question once.
  const linked = params.get("question");
  useEffect(() => {
    if (!linked || !questionsQuery.data) return;
    if (questionsQuery.data.some((q) => q.id === linked)) setSelectedId(linked);
    setParams({}, { replace: true });
  }, [linked, questionsQuery.data, setParams]);

  const hasAttempts = (test?.attemptCount ?? 0) > 0;
  const questionsReadOnly = !test || test.status !== "Draft" || hasAttempts;

  const status = useMemo(() => {
    let worst: SaveStatus = "idle";
    for (const s of Object.values(statuses)) if (RANK[s] > RANK[worst]) worst = s;
    return worst;
  }, [statuses]);

  const reportStatus = useCallback(
    (source: string) => (s: SaveStatus, error?: unknown) => {
      setStatuses((current) => ({ ...current, [source]: s }));
      if (s === "error" && !(isApiError(error) && error.status === 400)) {
        const view = describeError(error);
        toast.show({ title: t("teacher:builder.saveFailed"), description: view.message, tone: "danger" });
      }
    },
    [toast, t],
  );

  const onProblems = useCallback((id: string, count: number) => {
    setProblemCounts((current) => (current[id] === count ? current : { ...current, [id]: count }));
  }, []);
  const invalidIds = useMemo(
    () =>
      new Set(
        Object.entries(problemCounts)
          .filter(([, n]) => n > 0)
          .map(([id]) => id),
      ),
    [problemCounts],
  );

  const setQuestions = (update: (list: Question[]) => Question[]) =>
    queryClient.setQueryData<Question[]>(teacherKeys.questions(testId), (list) => update(list ?? []));
  const setTest = (next: Test) => queryClient.setQueryData(teacherKeys.test(testId), next);

  // Pending deletes are sent when leaving the page.
  useEffect(() => {
    const timers = deleteTimers.current;
    return () => {
      for (const [id, timer] of timers) {
        window.clearTimeout(timer);
        void teacherApi.deleteQuestion(testId, id).catch(() => undefined);
      }
    };
  }, [testId]);

  const fail = (error: unknown) => {
    const view = describeError(error);
    toast.show({ title: view.message, description: view.traceId, tone: "danger" });
  };

  const append = async (draft: QuestionDraft, afterId?: string) => {
    setBusy("add");
    try {
      const created = await teacherApi.createQuestion(testId, toRequest(draft));
      let list = [...questions, created];
      if (afterId) {
        const ids = questions.map((q) => q.id);
        ids.splice(ids.indexOf(afterId) + 1, 0, created.id);
        await teacherApi.reorder(testId, ids);
        list = ids.map((id, i) => ({ ...(list.find((q) => q.id === id) as Question), orderIndex: i }));
      }
      setQuestions(() => list);
      setSelectedId(created.id);
      void queryClient.invalidateQueries({ queryKey: teacherKeys.test(testId) });
    } catch (error) {
      fail(error);
    } finally {
      setBusy(null);
    }
  };

  const addQuestion = (type: QuestionType) => void append(starterDraft(type, starters));

  const reorder = async (ids: string[]) => {
    const before = questionsQuery.data ?? [];
    setQuestions((list) =>
      list.map((q) => ({ ...q, orderIndex: ids.indexOf(q.id) >= 0 ? ids.indexOf(q.id) : q.orderIndex })),
    );
    try {
      await teacherApi.reorder(testId, ids);
    } catch (error) {
      setQuestions(() => before);
      fail(error);
    }
  };

  const remove = (question: Question) => {
    const index = questions.findIndex((q) => q.id === question.id);
    setHidden((h) => new Set(h).add(question.id));
    setSelectedId(questions[index + 1]?.id ?? questions[index - 1]?.id ?? null);
    const restore = () => {
      setHidden((h) => {
        const next = new Set(h);
        next.delete(question.id);
        return next;
      });
    };
    const timer = window.setTimeout(() => {
      deleteTimers.current.delete(question.id);
      teacherApi
        .deleteQuestion(testId, question.id)
        .then(() => {
          setQuestions((list) => list.filter((q) => q.id !== question.id));
          restore();
          void queryClient.invalidateQueries({ queryKey: teacherKeys.test(testId) });
        })
        .catch((error: unknown) => {
          restore();
          fail(error);
        });
    }, UNDO_MS);
    deleteTimers.current.set(question.id, timer);
    toast.show({
      title: t("teacher:builder.deleted", { number: index + 1 }),
      tone: "info",
      action: {
        label: t("teacher:builder.undo"),
        onClick: () => {
          window.clearTimeout(deleteTimers.current.get(question.id));
          deleteTimers.current.delete(question.id);
          restore();
          setSelectedId(question.id);
        },
      },
    });
  };

  const transition = async (action: "publish" | "unpublish" | "close" | "reopen") => {
    if (!test) return;
    setBusy(action);
    try {
      const next = await teacherApi.transition(test.id, action);
      setTest(next);
      toast.show({ title: t(`teacher:builder.done.${action}`), tone: "success" });
      void queryClient.invalidateQueries({ queryKey: teacherKeys.testsAll(test.moduleId) });
    } catch (error) {
      if (action === "publish" && isApiError(error) && error.status === 400 && error.fieldErrors.length > 0) {
        setPublishProblems([...error.fieldErrors]);
      } else {
        fail(error);
      }
    } finally {
      setBusy(null);
    }
  };

  const duplicateTest = async () => {
    if (!test) return;
    setBusy("duplicate");
    try {
      const copy = await teacherApi.duplicateTest(test.id);
      toast.show({ title: t("teacher:builder.done.duplicate"), tone: "success" });
      void navigate(`/teacher/tests/${copy.id}/edit`);
    } catch (error) {
      fail(error);
    } finally {
      setBusy(null);
    }
  };

  if (testQuery.isError || questionsQuery.isError) {
    return (
      <ErrorState
        message={describeError(testQuery.error ?? questionsQuery.error).message}
        onRetry={() => void testQuery.refetch()}
      />
    );
  }
  if (!test || !questionsQuery.data) {
    return (
      <div className="flex flex-col gap-4">
        <Skeleton className="h-12 w-full" />
        <div className="grid gap-6 lg:grid-cols-[18rem_1fr]">
          <Skeleton className="h-96" />
          <Skeleton className="h-96" />
        </div>
      </div>
    );
  }

  const savingNow = status === "saving" || status === "pending";
  const timeTotal = questions.reduce((n, q) => n + (q.timeLimitSeconds ?? 0), 0);
  const sortedProblems = publishProblems
    ? [...publishProblems].sort((a, b) => (questionIndex(a.field) ?? -1) - (questionIndex(b.field) ?? -1))
    : [];

  return (
    <div className="flex flex-col gap-4">
      <div className="sticky top-0 z-20 -mx-4 flex flex-wrap items-center gap-3 border-b border-line bg-canvas/95 px-4 py-3 backdrop-blur sm:-mx-6 sm:px-6">
        <Link to={`/teacher/modules/${test.moduleId}`} className={buttonClasses("ghost", "sm")}>
          <ArrowLeft className="size-4" aria-hidden="true" />
          {t("common:actions.back")}
        </Link>
        <SaveChip status={status} />
        <div className="flex min-w-0 flex-1 items-center gap-2">
          <h1 className="truncate text-lg font-semibold">{test.title}</h1>
          <TestStatusBadge status={test.status} />
          <LanguageBadge language={test.language} />
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {questionsReadOnly ? null : (
            <Button
              size="sm"
              variant="ghost"
              leftIcon={<Library className="size-4" aria-hidden="true" />}
              onClick={() => setFromBank(true)}
            >
              {t("bank:fromBank.open")}
            </Button>
          )}
          {questionsReadOnly ? null : (
            <Link to={`/teacher/tests/${test.id}/import`} className={buttonClasses("ghost", "sm")}>
              <Sparkles className="size-4" aria-hidden="true" />
              {t("teacher:builder.importAi")}
            </Link>
          )}
          {aiGenerate && !questionsReadOnly ? (
            <Link to={`/teacher/ai/generate?testId=${test.id}`} className={buttonClasses("ghost", "sm")}>
              <Sparkles className="size-4" aria-hidden="true" />
              {t("bank:toolbar.generateQuestions")}
            </Link>
          ) : null}
          {aiTranslate && questions.length > 0 ? (
            <Link to={`/teacher/tests/${test.id}/translate`} className={buttonClasses("ghost", "sm")}>
              <Languages className="size-4" aria-hidden="true" />
              {t("bank:toolbar.translate")}
            </Link>
          ) : null}
          {aiQuality && questions.length > 0 ? (
            <Link to={`/teacher/tests/${test.id}/quality`} className={buttonClasses("ghost", "sm")}>
              <ShieldCheck className="size-4" aria-hidden="true" />
              {t("bank:toolbar.quality")}
            </Link>
          ) : null}
          {test.status !== "Draft" ? (
            <Link to={`/teacher/tests/${test.id}/integrity`} className={buttonClasses("ghost", "sm")}>
              <ScanSearch className="size-4" aria-hidden="true" />
              {t("teacher:builder.integrity")}
            </Link>
          ) : null}
          {test.status !== "Draft" ? (
            <>
              <Link to={`/teacher/tests/${test.id}/results`} className={buttonClasses("ghost", "sm")}>
                <ClipboardList className="size-4" aria-hidden="true" />
                {t("teacher:results.title")}
              </Link>
              <Link to={`/teacher/tests/${test.id}/live`} className={buttonClasses("ghost", "sm")}>
                <Radio className="size-4" aria-hidden="true" />
                {t("teacher:live.title")}
              </Link>
              <Link to={`/teacher/tests/${test.id}/statistics`} className={buttonClasses("ghost", "sm")}>
                <BarChart3 className="size-4" aria-hidden="true" />
                {t("teacher:stats.title")}
              </Link>
            </>
          ) : null}
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Settings2 className="size-4" aria-hidden="true" />}
            onClick={() => setSettingsOpen(true)}
          >
            {t("teacher:builder.settings")}
          </Button>
          <Link to={`/teacher/tests/${test.id}/overrides`} className={buttonClasses("ghost", "sm")}>
            <UserCog className="size-4" aria-hidden="true" />
            {t("sessions:overrides.open")}
          </Link>
          <Link to={`/teacher/tests/${test.id}/preview`} className={buttonClasses("secondary", "sm")}>
            <Eye className="size-4" aria-hidden="true" />
            {t("teacher:builder.preview")}
          </Link>
          {test.status === "Draft" ? (
            <Button
              size="sm"
              onClick={() => void transition("publish")}
              loading={busy === "publish"}
              disabled={savingNow || status === "conflict"}
            >
              {t("teacher:builder.publish")}
            </Button>
          ) : null}
          {test.status === "Published" ? (
            <>
              {sessionsOn && test.kind !== "Practice" ? (
                <Button
                  size="sm"
                  variant="secondary"
                  leftIcon={<DoorOpen className="size-4" aria-hidden="true" />}
                  onClick={() => setStartSession(true)}
                >
                  {t("sessions:start.open")}
                </Button>
              ) : null}
              {hasAttempts ? null : (
                <Button
                  size="sm"
                  variant="ghost"
                  onClick={() => void transition("unpublish")}
                  loading={busy === "unpublish"}
                >
                  {t("teacher:builder.unpublish")}
                </Button>
              )}
              <Button size="sm" variant="secondary" onClick={() => void transition("close")} loading={busy === "close"}>
                {t("teacher:builder.close")}
              </Button>
            </>
          ) : null}
          {test.status === "Closed" ? (
            <Button size="sm" variant="secondary" onClick={() => void transition("reopen")} loading={busy === "reopen"}>
              {t("teacher:builder.reopen")}
            </Button>
          ) : null}
        </div>
      </div>

      {hasAttempts ? (
        <div
          role="note"
          className="flex flex-wrap items-center gap-3 rounded-[var(--radius-card)] border border-warning/40 bg-warning-tint px-4 py-3 text-sm"
        >
          <Lock className="size-4 shrink-0 text-warning" aria-hidden="true" />
          <span className="flex-1">{t("teacher:builder.lockedBanner", { count: test.attemptCount })}</span>
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<Copy className="size-4" aria-hidden="true" />}
            onClick={() => void duplicateTest()}
            loading={busy === "duplicate"}
          >
            {t("teacher:builder.duplicateDraft")}
          </Button>
        </div>
      ) : test.status !== "Draft" ? (
        <div
          role="note"
          className="flex flex-wrap items-center gap-3 rounded-[var(--radius-card)] border border-info/40 bg-info-tint px-4 py-3 text-sm"
        >
          <Lock className="size-4 shrink-0 text-info" aria-hidden="true" />
          <span className="flex-1">
            {t("teacher:builder.publishedBanner", {
              from: format.dateTime(test.availableFrom),
              until: format.dateTime(test.availableUntil),
            })}
          </span>
        </div>
      ) : null}

      {test.navigationMode === "Linear" && timeTotal > 0 ? (
        <div
          role="note"
          className={cn(
            "flex items-center gap-3 rounded-[var(--radius-card)] border px-4 py-3 text-sm",
            timeTotal > test.durationMinutes * 60 ? "border-warning/50 bg-warning-tint" : "border-line bg-sunken/60",
          )}
        >
          <Timer className="size-4 shrink-0 text-primary" aria-hidden="true" />
          {t(timeTotal > test.durationMinutes * 60 ? "bank:timeLimit.tooLong" : "bank:timeLimit.total", {
            total: Math.ceil(timeTotal / 60),
            duration: test.durationMinutes,
          })}
        </div>
      ) : null}

      <div className="grid items-start gap-6 lg:grid-cols-[18rem_minmax(0,1fr)]">
        <aside className="card p-3 lg:sticky lg:top-20">
          <QuestionList
            questions={questions}
            selectedId={selected?.id ?? null}
            invalidIds={invalidIds}
            readOnly={questionsReadOnly}
            onSelect={setSelectedId}
            onReorder={(ids) => void reorder(ids)}
            onAdd={addQuestion}
          />
        </aside>
        <div className="min-w-0">
          {selected ? (
            <QuestionEditor
              key={selected.id}
              testId={testId}
              test={test}
              question={selected}
              number={questions.indexOf(selected) + 1}
              readOnly={questionsReadOnly}
              onSaved={(saved) =>
                setQuestions((list) =>
                  list.map((q) => (q.id === saved.id ? { ...saved, orderIndex: q.orderIndex } : q)),
                )
              }
              onStatus={reportStatus(`q:${selected.id}`)}
              onProblems={onProblems}
              onDuplicate={(draft) => void append(draft, selected.id)}
              onDelete={() => remove(selected)}
            />
          ) : (
            <EmptyState
              title={t("teacher:builder.emptyTitle")}
              description={questionsReadOnly ? undefined : t("teacher:builder.emptyText")}
              action={
                questionsReadOnly ? undefined : (
                  <div className="w-64">
                    <AddQuestionMenu onAdd={addQuestion} label={t("teacher:builder.addFirst")} />
                  </div>
                )
              }
            />
          )}
        </div>
      </div>

      <DrawRules testId={testId} readOnly={questionsReadOnly} />

      {startSession ? <StartSessionDialog testId={testId} onClose={() => setStartSession(false)} /> : null}

      {fromBank ? (
        <AddFromBankModal
          testId={testId}
          onClose={() => setFromBank(false)}
          onAdded={(created) => {
            setFromBank(false);
            setQuestions((list) => [...list, ...created]);
            if (created[0]) setSelectedId(created[0].id);
            void queryClient.invalidateQueries({ queryKey: teacherKeys.questions(testId) });
            void queryClient.invalidateQueries({ queryKey: teacherKeys.test(testId) });
            toast.show({ title: t("bank:fromBank.added", { count: created.length }), tone: "success" });
          }}
        />
      ) : null}

      <TestSettingsPanel
        test={test}
        open={settingsOpen}
        onClose={() => setSettingsOpen(false)}
        onSaved={setTest}
        onStatus={reportStatus("settings")}
        timeZone={format.timeZone}
      />

      <Modal
        open={publishProblems !== null}
        onClose={() => setPublishProblems(null)}
        title={t("teacher:builder.checklistTitle")}
        description={t("teacher:builder.checklistText", { count: sortedProblems.length })}
      >
        <ol className="flex flex-col gap-2">
          {sortedProblems.map((p, i) => {
            const index = questionIndex(p.field);
            const target = index !== null ? (questionsQuery.data ?? []).find((q) => q.orderIndex === index) : undefined;
            return (
              <li
                key={`${p.field}-${p.code}-${i}`}
                className="flex animate-[rise-in_var(--duration-medium)_var(--ease-entrance)_both] items-start gap-3 rounded-[var(--radius-control)] border border-line px-3 py-2"
                style={{ animationDelay: `${i * 40}ms` }}
              >
                <CircleAlert className="mt-0.5 size-4 shrink-0 text-danger" aria-hidden="true" />
                <span className="flex flex-1 flex-col gap-0.5 text-sm">
                  <span className="font-medium">
                    {index !== null
                      ? t("teacher:builder.questionN", { number: index + 1 })
                      : t(
                          `teacher:builder.problemArea.${p.field.split(/[.[]/)[0] === "questions" ? "questions" : "settings"}`,
                        )}
                  </span>
                  <span className="text-muted">{fieldErrorMessage(p)}</span>
                </span>
                {target ? (
                  <Button
                    size="sm"
                    variant="ghost"
                    onClick={() => {
                      setSelectedId(target.id);
                      setPublishProblems(null);
                    }}
                  >
                    {t("teacher:builder.goTo")}
                  </Button>
                ) : p.field !== "questions" ? (
                  <Button
                    size="sm"
                    variant="ghost"
                    onClick={() => {
                      setPublishProblems(null);
                      setSettingsOpen(true);
                    }}
                  >
                    {t("teacher:builder.openSettings")}
                  </Button>
                ) : null}
              </li>
            );
          })}
        </ol>
      </Modal>
    </div>
  );
}
