import { ArrowDown, ArrowUp } from "lucide-react";
import { useLayoutEffect, useMemo, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { useTranslation } from "react-i18next";

import { RichText } from "@/components/editor/RichTextEditor";
import { Checkbox, Radio } from "@/components/ui/Choice";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { cn } from "@/lib/cn";
import { sanitizeRichText } from "@/lib/sanitize";

/**
 * Student-facing rendering of one question (shared by the teacher preview and the exam page, prompt 06).
 * It knows nothing about correct answers: the caller passes display data and receives the answer.
 */

export type ViewType =
  | "SingleChoice"
  | "MultipleChoice"
  | "TrueFalse"
  | "ShortAnswer"
  | "Numeric"
  | "FillInTheBlanks"
  | "Matching"
  | "Ordering"
  | "Essay"
  | "Calculated";

export type ViewItem = { id: string; text: string };

export type ViewQuestion = {
  id: string;
  type: ViewType;
  text: string;
  points: number;
  imageUrl: string | null;
  imageAlt: string | null;
  /** Choice/ordering options in display order. */
  options: ViewItem[];
  /** Matching: left items and the (already shuffled) right items. */
  lefts?: ViewItem[];
  rights?: ViewItem[];
  unit?: string | null;
  maxWords?: number | null;
};

export type ViewAnswer =
  | { kind: "options"; ids: string[] }
  | { kind: "text"; value: string }
  | { kind: "number"; value: number | null }
  | { kind: "blanks"; values: Record<string, string> }
  | { kind: "pairs"; values: Record<string, string> };

type Props = {
  question: ViewQuestion;
  number: number;
  answer: ViewAnswer | null;
  onAnswer: (answer: ViewAnswer) => void;
  disabled?: boolean | undefined;
};

export function wordCount(text: string): number {
  return text.trim() ? text.trim().split(/\s+/).length : 0;
}

export function QuestionView({ question, number, answer, onAnswer, disabled }: Props) {
  const { t } = useTranslation("exam");
  const headingId = `q-${question.id}-title`;
  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <header className="flex items-baseline justify-between gap-4">
        <h2 id={headingId} className="text-sm font-semibold text-muted">
          {t("question.number", { number })}
        </h2>
        <span className="text-sm tabular-nums text-muted">{t("question.points", { count: question.points })}</span>
      </header>
      {question.type === "FillInTheBlanks" ? (
        <BlanksText question={question} answer={answer} onAnswer={onAnswer} disabled={disabled} />
      ) : (
        <RichText html={question.text} className="text-base leading-relaxed text-fg" />
      )}
      {question.imageUrl ? (
        <img
          src={question.imageUrl}
          alt={question.imageAlt ?? ""}
          className="max-h-96 w-auto max-w-full self-start rounded-[var(--radius-card)] border border-line"
        />
      ) : null}
      <AnswerArea question={question} answer={answer} onAnswer={onAnswer} disabled={disabled} />
    </section>
  );
}

function AnswerArea({ question, answer, onAnswer, disabled }: Omit<Props, "number">) {
  const { t } = useTranslation("exam");
  const ids = answer?.kind === "options" ? answer.ids : [];
  const group = `answer-${question.id}`;

  switch (question.type) {
    case "SingleChoice":
    case "TrueFalse": {
      const items =
        question.type === "TrueFalse"
          ? [
              { id: "true", text: t("question.true") },
              { id: "false", text: t("question.false") },
            ]
          : question.options;
      return (
        <fieldset className="flex flex-col gap-2" disabled={disabled}>
          <legend className="sr-only">{t("question.chooseOne")}</legend>
          {items.map((o) => (
            <OptionCard key={o.id} selected={ids.includes(o.id)}>
              <Radio
                name={group}
                checked={ids.includes(o.id)}
                onChange={() => onAnswer({ kind: "options", ids: [o.id] })}
                label={question.type === "TrueFalse" ? o.text : <OptionText html={o.text} />}
              />
            </OptionCard>
          ))}
        </fieldset>
      );
    }
    case "MultipleChoice":
      return (
        <fieldset className="flex flex-col gap-2" disabled={disabled}>
          <legend className="text-sm text-muted">{t("question.chooseMany")}</legend>
          {question.options.map((o) => (
            <OptionCard key={o.id} selected={ids.includes(o.id)}>
              <Checkbox
                checked={ids.includes(o.id)}
                onChange={(e) =>
                  onAnswer({ kind: "options", ids: e.target.checked ? [...ids, o.id] : ids.filter((x) => x !== o.id) })
                }
                label={<OptionText html={o.text} />}
              />
            </OptionCard>
          ))}
        </fieldset>
      );
    case "Ordering":
      return <OrderingAnswer question={question} answer={answer} onAnswer={onAnswer} disabled={disabled} />;
    case "ShortAnswer":
      return (
        <Input
          label={t("question.yourAnswer")}
          value={answer?.kind === "text" ? answer.value : ""}
          onChange={(e) => onAnswer({ kind: "text", value: e.target.value })}
          maxLength={200}
          autoComplete="off"
          spellCheck={false}
          disabled={disabled}
        />
      );
    case "Numeric":
    case "Calculated":
      return (
        <div className="max-w-xs">
          <NumberInput
            label={t("question.yourAnswer")}
            value={answer?.kind === "number" ? answer.value : null}
            onChange={(value) => onAnswer({ kind: "number", value })}
            decimals={6}
            {...(question.unit ? { unit: question.unit } : {})}
            {...(disabled ? { disabled } : {})}
          />
        </div>
      );
    case "Matching":
      return <MatchingAnswer question={question} answer={answer} onAnswer={onAnswer} disabled={disabled} />;
    case "Essay": {
      const value = answer?.kind === "text" ? answer.value : "";
      const words = wordCount(value);
      const max = question.maxWords ?? null;
      return (
        <div className="flex flex-col gap-1">
          <Textarea
            label={t("question.yourAnswer")}
            rows={10}
            value={value}
            onChange={(e) => onAnswer({ kind: "text", value: e.target.value })}
            disabled={disabled}
          />
          <p
            className={cn(
              "text-xs tabular-nums",
              max !== null && words > max ? "font-medium text-danger" : "text-muted",
            )}
            aria-live="polite"
          >
            {max !== null ? t("question.wordsOf", { count: words, max }) : t("question.words", { count: words })}
          </p>
        </div>
      );
    }
    default:
      return null;
  }
}

function OptionCard({ selected, children }: { selected: boolean; children: React.ReactNode }) {
  return (
    <div
      className={cn(
        "rounded-[var(--radius-control)] border px-3 py-2.5 transition-colors duration-[var(--duration-fast-min)]",
        selected ? "border-primary bg-brand-50 dark:bg-primary/10" : "border-line hover:border-line-strong",
      )}
    >
      {children}
    </div>
  );
}

function OptionText({ html }: { html: string }) {
  return <RichText html={html} className="inline [&_p]:inline" />;
}

function OrderingAnswer({ question, answer, onAnswer, disabled }: Omit<Props, "number">) {
  const { t } = useTranslation("exam");
  const order =
    answer?.kind === "options" && answer.ids.length === question.options.length
      ? answer.ids
      : question.options.map((o) => o.id);
  const byId = new Map(question.options.map((o) => [o.id, o]));
  const move = (index: number, delta: number) => {
    const next = [...order];
    const [item] = next.splice(index, 1);
    if (!item) return;
    next.splice(index + delta, 0, item);
    onAnswer({ kind: "options", ids: next });
  };
  return (
    <div className="flex flex-col gap-2">
      <p className="text-sm text-muted">{t("question.orderHint")}</p>
      <ol className="flex flex-col gap-2">
        {order.map((id, index) => (
          <li key={id} className="flex items-center gap-3 rounded-[var(--radius-control)] border border-line px-3 py-2">
            <span className="w-6 text-sm font-semibold tabular-nums text-muted">{index + 1}.</span>
            <OptionText html={byId.get(id)?.text ?? ""} />
            <span className="ml-auto flex gap-1">
              <IconButton
                size="sm"
                label={t("question.moveUp")}
                icon={<ArrowUp className="size-4" aria-hidden="true" />}
                disabled={disabled || index === 0}
                onClick={() => move(index, -1)}
              />
              <IconButton
                size="sm"
                label={t("question.moveDown")}
                icon={<ArrowDown className="size-4" aria-hidden="true" />}
                disabled={disabled || index === order.length - 1}
                onClick={() => move(index, 1)}
              />
            </span>
          </li>
        ))}
      </ol>
    </div>
  );
}

function MatchingAnswer({ question, answer, onAnswer, disabled }: Omit<Props, "number">) {
  const { t } = useTranslation("exam");
  const values = answer?.kind === "pairs" ? answer.values : {};
  const rights = question.rights ?? [];
  const options = [{ value: "", label: t("question.choose") }, ...rights.map((r) => ({ value: r.id, label: r.text }))];
  return (
    <div className="flex flex-col gap-3">
      {(question.lefts ?? []).map((left) => (
        <div key={left.id} className="grid items-center gap-2 sm:grid-cols-[1fr_minmax(12rem,1fr)]">
          <span className="text-sm text-fg">{left.text}</span>
          <Select
            label={t("question.matchFor", { item: left.text })}
            hideLabel
            value={values[left.id] ?? ""}
            options={options}
            onChange={(e) => onAnswer({ kind: "pairs", values: { ...values, [left.id]: e.target.value } })}
            disabled={disabled}
          />
        </div>
      ))}
    </div>
  );
}

/**
 * The question text with an input in place of every `[[id]]` token. The sanitised HTML is parsed once,
 * tokens become empty spans, and React portals the inputs into them (no HTML string concatenation).
 */
function BlanksText({ question, answer, onAnswer, disabled }: Omit<Props, "number">) {
  const { t } = useTranslation("exam");
  const ref = useRef<HTMLDivElement>(null);
  const [slots, setSlots] = useState<{ id: string; el: HTMLElement }[]>([]);
  const values = answer?.kind === "blanks" ? answer.values : {};

  const html = useMemo(() => sanitizeRichText(question.text), [question.text]);

  useLayoutEffect(() => {
    const root = ref.current;
    if (!root) return;
    const doc = new DOMParser().parseFromString(`<body>${html}</body>`, "text/html");
    const walker = doc.createTreeWalker(doc.body, NodeFilter.SHOW_TEXT);
    const texts: Text[] = [];
    while (walker.nextNode()) texts.push(walker.currentNode as Text);
    for (const node of texts) {
      const parts = (node.nodeValue ?? "").split(/\[\[([A-Za-z0-9_-]{1,20})\]\]/);
      if (parts.length === 1) continue;
      const fragment = doc.createDocumentFragment();
      parts.forEach((part, i) => {
        if (i % 2 === 0) {
          if (part) fragment.append(doc.createTextNode(part));
        } else {
          const span = doc.createElement("span");
          span.setAttribute("data-blank", part);
          fragment.append(span);
        }
      });
      node.replaceWith(fragment);
    }
    root.replaceChildren(...[...doc.body.childNodes].map((n) => document.importNode(n, true)));
    setSlots([...root.querySelectorAll<HTMLElement>("[data-blank]")].map((el) => ({ id: el.dataset.blank ?? "", el })));
  }, [html]);

  return (
    <>
      <div ref={ref} className="rich-text text-base leading-loose text-fg" />
      {slots.map(({ id, el }, index) =>
        createPortal(
          <input
            aria-label={t("question.blank", { number: index + 1 })}
            className="mx-1 inline-block w-36 rounded-[var(--radius-control)] border border-line-strong bg-surface px-2 py-0.5 text-sm focus-visible:border-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/30"
            value={values[id] ?? ""}
            maxLength={200}
            autoComplete="off"
            spellCheck={false}
            disabled={disabled}
            onChange={(e) => onAnswer({ kind: "blanks", values: { ...values, [id]: e.target.value } })}
          />,
          el,
          `${id}-${index}`,
        ),
      )}
    </>
  );
}
