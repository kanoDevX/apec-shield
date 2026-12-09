import {
  closestCenter,
  DndContext,
  type DragEndEvent,
  KeyboardSensor,
  PointerSensor,
  useSensor,
  useSensors,
} from "@dnd-kit/core";
import {
  arrayMove,
  SortableContext,
  sortableKeyboardCoordinates,
  useSortable,
  verticalListSortingStrategy,
} from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import { GripVertical, Plus, Trash2, X } from "lucide-react";
import { type KeyboardEvent, type ReactNode, useId, useState } from "react";
import { useTranslation } from "react-i18next";

import { Switch } from "@/components/ui/Choice";
import { Field } from "@/components/ui/Field";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import type { FieldError } from "@/lib/api";
import { cn } from "@/lib/cn";
import { fieldErrorMessage } from "@/lib/errors";

import { type DraftOption, LIMITS, newKey, problemFor, type QuestionDraft } from "./questionModel";

export type EditorProps = {
  draft: QuestionDraft;
  onChange: (patch: Partial<QuestionDraft>) => void;
  problems: readonly FieldError[];
  readOnly: boolean;
};

export const message = (p: FieldError | undefined) => (p ? fieldErrorMessage(p) : undefined);

/** Accepted answers as removable chips; Enter or comma adds the typed value. */
export function ChipInput({
  label,
  values,
  onChange,
  error,
  hint,
  disabled,
  max = LIMITS.accepted,
}: {
  label: ReactNode;
  values: string[];
  onChange: (values: string[]) => void;
  error?: string | undefined;
  hint?: ReactNode;
  disabled?: boolean;
  max?: number;
}) {
  const { t } = useTranslation("teacher");
  const [text, setText] = useState("");
  const add = () => {
    const value = text.trim();
    if (!value || values.length >= max) return;
    if (!values.some((v) => v.toLowerCase() === value.toLowerCase()))
      onChange([...values, value.slice(0, LIMITS.shortAnswer)]);
    setText("");
  };
  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === "Enter" || e.key === ",") {
      e.preventDefault();
      add();
    } else if (e.key === "Backspace" && !text && values.length > 0) {
      onChange(values.slice(0, -1));
    }
  };
  return (
    <Field label={label} hint={hint ?? t("builder.chipsHint")} error={error}>
      {(a11y) => (
        <div
          className={cn(
            "flex min-h-10 flex-wrap items-center gap-1.5 rounded-[var(--radius-control)] border border-line-strong bg-surface px-2 py-1.5",
            "focus-within:border-primary focus-within:ring-2 focus-within:ring-primary/30",
            error && "border-danger",
          )}
        >
          {values.map((v, i) => (
            <span
              key={`${v}-${i}`}
              className="inline-flex items-center gap-1 rounded-full bg-brand-50 px-2.5 py-0.5 text-sm text-brand-700 dark:bg-primary/15 dark:text-brand-200"
            >
              {v}
              {disabled ? null : (
                <button
                  type="button"
                  aria-label={t("builder.removeChip", { value: v })}
                  className="rounded-full p-0.5 hover:bg-brand-100 dark:hover:bg-primary/25"
                  onClick={() => onChange(values.filter((_, j) => j !== i))}
                >
                  <X className="size-3" aria-hidden="true" />
                </button>
              )}
            </span>
          ))}
          {disabled ? null : (
            <input
              {...a11y}
              value={text}
              onChange={(e) => setText(e.target.value)}
              onKeyDown={onKeyDown}
              onBlur={add}
              maxLength={LIMITS.shortAnswer}
              placeholder={values.length === 0 ? t("builder.chipsPlaceholder") : ""}
              className="min-w-32 flex-1 bg-transparent px-1 py-0.5 text-sm outline-none"
            />
          )}
        </div>
      )}
    </Field>
  );
}

/* ---------- options: single / multiple choice and ordering ---------- */

function SortableOption({
  option,
  index,
  draft,
  onChange,
  onRemove,
  readOnly,
  problem,
  canRemove,
  groupName,
}: {
  option: DraftOption;
  index: number;
  draft: QuestionDraft;
  onChange: (o: DraftOption) => void;
  onRemove: () => void;
  readOnly: boolean;
  problem: FieldError | undefined;
  canRemove: boolean;
  groupName: string;
}) {
  const { t } = useTranslation("teacher");
  const { attributes, listeners, setNodeRef, setActivatorNodeRef, transform, transition, isDragging } = useSortable({
    id: option.key,
    disabled: readOnly,
  });
  const style = { transform: CSS.Transform.toString(transform), transition };
  const label = t("builder.optionLabel", { number: index + 1 });
  const ordering = draft.type === "Ordering";
  return (
    <li
      ref={setNodeRef}
      style={style}
      className={cn(
        "flex items-start gap-2 rounded-[var(--radius-control)] border border-line bg-surface p-2",
        isDragging && "z-10 shadow-high",
        option.isCorrect && !ordering && "border-primary/60 bg-brand-50/60 dark:bg-primary/10",
      )}
    >
      {readOnly ? null : (
        <button
          ref={setActivatorNodeRef}
          type="button"
          {...attributes}
          {...listeners}
          aria-label={t("builder.dragOption", { number: index + 1 })}
          className="mt-2 cursor-grab rounded p-0.5 text-muted hover:text-fg active:cursor-grabbing"
        >
          <GripVertical className="size-4" aria-hidden="true" />
        </button>
      )}
      {ordering ? (
        <span className="mt-2 w-5 text-sm font-semibold tabular-nums text-muted">{index + 1}.</span>
      ) : (
        <input
          type={draft.type === "SingleChoice" ? "radio" : "checkbox"}
          name={groupName}
          checked={option.isCorrect}
          disabled={readOnly}
          aria-label={t("builder.markCorrect", { number: index + 1 })}
          onChange={(e) => onChange({ ...option, isCorrect: e.target.checked })}
          className="mt-3 size-4 accent-[var(--color-primary)]"
        />
      )}
      <Input
        label={label}
        hideLabel
        value={option.text}
        maxLength={LIMITS.option}
        disabled={readOnly}
        error={message(problem)}
        onChange={(e) => onChange({ ...option, text: e.target.value })}
        containerClassName="flex-1"
        placeholder={label}
      />
      {readOnly ? null : (
        <IconButton
          label={t("builder.removeOption", { number: index + 1 })}
          icon={<Trash2 className="size-4" aria-hidden="true" />}
          variant="danger"
          size="sm"
          className="mt-1"
          disabled={!canRemove}
          onClick={onRemove}
        />
      )}
    </li>
  );
}

export function OptionsEditor({ draft, onChange, problems, readOnly }: EditorProps) {
  const { t } = useTranslation("teacher");
  const groupName = useId();
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 4 } }),
    useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }),
  );
  const options = draft.options;
  const setOptions = (next: DraftOption[]) => onChange({ options: next });
  const update = (index: number, option: DraftOption) => {
    const next = options.map((o, i) =>
      i === index ? option : draft.type === "SingleChoice" && option.isCorrect ? { ...o, isCorrect: false } : o,
    );
    setOptions(next);
  };
  const onDragEnd = ({ active, over }: DragEndEvent) => {
    if (!over || active.id === over.id) return;
    const from = options.findIndex((o) => o.key === active.id);
    const to = options.findIndex((o) => o.key === over.id);
    if (from >= 0 && to >= 0) setOptions(arrayMove(options, from, to));
  };
  const listProblem = problems.find((p) => p.field === "options");
  const ordering = draft.type === "Ordering";

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-col gap-1">
        <h3 className="text-sm font-medium">{ordering ? t("builder.orderingTitle") : t("builder.optionsTitle")}</h3>
        <p className="text-xs text-muted">
          {ordering
            ? t("builder.orderingHint")
            : draft.type === "SingleChoice"
              ? t("builder.singleHint")
              : t("builder.multipleHint")}
        </p>
      </div>
      <DndContext sensors={sensors} collisionDetection={closestCenter} onDragEnd={onDragEnd}>
        <SortableContext items={options.map((o) => o.key)} strategy={verticalListSortingStrategy}>
          <ul className="flex flex-col gap-2">
            {options.map((o, i) => (
              <SortableOption
                key={o.key}
                option={o}
                index={i}
                draft={draft}
                readOnly={readOnly}
                groupName={groupName}
                problem={problemFor(problems, `options.${i}.text`)}
                canRemove={options.length > LIMITS.minOptions}
                onChange={(next) => update(i, next)}
                onRemove={() => setOptions(options.filter((_, j) => j !== i))}
              />
            ))}
          </ul>
        </SortableContext>
      </DndContext>
      {listProblem ? (
        <p role="alert" className="text-xs font-medium text-danger">
          {message(listProblem)}
        </p>
      ) : null}
      {readOnly ? null : (
        <button
          type="button"
          disabled={options.length >= LIMITS.maxOptions}
          onClick={() => setOptions([...options, { key: newKey("o"), text: "", isCorrect: false }])}
          className="inline-flex items-center justify-center gap-2 rounded-[var(--radius-control)] border border-dashed border-line-strong px-3 py-2 text-sm text-muted transition-colors hover:border-primary hover:text-primary disabled:cursor-not-allowed disabled:opacity-55"
        >
          <Plus className="size-4" aria-hidden="true" />
          {t("builder.addOption")}
        </button>
      )}
      {draft.type === "MultipleChoice" ? (
        <Switch
          checked={!draft.allOrNothing}
          onChange={(v) => onChange({ allOrNothing: !v })}
          label={t("builder.partialCredit")}
          description={t("builder.partialCreditHint")}
          disabled={readOnly}
        />
      ) : null}
      {ordering ? (
        <Switch
          checked={draft.partialOrdering}
          onChange={(v) => onChange({ partialOrdering: v })}
          label={t("builder.partialOrdering")}
          description={t("builder.partialOrderingHint")}
          disabled={readOnly}
        />
      ) : null}
    </div>
  );
}

export function TrueFalseEditor({ draft, onChange, readOnly }: EditorProps) {
  const { t } = useTranslation("teacher");
  const name = useId();
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-1 text-sm font-medium">{t("builder.correctAnswer")}</legend>
      {[true, false].map((value) => (
        <label
          key={String(value)}
          className={cn(
            "flex cursor-pointer items-center gap-3 rounded-[var(--radius-control)] border px-3 py-2.5 text-sm",
            draft.trueFalse === value ? "border-primary/60 bg-brand-50/60 dark:bg-primary/10" : "border-line",
          )}
        >
          <input
            type="radio"
            name={name}
            checked={draft.trueFalse === value}
            disabled={readOnly}
            onChange={() => onChange({ trueFalse: value })}
            className="size-4 accent-[var(--color-primary)]"
          />
          {value ? t("builder.true") : t("builder.false")}
        </label>
      ))}
    </fieldset>
  );
}

export function ShortAnswerEditor({ draft, onChange, problems, readOnly }: EditorProps) {
  const { t } = useTranslation("teacher");
  return (
    <div className="flex flex-col gap-3">
      <ChipInput
        label={t("builder.acceptedAnswers")}
        values={draft.accepted}
        onChange={(accepted) => onChange({ accepted })}
        error={message(problemFor(problems, "accepted", true))}
        disabled={readOnly}
      />
      <Switch
        checked={draft.match.caseSensitive}
        onChange={(v) => onChange({ match: { ...draft.match, caseSensitive: v } })}
        label={t("builder.caseSensitive")}
        description={t("builder.caseSensitiveHint")}
        disabled={readOnly}
      />
    </div>
  );
}

export function NumericEditor({ draft, onChange, problems, readOnly }: EditorProps) {
  const { t } = useTranslation("teacher");
  return (
    <div className="grid gap-3 sm:grid-cols-3">
      <NumberInput
        label={t("builder.numericValue")}
        value={draft.numericValue}
        onChange={(numericValue) => onChange({ numericValue })}
        decimals={6}
        required
        error={message(problemFor(problems, "numericValue"))}
        disabled={readOnly}
      />
      <NumberInput
        label={t("builder.tolerance")}
        hint={t("builder.toleranceHint")}
        value={draft.tolerance}
        onChange={(v) => onChange({ tolerance: v ?? 0 })}
        min={0}
        decimals={6}
        error={message(problemFor(problems, "tolerance"))}
        disabled={readOnly}
      />
      <Input
        label={t("builder.unit")}
        optional
        value={draft.unit}
        maxLength={LIMITS.unit}
        onChange={(e) => onChange({ unit: e.target.value })}
        error={message(problemFor(problems, "unit"))}
        disabled={readOnly}
      />
    </div>
  );
}

export function BlanksEditor({ draft, onChange, problems, readOnly }: EditorProps) {
  const { t } = useTranslation("teacher");
  return (
    <div className="flex flex-col gap-3">
      <h3 className="text-sm font-medium">{t("builder.blanksTitle")}</h3>
      {draft.blanks.length === 0 ? <p className="text-sm text-muted">{t("builder.blanksEmpty")}</p> : null}
      {draft.blanks.map((blank, i) => (
        <div key={blank.id} className="flex flex-col gap-1 sm:flex-row sm:items-start sm:gap-3">
          <span className="mt-2 inline-flex w-fit items-center rounded-full border border-primary/50 bg-brand-50 px-2.5 py-0.5 font-mono text-xs text-brand-700 dark:bg-primary/15 dark:text-brand-200">
            {t("builder.blankPill", { number: i + 1 })}
          </span>
          <div className="flex-1">
            <ChipInput
              label={t("builder.blankAccepted", { number: i + 1 })}
              values={blank.accepted}
              onChange={(accepted) =>
                onChange({ blanks: draft.blanks.map((b) => (b.id === blank.id ? { ...b, accepted } : b)) })
              }
              error={message(problemFor(problems, `blanks.${i}`, true))}
              disabled={readOnly}
            />
          </div>
        </div>
      ))}
      <Switch
        checked={draft.match.caseSensitive}
        onChange={(v) => onChange({ match: { ...draft.match, caseSensitive: v } })}
        label={t("builder.caseSensitive")}
        disabled={readOnly}
      />
    </div>
  );
}

/** Deterministic shuffle for the "students see" preview (no Math.random: stable between renders). */
export function previewShuffle<T>(items: readonly T[], seed: string): T[] {
  let h = 2166136261;
  for (const c of seed) h = Math.imul(h ^ c.charCodeAt(0), 16777619);
  const out = [...items];
  for (let i = out.length - 1; i > 0; i--) {
    h = Math.imul(h ^ (h >>> 15), 2246822507) >>> 0;
    const j = h % (i + 1);
    [out[i], out[j]] = [out[j] as T, out[i] as T];
  }
  return out;
}

export function MatchingEditor({ draft, onChange, problems, readOnly }: EditorProps) {
  const { t } = useTranslation("teacher");
  const pairs = draft.pairs;
  const setPair = (i: number, patch: Partial<{ left: string; right: string }>) =>
    onChange({ pairs: pairs.map((p, j) => (j === i ? { ...p, ...patch } : p)) });
  const nextId = () => {
    let n = pairs.length + 1;
    while (pairs.some((p) => p.id === `p${n}`)) n++;
    return `p${n}`;
  };
  const listProblem = problems.find((p) => p.field === "pairs");
  const shuffled = previewShuffle(
    pairs.map((p) => p.right),
    pairs.map((p) => p.id).join(),
  );
  return (
    <div className="flex flex-col gap-3">
      <h3 className="text-sm font-medium">{t("builder.pairsTitle")}</h3>
      <div className="flex flex-col gap-2">
        <div className="hidden grid-cols-[1fr_1fr_2.5rem] gap-2 text-xs font-medium text-muted sm:grid">
          <span>{t("builder.left")}</span>
          <span>{t("builder.right")}</span>
        </div>
        {pairs.map((p, i) => (
          <div
            key={p.id}
            className="grid grid-cols-1 gap-2 rounded-[var(--radius-control)] sm:grid-cols-[1fr_1fr_2.5rem]"
          >
            <Input
              label={t("builder.leftN", { number: i + 1 })}
              hideLabel
              placeholder={t("builder.leftN", { number: i + 1 })}
              value={p.left}
              onChange={(e) => setPair(i, { left: e.target.value })}
              error={message(problemFor(problems, `pairs.${i}.left`))}
              disabled={readOnly}
            />
            <Input
              label={t("builder.rightN", { number: i + 1 })}
              hideLabel
              placeholder={t("builder.rightN", { number: i + 1 })}
              value={p.right}
              onChange={(e) => setPair(i, { right: e.target.value })}
              error={message(problemFor(problems, `pairs.${i}.right`))}
              disabled={readOnly}
            />
            {readOnly ? null : (
              <IconButton
                label={t("builder.removePair", { number: i + 1 })}
                icon={<Trash2 className="size-4" aria-hidden="true" />}
                variant="danger"
                size="sm"
                className="mt-1"
                disabled={pairs.length <= LIMITS.minOptions}
                onClick={() => onChange({ pairs: pairs.filter((_, j) => j !== i) })}
              />
            )}
          </div>
        ))}
      </div>
      {listProblem ? (
        <p role="alert" className="text-xs font-medium text-danger">
          {message(listProblem)}
        </p>
      ) : null}
      {readOnly ? null : (
        <button
          type="button"
          disabled={pairs.length >= LIMITS.maxOptions}
          onClick={() => onChange({ pairs: [...pairs, { id: nextId(), left: "", right: "" }] })}
          className="inline-flex items-center justify-center gap-2 rounded-[var(--radius-control)] border border-dashed border-line-strong px-3 py-2 text-sm text-muted transition-colors hover:border-primary hover:text-primary disabled:cursor-not-allowed disabled:opacity-55"
        >
          <Plus className="size-4" aria-hidden="true" />
          {t("builder.addPair")}
        </button>
      )}
      <div className="rounded-[var(--radius-control)] bg-sunken p-3">
        <p className="mb-2 text-xs font-medium text-muted">{t("builder.matchingPreview")}</p>
        <ul className="flex flex-wrap gap-1.5">
          {shuffled.map((right, i) => (
            <li key={`${right}-${i}`} className="rounded-full border border-line bg-surface px-2.5 py-0.5 text-sm">
              {right || "…"}
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}

export function EssayEditor({ draft, onChange, problems, readOnly }: EditorProps) {
  const { t } = useTranslation("teacher");
  return (
    <div className="flex flex-col gap-3">
      <div className="max-w-xs">
        <NumberInput
          label={t("builder.maxWords")}
          value={draft.maxWords}
          onChange={(v) => onChange({ maxWords: v ?? 0 })}
          min={LIMITS.minWords}
          max={LIMITS.maxWords}
          step={50}
          error={message(problemFor(problems, "maxWords"))}
          disabled={readOnly}
        />
      </div>
      <Textarea
        label={t("builder.rubric")}
        hint={t("builder.rubricHint")}
        optional
        rows={4}
        maxLength={LIMITS.explanation}
        value={draft.rubric}
        onChange={(e) => onChange({ rubric: e.target.value })}
        disabled={readOnly}
      />
    </div>
  );
}
