import { useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, CircleAlert, CircleCheck, FileText, GraduationCap, Quote, Sparkles } from "lucide-react";
import { type ReactNode, useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { useNavigate } from "react-router";

import { RichTextEditor } from "@/components/editor/RichTextEditor";
import { Badge, type Tone } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Checkbox, RadioGroup } from "@/components/ui/Choice";
import { PageHeader } from "@/components/ui/Header";
import { Select } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { EmptyState } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import {
  type Difficulty,
  EDITABLE_TYPES,
  type QuestionType,
  type SaveQuestionRequest,
  type Test,
  teacherKeys,
} from "@/features/teacher/api";
import { TypeEditor, useStarterTexts } from "@/features/teacher/builder/QuestionEditor";
import { QuestionTypeIcon } from "@/features/teacher/builder/QuestionTypeIcon";
import {
  changeType,
  problemFor,
  type QuestionDraft,
  syncBlanks,
  validateDraft,
} from "@/features/teacher/builder/questionModel";
import { message } from "@/features/teacher/builder/editors";
import { type FieldError, isApiError } from "@/lib/api";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";
import { i18n } from "@/lib/i18n";

import "../locales";
import { aiApi, type AnswerSource, type ImportDraft } from "../api";
import {
  blockingReason,
  type Confidence,
  confidenceLevel,
  insertRequests,
  type ReviewItem,
  splitBulkField,
  toReviewItem,
} from "../importModel";

type Filter = "all" | "problems" | "suggested" | "missing";

const CONFIDENCE_TONE: Record<Confidence, Tone> = { High: "success", Medium: "info", Low: "danger" };

/** Translated warning code, or a neutral fallback (codes come from the AI service). */
export function warningText(code: string): string {
  const key = `ai:warnings.${code}`;
  return i18n.exists(key) ? i18n.t(key as never) : i18n.t("ai:warnings.UNKNOWN", { code });
}

function SourceBadge({ source }: { source: AnswerSource }) {
  const { t } = useTranslation("ai");
  if (source === "Marked")
    return (
      <Badge tone="success" icon={CircleCheck}>
        {t("review.source.Marked")}
      </Badge>
    );
  if (source === "AiSuggested")
    return (
      <Badge tone="warning" icon={Sparkles}>
        <span className="shiny-text">{t("review.source.AiSuggested")}</span>
      </Badge>
    );
  return (
    <Badge tone="danger" icon={CircleAlert}>
      {t("review.source.Missing")}
    </Badge>
  );
}

function DraftCard({
  item,
  number,
  index,
  selected,
  serverProblems,
  onSelect,
  onChange,
}: {
  item: ReviewItem;
  number: number;
  index: number;
  selected: boolean;
  serverProblems: readonly FieldError[];
  onSelect: (selected: boolean) => void;
  onChange: (patch: Partial<ReviewItem>) => void;
}) {
  const { t } = useTranslation(["ai", "teacher"]);
  const starters = useStarterTexts();
  const clientProblems = useMemo(() => validateDraft(item.draft), [item.draft]);
  const problems = clientProblems.length > 0 ? clientProblems : serverProblems;
  const reason = blockingReason(item);
  const confidence = confidenceLevel(item.confidence);
  const headingId = `draft-${item.key}`;

  const patchDraft = (next: Partial<QuestionDraft>, answer: boolean) => {
    const merged = { ...item.draft, ...next };
    if (merged.type === "FillInTheBlanks" && next.text !== undefined)
      merged.blanks = syncBlanks(merged.text, merged.blanks);
    onChange({ draft: merged, ...(answer ? { touchedAnswer: true } : {}) });
  };

  return (
    <li
      className="animate-[rise-in_var(--duration-medium)_var(--ease-entrance)_both]"
      style={{ animationDelay: `${Math.min(index, 20) * 40}ms` }}
    >
      <article
        aria-labelledby={headingId}
        className={cn(
          "card flex flex-col transition-opacity",
          !item.include && "opacity-60",
          reason && item.include && "border-warning/60",
        )}
      >
        <header className="flex flex-wrap items-center gap-3 border-b border-line px-5 py-3">
          <Checkbox
            checked={selected}
            onChange={(e) => onSelect(e.target.checked)}
            label={<span className="sr-only">{t("ai:review.select", { number })}</span>}
          />
          <QuestionTypeIcon type={item.draft.type} className="size-4 text-primary" />
          <h3 id={headingId} className="text-base font-semibold">
            {t("teacher:builder.questionN", { number })}
          </h3>
          <Badge tone={CONFIDENCE_TONE[confidence]}>
            {t(`ai:review.confidence.${confidence}`)} · {Math.round(item.confidence * 100)}%
          </Badge>
          <SourceBadge source={item.answerSource} />
          {item.bloomLevel ? (
            <Badge tone="info" icon={GraduationCap}>
              {t(`ai:tools.bloom.${item.bloomLevel}` as never)}
            </Badge>
          ) : null}
          {item.sourcePage ? (
            <span className="inline-flex items-center gap-1 text-xs text-muted">
              <FileText className="size-3.5" aria-hidden="true" />
              {t("ai:review.page", { page: item.sourcePage })}
            </span>
          ) : null}
          <div className="ml-auto flex flex-wrap items-center gap-3">
            <div className="w-48">
              <Select
                label={t("ai:review.changeType")}
                hideLabel
                value={item.draft.type}
                options={EDITABLE_TYPES.map((type) => ({ value: type, label: t(`teacher:types.${type}.name`) }))}
                onChange={(e) =>
                  onChange({
                    draft: changeType(item.draft, e.target.value as QuestionType, starters),
                    touchedAnswer: true,
                  })
                }
              />
            </div>
            <Checkbox
              checked={item.include}
              onChange={(e) => onChange({ include: e.target.checked })}
              label={t("ai:review.include")}
            />
          </div>
        </header>
        {item.include ? (
          <div className="flex flex-col gap-5 px-5 py-4">
            {item.sourceQuote ? (
              <blockquote className="flex gap-2 border-l-4 border-primary/50 bg-brand-50/60 px-3 py-2 text-sm text-fg italic dark:bg-primary/10">
                <Quote className="mt-0.5 size-4 shrink-0 text-primary not-italic" aria-hidden="true" />
                <span>
                  <span className="sr-only">{t("ai:tools.sourceQuote")}: </span>
                  {item.sourceQuote}
                </span>
              </blockquote>
            ) : null}
            {item.warnings.length > 0 ? (
              <ul className="flex flex-col gap-1 rounded-[var(--radius-control)] bg-warning-tint px-3 py-2 text-sm text-fg">
                {item.warnings.map((w) => (
                  <li key={w} className="flex items-start gap-2">
                    <AlertTriangle className="mt-0.5 size-4 shrink-0 text-warning" aria-hidden="true" />
                    {warningText(w)}
                  </li>
                ))}
              </ul>
            ) : null}
            <RichTextEditor
              label={t("teacher:builder.text")}
              required
              minHeight="sm"
              value={item.draft.text}
              onChange={(text) => patchDraft({ text }, false)}
              error={message(problemFor(problems, "text"))}
            />
            <TypeEditor draft={item.draft} onChange={(p) => patchDraft(p, true)} problems={problems} readOnly={false} />
            <div className="flex flex-wrap items-end gap-3">
              <div className="w-32">
                <NumberInput
                  label={t("teacher:builder.points")}
                  value={item.draft.points}
                  onChange={(v) => patchDraft({ points: v ?? 0 }, false)}
                  min={0.5}
                  max={100}
                  step={0.5}
                  decimals={1}
                  error={message(problemFor(problems, "points"))}
                />
              </div>
              <div className="w-40">
                <Select
                  label={t("teacher:builder.difficulty")}
                  value={item.draft.difficulty}
                  options={(["Easy", "Medium", "Hard"] as Difficulty[]).map((d) => ({
                    value: d,
                    label: t(`teacher:difficulty.${d}`),
                  }))}
                  onChange={(e) => patchDraft({ difficulty: e.target.value as Difficulty }, false)}
                />
              </div>
            </div>
            {item.answerSource === "AiSuggested" ? (
              <div className="rounded-[var(--radius-control)] border border-warning/50 bg-warning-tint px-3 py-2">
                <Checkbox
                  checked={item.checked}
                  onChange={(e) => onChange({ checked: e.target.checked })}
                  label={t("ai:review.checked")}
                  description={t("ai:review.checkedHint")}
                />
              </div>
            ) : null}
            {reason ? (
              <p className="flex items-center gap-2 text-sm font-medium text-danger">
                <CircleAlert className="size-4" aria-hidden="true" />
                {t(`ai:review.blocked.${reason}`)}
              </p>
            ) : null}
          </div>
        ) : null}
      </article>
    </li>
  );
}

/** Where reviewed questions go: the test (default, `/questions/bulk`) or a custom target (bank category). */
export type ReviewTarget = {
  title?: string;
  description: string;
  insert: (questions: SaveQuestionRequest[]) => Promise<{ count: number; to: string }>;
};

export function ReviewScreen({
  testId,
  test,
  draft,
  back,
  target,
}: {
  testId: string;
  test: Test | null;
  draft: ImportDraft;
  back: ReactNode;
  target?: ReviewTarget;
}) {
  const { t } = useTranslation(["ai", "teacher", "common"]);
  const toast = useToast();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [items, setItems] = useState<ReviewItem[]>(() => draft.questions.map(toReviewItem));
  const [filter, setFilter] = useState<Filter>("all");
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [bulkPoints, setBulkPoints] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [serverErrors, setServerErrors] = useState<Map<string, FieldError[]>>(new Map());
  const [formError, setFormError] = useState<string | null>(null);

  const included = items.filter((i) => i.include);
  const blocked = included.filter((i) => blockingReason(i) !== null);
  const visible = items.filter((i) => {
    if (filter === "problems") return blockingReason(i) !== null || i.warnings.length > 0;
    if (filter === "suggested") return i.answerSource === "AiSuggested";
    if (filter === "missing") return i.answerSource === "Missing";
    return true;
  });

  const update = (key: string, patch: Partial<ReviewItem>) =>
    setItems((list) => list.map((i) => (i.key === key ? { ...i, ...patch } : i)));
  const updateSelected = (patch: (d: QuestionDraft) => Partial<QuestionDraft>) =>
    setItems((list) => list.map((i) => (selected.has(i.key) ? { ...i, draft: { ...i.draft, ...patch(i.draft) } } : i)));

  const insert = async () => {
    setBusy(true);
    setFormError(null);
    setServerErrors(new Map());
    try {
      if (target) {
        const done = await target.insert(insertRequests(items));
        toast.show({ title: t("ai:review.inserted", { count: done.count }), tone: "success" });
        void navigate(done.to);
        return;
      }
      const result = await aiApi.bulkInsert(testId, insertRequests(items));
      await queryClient.invalidateQueries({ queryKey: teacherKeys.questions(testId) });
      void queryClient.invalidateQueries({ queryKey: teacherKeys.test(testId) });
      toast.show({ title: t("ai:review.inserted", { count: result.createdIds.length }), tone: "success" });
      void navigate(`/teacher/tests/${testId}/edit`);
    } catch (error) {
      if (isApiError(error) && error.status === 400 && error.fieldErrors.length > 0) {
        const map = new Map<string, FieldError[]>();
        for (const fe of error.fieldErrors) {
          const split = splitBulkField(fe.field);
          const target = split ? included[split.index] : undefined;
          if (split && target) map.set(target.key, [...(map.get(target.key) ?? []), { ...fe, field: split.field }]);
        }
        setServerErrors(map);
        setFormError(map.size > 0 ? t("ai:review.serverProblems", { count: map.size }) : describeError(error).message);
      } else {
        setFormError(describeError(error).message);
      }
    } finally {
      setBusy(false);
    }
  };

  const insertReason =
    included.length === 0
      ? t("ai:review.noneIncluded")
      : blocked.length > 0
        ? t("ai:review.blockedCount", { count: blocked.length })
        : null;

  if (items.length === 0) {
    return (
      <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
        {back}
        <EmptyState icon={FileText} title={t("ai:review.noneFound")} description={t("ai:review.noneFoundText")} />
      </div>
    );
  }

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-6">
      {back}
      <PageHeader
        title={target?.title ?? t("ai:review.title")}
        description={
          target
            ? target.description
            : t("ai:review.summary", {
                count: items.length,
                language: draft.detectedLanguage
                  ? t(`common:language.${draft.detectedLanguage}` as never)
                  : t("ai:review.languageUnknown"),
                title: test?.title ?? "",
              })
        }
      />
      {draft.warnings && draft.warnings.length > 0 ? (
        <ul className="flex flex-col gap-1 rounded-[var(--radius-card)] border border-warning/40 bg-warning-tint px-4 py-3 text-sm">
          {draft.warnings.map((w) => (
            <li key={w} className="flex items-start gap-2">
              <AlertTriangle className="mt-0.5 size-4 shrink-0 text-warning" aria-hidden="true" />
              {warningText(w)}
            </li>
          ))}
        </ul>
      ) : null}

      <div className="card sticky top-0 z-20 flex flex-col gap-4 p-4">
        <RadioGroup<Filter>
          legend={t("ai:review.filter")}
          name="review-filter"
          orientation="horizontal"
          value={filter}
          onChange={setFilter}
          options={[
            { value: "all", label: t("ai:review.filters.all", { count: items.length }) },
            { value: "problems", label: t("ai:review.filters.problems") },
            { value: "suggested", label: t("ai:review.filters.suggested") },
            { value: "missing", label: t("ai:review.filters.missing") },
          ]}
        />
        <div className="flex flex-wrap items-end gap-3">
          <Checkbox
            checked={visible.length > 0 && visible.every((i) => selected.has(i.key))}
            onChange={(e) => setSelected(e.target.checked ? new Set(visible.map((i) => i.key)) : new Set())}
            label={t("ai:review.selectAll", { count: selected.size })}
          />
          <div className="w-32">
            <NumberInput
              label={t("ai:review.setPoints")}
              value={bulkPoints}
              onChange={setBulkPoints}
              min={0.5}
              max={100}
              step={0.5}
              decimals={1}
            />
          </div>
          <Button
            size="sm"
            variant="secondary"
            disabled={selected.size === 0 || bulkPoints === null}
            onClick={() => updateSelected(() => ({ points: bulkPoints ?? 1 }))}
          >
            {t("ai:review.apply")}
          </Button>
          <div className="w-40">
            <Select
              label={t("ai:review.setDifficulty")}
              value=""
              disabled={selected.size === 0}
              options={[
                { value: "", label: "—" },
                ...(["Easy", "Medium", "Hard"] as Difficulty[]).map((d) => ({
                  value: d,
                  label: t(`teacher:difficulty.${d}`),
                })),
              ]}
              onChange={(e) => e.target.value && updateSelected(() => ({ difficulty: e.target.value as Difficulty }))}
            />
          </div>
        </div>
      </div>

      {visible.length === 0 ? (
        <EmptyState title={t("ai:review.filterEmpty")} />
      ) : (
        <ol className="flex flex-col gap-4">
          {visible.map((item, i) => (
            <DraftCard
              key={item.key}
              item={item}
              index={i}
              number={items.indexOf(item) + 1}
              selected={selected.has(item.key)}
              serverProblems={serverErrors.get(item.key) ?? []}
              onSelect={(on) =>
                setSelected((s) => {
                  const next = new Set(s);
                  if (on) next.add(item.key);
                  else next.delete(item.key);
                  return next;
                })
              }
              onChange={(patch) => update(item.key, patch)}
            />
          ))}
        </ol>
      )}

      <div className="sticky bottom-0 z-20 -mx-4 flex flex-wrap items-center gap-3 border-t border-line bg-canvas/95 px-4 py-3 backdrop-blur sm:-mx-6 sm:px-6">
        <p
          id="insert-reason"
          className={cn("flex-1 text-sm", insertReason ? "text-danger" : "text-muted")}
          aria-live="polite"
        >
          {formError ?? insertReason ?? t("ai:review.ready", { count: included.length })}
        </p>
        <Button
          onClick={() => void insert()}
          loading={busy}
          disabled={insertReason !== null}
          aria-describedby="insert-reason"
        >
          {t("ai:review.insert", { count: included.length })}
        </Button>
      </div>
    </div>
  );
}
