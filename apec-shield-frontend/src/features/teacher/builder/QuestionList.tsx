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
import { GripVertical, Plus } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";
import { useFlipList } from "@/lib/motion/useFlipList";
import { richTextToPlain } from "@/lib/sanitize";

import { type Question, QUESTION_TYPES, type QuestionType } from "../api";
import { QuestionTypeIcon } from "./QuestionTypeIcon";

function Row({
  question,
  number,
  selected,
  invalid,
  readOnly,
  onSelect,
}: {
  question: Question;
  number: number;
  selected: boolean;
  invalid: boolean;
  readOnly: boolean;
  onSelect: () => void;
}) {
  const { t } = useTranslation("teacher");
  const { attributes, listeners, setNodeRef, setActivatorNodeRef, transform, transition, isDragging } = useSortable({
    id: question.id,
    disabled: readOnly,
  });
  const title = richTextToPlain(question.text) || t("builder.untitled");
  return (
    <li
      ref={setNodeRef}
      data-flip-id={question.id}
      style={{ transform: CSS.Transform.toString(transform), transition }}
      className={cn("relative", isDragging && "z-10")}
    >
      <div
        className={cn(
          "group flex items-center gap-1 rounded-[var(--radius-control)] border text-left transition-colors duration-[var(--duration-fast-min)]",
          selected ? "border-primary/60 bg-brand-50 dark:bg-primary/10" : "border-transparent hover:bg-sunken",
          isDragging && "bg-surface shadow-high",
        )}
      >
        {readOnly ? (
          <span className="w-1" />
        ) : (
          <button
            ref={setActivatorNodeRef}
            type="button"
            {...attributes}
            {...listeners}
            aria-label={t("builder.dragQuestion", { number })}
            className="cursor-grab self-stretch rounded px-1 text-muted opacity-60 hover:opacity-100 active:cursor-grabbing"
          >
            <GripVertical className="size-4" aria-hidden="true" />
          </button>
        )}
        <button
          type="button"
          onClick={onSelect}
          aria-current={selected ? "true" : undefined}
          className="flex min-w-0 flex-1 items-center gap-2 py-2 pr-2 text-left"
        >
          <span className="w-6 shrink-0 text-xs font-semibold tabular-nums text-muted">{number}</span>
          <QuestionTypeIcon type={question.type} className="size-4 shrink-0 text-primary" />
          <span className="min-w-0 flex-1 truncate text-sm">{title}</span>
          <span className="shrink-0 text-xs tabular-nums text-muted">
            {t("builder.pointsShort", { count: question.points })}
          </span>
          {invalid ? (
            <span
              className="size-2 shrink-0 rounded-full bg-warning"
              role="img"
              aria-label={t("builder.needsAttention")}
            />
          ) : null}
        </button>
      </div>
    </li>
  );
}

type Props = {
  questions: Question[];
  selectedId: string | null;
  invalidIds: ReadonlySet<string>;
  readOnly: boolean;
  onSelect: (id: string) => void;
  onReorder: (ids: string[]) => void;
  onAdd: (type: QuestionType) => void;
};

/** Left column: numbered questions; drag or keyboard (Space, arrows, Space) to reorder. */
export function QuestionList({ questions, selectedId, invalidIds, readOnly, onSelect, onReorder, onAdd }: Props) {
  const { t } = useTranslation("teacher");
  const listRef = useRef<HTMLOListElement>(null);
  const { capture } = useFlipList(listRef, "[data-flip-id]", [questions.map((q) => q.id).join()]);
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 4 } }),
    useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }),
  );

  const onDragEnd = ({ active, over }: DragEndEvent) => {
    if (!over || active.id === over.id) return;
    const from = questions.findIndex((q) => q.id === active.id);
    const to = questions.findIndex((q) => q.id === over.id);
    if (from < 0 || to < 0) return;
    capture();
    onReorder(arrayMove(questions, from, to).map((q) => q.id));
  };

  return (
    <nav aria-label={t("builder.questionsNav")} className="flex flex-col gap-3">
      <div className="flex items-center justify-between">
        <h2 className="text-sm font-semibold">{t("builder.questions", { count: questions.length })}</h2>
      </div>
      <DndContext
        sensors={sensors}
        collisionDetection={closestCenter}
        onDragEnd={onDragEnd}
        accessibility={{
          screenReaderInstructions: { draggable: t("builder.dragInstructions") },
        }}
      >
        <SortableContext items={questions.map((q) => q.id)} strategy={verticalListSortingStrategy}>
          <ol ref={listRef} className="flex flex-col gap-0.5">
            {questions.map((q, i) => (
              <Row
                key={q.id}
                question={q}
                number={i + 1}
                selected={q.id === selectedId}
                invalid={invalidIds.has(q.id)}
                readOnly={readOnly}
                onSelect={() => onSelect(q.id)}
              />
            ))}
          </ol>
        </SortableContext>
      </DndContext>
      {readOnly ? null : <AddQuestionMenu onAdd={onAdd} />}
    </nav>
  );
}

/** "Add question" dropdown: grows from its button, disappears instantly. */
export function AddQuestionMenu({ onAdd, label }: { onAdd: (type: QuestionType) => void; label?: string }) {
  const { t } = useTranslation("teacher");
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const items = useRef<(HTMLButtonElement | null)[]>([]);

  useEffect(() => {
    if (!open) return;
    items.current[0]?.focus();
    const onDown = (e: PointerEvent) => {
      if (!root.current?.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener("pointerdown", onDown);
    return () => document.removeEventListener("pointerdown", onDown);
  }, [open]);

  const onKeyDown = (e: React.KeyboardEvent) => {
    const index = items.current.findIndex((el) => el === document.activeElement);
    if (e.key === "Escape") {
      setOpen(false);
      root.current?.querySelector<HTMLButtonElement>("[data-menu-button]")?.focus();
    } else if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      const delta = e.key === "ArrowDown" ? 1 : -1;
      items.current[(index + delta + QUESTION_TYPES.length) % QUESTION_TYPES.length]?.focus();
    }
  };

  return (
    <div ref={root} className="relative">
      <button
        type="button"
        data-menu-button
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((v) => !v)}
        className="inline-flex w-full items-center justify-center gap-2 rounded-[var(--radius-control)] border border-dashed border-line-strong px-3 py-2 text-sm font-medium text-muted transition-colors hover:border-primary hover:text-primary"
      >
        <Plus className="size-4" aria-hidden="true" />
        {label ?? t("builder.addQuestion")}
      </button>
      {open ? (
        <div
          role="menu"
          aria-label={t("builder.addQuestion")}
          tabIndex={-1}
          onKeyDown={onKeyDown}
          className="absolute left-0 z-30 mt-1 w-80 origin-top-left animate-[menu-in_var(--duration-fast)_var(--ease-entrance)] rounded-[var(--radius-card)] border border-line bg-surface p-1 shadow-high"
        >
          {QUESTION_TYPES.map((type, i) => (
            <button
              key={type}
              ref={(el) => {
                items.current[i] = el;
              }}
              type="button"
              role="menuitem"
              onClick={() => {
                setOpen(false);
                onAdd(type);
              }}
              className="flex w-full items-start gap-3 rounded-[var(--radius-control)] px-3 py-2 text-left hover:bg-sunken focus-visible:bg-sunken focus-visible:outline-none"
            >
              <QuestionTypeIcon type={type} className="mt-0.5 size-4 shrink-0 text-primary" />
              <span className="flex flex-col">
                <span className="text-sm font-medium text-fg">{t(`types.${type}.name`)}</span>
                <span className="text-xs text-muted">{t(`types.${type}.description`)}</span>
              </span>
            </button>
          ))}
        </div>
      ) : null}
    </div>
  );
}
