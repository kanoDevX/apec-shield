import { useQueryClient } from "@tanstack/react-query";
import { Archive, ArchiveRestore, BarChart3, History, Save } from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { type RichTextApi, RichTextEditor } from "@/components/editor/RichTextEditor";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Select, Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { type Difficulty, EDITABLE_TYPES, type QuestionType } from "@/features/teacher/api";
import { ChipInput, message } from "@/features/teacher/builder/editors";
import { TypeEditor, useStarterTexts } from "@/features/teacher/builder/QuestionEditor";
import { QuestionTypeIcon } from "@/features/teacher/builder/QuestionTypeIcon";
import {
  changeType,
  fromQuestion,
  LIMITS,
  normaliseServerField,
  problemFor,
  type QuestionDraft,
  starterDraft,
  syncBlanks,
  toRequest,
  validateDraft,
} from "@/features/teacher/builder/questionModel";
import { type FieldError, isApiError } from "@/lib/api";
import { describeError } from "@/lib/errors";

import {
  type BankCategory,
  bankApi,
  bankKeys,
  type BankQuestion,
  isAiSource,
  useBankQuestion,
  useBankUsage,
  versionAsQuestion,
} from "./api";
import { canWrite, CategorySelect } from "./CategorySelect";
import { AiPill } from "./parts";
import { VersionHistory } from "./VersionHistory";

export type PanelMode = { kind: "view"; id: string } | { kind: "new"; categoryId: string | null; type: QuestionType };

/** Right pane: one bank question, edited in place; "Save" creates a new version. */
export function BankQuestionPanel({
  mode,
  categories,
  onCreated,
  onArchived,
}: {
  mode: PanelMode;
  categories: readonly BankCategory[];
  onCreated: (q: BankQuestion) => void;
  onArchived: () => void;
}) {
  const query = useBankQuestion(mode.kind === "view" ? mode.id : null);
  if (mode.kind === "view") {
    if (query.isError)
      return <ErrorState message={describeError(query.error).message} onRetry={() => void query.refetch()} />;
    if (!query.data) return <Skeleton className="h-96 w-full" />;
    return (
      <Editor
        key={`${query.data.id}-${query.data.currentVersionNo}-${query.data.isArchived}`}
        question={query.data}
        categories={categories}
        onCreated={onCreated}
        onArchived={onArchived}
      />
    );
  }
  return (
    <Editor
      key={`new-${mode.type}-${mode.categoryId ?? ""}`}
      question={null}
      newType={mode.type}
      newCategoryId={mode.categoryId}
      categories={categories}
      onCreated={onCreated}
      onArchived={onArchived}
    />
  );
}

function Editor({
  question,
  newType = "SingleChoice",
  newCategoryId = null,
  categories,
  onCreated,
  onArchived,
}: {
  question: BankQuestion | null;
  newType?: QuestionType;
  newCategoryId?: string | null;
  categories: readonly BankCategory[];
  onCreated: (q: BankQuestion) => void;
  onArchived: () => void;
}) {
  const { t } = useTranslation(["bank", "teacher", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const starters = useStarterTexts();
  const editor = useRef<RichTextApi | null>(null);
  const initial = useMemo(
    () => (question ? fromQuestion(versionAsQuestion(question.current, question.id)) : starterDraft(newType, starters)),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- the key remounts on version change
    [],
  );
  const [draft, setDraft] = useState<QuestionDraft>(initial);
  const [categoryId, setCategoryId] = useState<string | null>(question?.categoryId ?? newCategoryId);
  const [tags, setTags] = useState<string[]>(question?.tags ?? []);
  const [serverProblems, setServerProblems] = useState<FieldError[]>([]);
  const [busy, setBusy] = useState<"save" | "archive" | null>(null);
  const [history, setHistory] = useState(false);
  const readOnly = question ? !question.canEdit || question.isArchived : false;
  const usage = useBankUsage(question?.id ?? null);

  const clientProblems = useMemo(() => validateDraft(draft), [draft]);
  const problems = clientProblems.length > 0 ? clientProblems : serverProblems;
  const dirty =
    !question ||
    JSON.stringify(toRequest(draft)) !== JSON.stringify(toRequest(initial)) ||
    categoryId !== question.categoryId ||
    tags.join("\u0000") !== question.tags.join("\u0000");

  useEffect(() => setServerProblems([]), [draft]);

  const patch = (next: Partial<QuestionDraft>) =>
    setDraft((d) => {
      const merged = { ...d, ...next };
      if (merged.type === "FillInTheBlanks" && next.text !== undefined)
        merged.blanks = syncBlanks(merged.text, merged.blanks);
      return merged;
    });

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: bankKeys.searchAll() });
    void queryClient.invalidateQueries({ queryKey: bankKeys.categories() });
  };

  const save = async (override?: QuestionDraft) => {
    if (!categoryId) return;
    setBusy("save");
    try {
      const body = {
        categoryId,
        question: toRequest(override ?? draft),
        tags,
        ...(question ? { rowVersion: question.rowVersion } : {}),
      };
      const saved = question ? await bankApi.update(question.id, body) : await bankApi.create(body);
      queryClient.setQueryData(bankKeys.question(saved.id), saved);
      void queryClient.invalidateQueries({ queryKey: bankKeys.versions(saved.id) });
      refresh();
      toast.show({
        title: question ? t("bank:detail.saved", { number: saved.currentVersionNo }) : t("bank:detail.created"),
        tone: "success",
      });
      if (!question) onCreated(saved);
    } catch (error) {
      if (isApiError(error) && error.status === 400 && error.fieldErrors.length > 0) {
        setServerProblems(
          error.fieldErrors.map((f) => ({ ...f, field: normaliseServerField(f.field.replace(/^question\./i, "")) })),
        );
      }
      toast.show({ title: describeError(error).message, tone: "danger" });
    } finally {
      setBusy(null);
    }
  };

  const archive = async () => {
    if (!question) return;
    setBusy("archive");
    try {
      if (question.isArchived) await bankApi.bulk([question.id], "Restore");
      else await bankApi.archive(question.id);
      toast.show({ title: t(question.isArchived ? "bank:detail.restored" : "bank:detail.archived"), tone: "success" });
      void queryClient.invalidateQueries({ queryKey: bankKeys.question(question.id) });
      refresh();
      if (!question.isArchived) onArchived();
    } catch (error) {
      toast.show({ title: describeError(error).message, tone: "danger" });
    } finally {
      setBusy(null);
    }
  };

  const restoreVersion = async (versionNo: number) => {
    if (!question) return;
    const old = await bankApi.version(question.id, versionNo);
    const restored = fromQuestion(versionAsQuestion(old, question.id));
    setDraft(restored);
    await save(restored);
    setHistory(false);
  };

  const ai = question ? isAiSource(question.current.source) : false;
  const pValue = usage.data?.pValue;

  return (
    <article className="card flex flex-col" aria-labelledby="bank-question-title">
      <header className="flex flex-wrap items-center gap-2 border-b border-line px-5 py-3">
        <span className="inline-flex size-8 items-center justify-center rounded-[var(--radius-control)] bg-brand-50 text-primary dark:bg-primary/15">
          <QuestionTypeIcon type={draft.type} className="size-4" />
        </span>
        <h2 id="bank-question-title" className="text-base font-semibold">
          {question ? t("bank:detail.version", { number: question.currentVersionNo }) : t("bank:detail.newTitle")}
        </h2>
        {ai ? <AiPill /> : null}
        {question?.isArchived ? <Badge tone="neutral">{t("bank:list.archivedBadge")}</Badge> : null}
        <div className="ml-auto w-52">
          <Select
            label={t("teacher:builder.type")}
            hideLabel
            value={draft.type}
            disabled={readOnly}
            options={EDITABLE_TYPES.map((type) => ({ value: type, label: t(`teacher:types.${type}.name`) }))}
            onChange={(e) => setDraft((d) => changeType(d, e.target.value as QuestionType, starters))}
          />
        </div>
      </header>

      {question && !question.canEdit ? (
        <p className="border-b border-line bg-info-tint px-5 py-2 text-sm text-fg">{t("bank:detail.readOnly")}</p>
      ) : null}

      <div className="flex flex-col gap-5 px-5 py-4">
        <RichTextEditor
          label={t("teacher:builder.text")}
          required
          value={draft.text}
          onChange={(text) => patch({ text })}
          error={message(problemFor(problems, "text"))}
          disabled={readOnly}
          editorRef={(api) => {
            editor.current = api;
          }}
        />
        <TypeEditor
          draft={draft}
          onChange={patch}
          problems={problems}
          readOnly={readOnly}
          insertText={(text) => editor.current?.insertText(text)}
        />
        <Textarea
          label={t("teacher:builder.explanation")}
          optional
          rows={2}
          maxLength={LIMITS.explanation}
          value={draft.explanation}
          disabled={readOnly}
          onChange={(e) => patch({ explanation: e.target.value })}
        />
        <div className="grid gap-3 sm:grid-cols-3">
          <NumberInput
            label={t("teacher:builder.points")}
            value={draft.points}
            onChange={(v) => patch({ points: v ?? 0 })}
            min={0.5}
            max={100}
            step={0.5}
            decimals={1}
            disabled={readOnly}
            error={message(problemFor(problems, "points"))}
          />
          <Select
            label={t("teacher:builder.difficulty")}
            value={draft.difficulty}
            disabled={readOnly}
            options={(["Easy", "Medium", "Hard"] as Difficulty[]).map((d) => ({
              value: d,
              label: t(`teacher:difficulty.${d}`),
            }))}
            onChange={(e) => patch({ difficulty: e.target.value as Difficulty })}
          />
          <CategorySelect
            label={t("bank:detail.category")}
            categories={categories.filter((c) => canWrite(c) || c.id === categoryId)}
            value={categoryId}
            onChange={setCategoryId}
            writableOnly
            error={!categoryId ? t("bank:detail.pickCategory") : undefined}
          />
        </div>
        <ChipInput label={t("bank:detail.tags")} values={tags} onChange={setTags} max={20} disabled={readOnly} />
      </div>

      {question ? (
        <section aria-labelledby="usage" className="border-t border-line px-5 py-3">
          <h3 id="usage" className="mb-2 flex items-center gap-2 text-sm font-semibold">
            <BarChart3 className="size-4 text-primary" aria-hidden="true" />
            {t("bank:detail.usage")}
          </h3>
          {usage.data ? (
            <div className="flex flex-col gap-2 text-sm">
              <p className="flex flex-wrap gap-x-4 gap-y-1 text-muted">
                <span>{t("bank:detail.served", { count: usage.data.timesServed })}</span>
                {pValue !== null && pValue !== undefined ? (
                  <span title={t("bank:detail.pValueHint")} className="font-medium text-fg tabular">
                    {t("bank:detail.pValue", { percent: Math.round(pValue * 100) })}
                  </span>
                ) : (
                  <span>{t("bank:detail.noStats")}</span>
                )}
              </p>
              {usage.data.tests.length === 0 ? (
                <p className="text-muted">{t("bank:detail.notUsed")}</p>
              ) : (
                <ul className="flex flex-col gap-1">
                  <li className="text-muted">{t("bank:detail.usedIn", { count: usage.data.tests.length })}</li>
                  {usage.data.tests.map((u) => (
                    <li key={u.testId} className="flex items-center gap-2">
                      <Link
                        to={`/teacher/tests/${u.testId}/edit`}
                        className="font-medium text-primary underline-offset-2 hover:underline"
                      >
                        {u.title}
                      </Link>
                      {u.versionNo ? <span className="text-xs text-muted tabular">v{u.versionNo}</span> : null}
                      {u.inDrawPool ? <Badge tone="info">{t("bank:detail.inDrawPool")}</Badge> : null}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ) : (
            <Skeleton className="h-10 w-full" />
          )}
        </section>
      ) : null}

      <footer className="flex flex-wrap items-center gap-2 border-t border-line bg-sunken/50 px-5 py-3">
        {question ? (
          <>
            <Button
              variant="ghost"
              size="sm"
              leftIcon={<History className="size-4" aria-hidden="true" />}
              onClick={() => setHistory(true)}
            >
              {t("bank:detail.history")}
            </Button>
            {question.canEdit ? (
              <Button
                variant="ghost"
                size="sm"
                loading={busy === "archive"}
                leftIcon={
                  question.isArchived ? (
                    <ArchiveRestore className="size-4" aria-hidden="true" />
                  ) : (
                    <Archive className="size-4" aria-hidden="true" />
                  )
                }
                onClick={() => void archive()}
              >
                {t(question.isArchived ? "bank:detail.restore" : "bank:detail.archive")}
              </Button>
            ) : null}
          </>
        ) : null}
        <span className="ml-auto text-xs text-muted" aria-live="polite">
          {question && dirty && !readOnly ? t("bank:detail.unsaved") : ""}
        </span>
        {question && dirty && !readOnly ? (
          <Button variant="secondary" size="sm" onClick={() => setDraft(initial)}>
            {t("bank:detail.discard")}
          </Button>
        ) : null}
        {readOnly ? null : (
          <Button
            size="sm"
            loading={busy === "save"}
            disabled={!dirty || clientProblems.length > 0 || !categoryId}
            leftIcon={<Save className="size-4" aria-hidden="true" />}
            onClick={() => void save()}
          >
            {question ? t("bank:detail.save") : t("common:actions.save")}
          </Button>
        )}
      </footer>

      {question ? (
        <VersionHistory
          question={question}
          open={history}
          onClose={() => setHistory(false)}
          onRestore={restoreVersion}
        />
      ) : null}
    </article>
  );
}
