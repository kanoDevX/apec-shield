import type { QuestionAnswer } from "@/features/exam/api";
import { i18n } from "@/lib/i18n";
import { richTextToPlain } from "@/lib/sanitize";

/** Answer key as the review DTO sends it (student-side copy: the student chunk never imports teacher code). */
export type ReviewKey =
  | { type: "choice" }
  | { type: "trueFalse"; value: boolean }
  | { type: "shortAnswer"; accepted: string[] }
  | { type: "numeric"; value: number; tolerance: number; unit: string | null }
  | { type: "fillInTheBlanks"; blanks: { id: string; accepted: string[] }[] }
  | { type: "matching"; pairs: { id: string; left: string; right: string }[] }
  | { type: "essay" }
  | { type: "calculated" };

export type ReviewOption = { id: string; text: string; isCorrect: boolean };

type ReviewLike = {
  type: string;
  options: ReviewOption[];
  correctAnswer: ReviewKey | null;
  correctValue?: string | null;
};

const tr = (key: string): string => i18n.t(key as never) as unknown as string;

/** The student's own answer as plain text. */
export function yourAnswerText(q: ReviewLike, answer: QuestionAnswer | null): string {
  if (!answer) return tr("student:result.noAnswer");
  const option = (id: string) => {
    const o = q.options.find((x) => x.id === id);
    return o ? richTextToPlain(o.text) : "?";
  };
  switch (answer.type) {
    case "singleChoice":
      return option(answer.optionId);
    case "multipleChoice":
      return answer.optionIds.map(option).join("; ");
    case "ordering":
      return answer.optionIds.map(option).join(" → ");
    case "trueFalse":
      return answer.value ? tr("exam:question.true") : tr("exam:question.false");
    case "shortAnswer":
    case "essay":
      return answer.text;
    case "numeric":
      return String(answer.value);
    case "calculated":
      return answer.value;
    case "fillInTheBlanks":
      return Object.entries(answer.blanks)
        .map(([id, v]) => `[${id}] ${v}`)
        .join("; ");
    case "matching": {
      const pairs = q.correctAnswer?.type === "matching" ? q.correctAnswer.pairs : [];
      const label = (id: string, side: "left" | "right") => pairs.find((p) => p.id === id)?.[side] ?? id;
      return Object.entries(answer.pairs)
        .map(([l, r]) => `${label(l, "left")} → ${label(r, "right")}`)
        .join("; ");
    }
    default:
      return "";
  }
}

/** The correct answer as plain text, or null when the review does not reveal one (essays). */
export function correctAnswerText(q: ReviewLike): string | null {
  if (q.type === "SingleChoice" || q.type === "MultipleChoice") {
    return (
      q.options
        .filter((o) => o.isCorrect)
        .map((o) => richTextToPlain(o.text))
        .join("; ") || null
    );
  }
  if (q.type === "Ordering") return q.options.map((o) => richTextToPlain(o.text)).join(" → ") || null;
  if (q.type === "Calculated") return q.correctValue ?? null;
  const key = q.correctAnswer;
  if (!key) return null;
  switch (key.type) {
    case "trueFalse":
      return key.value ? tr("exam:question.true") : tr("exam:question.false");
    case "shortAnswer":
      return key.accepted.join(" / ");
    case "numeric":
      return `${key.value}${key.tolerance ? ` ± ${key.tolerance}` : ""}${key.unit ? ` ${key.unit}` : ""}`;
    case "fillInTheBlanks":
      return key.blanks.map((b) => `[${b.id}] ${b.accepted.join(" / ")}`).join("; ");
    case "matching":
      return key.pairs.map((p) => `${p.left} → ${p.right}`).join("; ");
    default:
      return null;
  }
}
