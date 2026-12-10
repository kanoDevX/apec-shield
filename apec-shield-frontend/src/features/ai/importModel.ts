import { escapeHtml, richTextToPlain, sanitizeRichText } from "@/lib/sanitize";

import {
  type AnswerKey,
  type Question,
  EDITABLE_TYPES,
  type QuestionType,
  type SaveQuestionRequest,
} from "../teacher/api";
import { fromQuestion, type QuestionDraft, toRequest, validateDraft } from "../teacher/builder/questionModel";
import type { AnswerSource, DraftQuestion } from "./api";

export type Confidence = "High" | "Medium" | "Low";

/** High ≥ 0.85, Low < 0.6 (ТЗ 05). */
export function confidenceLevel(value: number): Confidence {
  if (value >= 0.85) return "High";
  if (value < 0.6) return "Low";
  return "Medium";
}

/** One AI draft on the review screen. */
export type ReviewItem = {
  key: string;
  draft: QuestionDraft;
  include: boolean;
  confidence: number;
  answerSource: AnswerSource;
  /** The teacher ticked "I checked this answer" (needed for AI-suggested answers). */
  checked: boolean;
  /** Missing answers become resolved once the teacher marks / enters one. */
  touchedAnswer: boolean;
  warnings: string[];
  sourcePage: number | null;
  sourceQuote: string | null;
  bloomLevel: string | null;
};

const DEFAULT_MATCH = { caseSensitive: false, ignoreDiacritics: false, ignorePunctuation: false, treatYoAsYe: true };

/** AI text is untrusted: plain text is escaped into paragraphs, markup goes through the allow-list. */
export function safeQuestionHtml(text: string): string {
  const trimmed = text.trim();
  if (!trimmed) return "";
  if (/<[a-z/][^>]*>/i.test(trimmed)) return sanitizeRichText(trimmed);
  return trimmed
    .split(/\n{2,}|\r\n\r\n/)
    .map((p) => `<p>${escapeHtml(p).replace(/\r?\n/g, "<br>")}</p>`)
    .join("");
}

function normaliseKey(key: AnswerKey | null | undefined): AnswerKey | null {
  if (!key) return null;
  if (key.type === "shortAnswer" || key.type === "fillInTheBlanks") return { ...DEFAULT_MATCH, ...key } as AnswerKey;
  if (key.type === "numeric") return { ...key, unit: key.unit ?? null };
  if (key.type === "essay") return { ...key, rubric: key.rubric ?? null };
  return key;
}

export function toReviewItem(q: DraftQuestion, index: number): ReviewItem {
  const type: QuestionType = (EDITABLE_TYPES as readonly string[]).includes(q.type) ? q.type : "SingleChoice";
  const asQuestion: Question = {
    id: `draft-${index}`,
    type,
    text: safeQuestionHtml(q.text),
    points: q.points,
    difficulty: q.difficulty,
    orderIndex: index,
    // Options are plain text in the editor: decode any markup, never render it.
    options: (q.options ?? []).map((o, i) => ({
      id: `draft-${index}-o${i}`,
      text: escapeHtml(richTextToPlain(o.text)),
      isCorrect: o.isCorrect,
      orderIndex: i,
    })),
    answerKey: normaliseKey(q.answerKey),
    explanation: q.explanation ? richTextToPlain(q.explanation) : null,
    imageFileId: null,
    imageAltText: null,
    source: "AiImport",
    aiConfidence: q.confidence,
    rowVersion: "",
    bankQuestionId: null,
    bankVersionNo: null,
    timeLimitSeconds: null,
  };
  return {
    key: `${q.clientRef}-${index}`,
    draft: fromQuestion(asQuestion),
    include: confidenceLevel(q.confidence) !== "Low",
    confidence: q.confidence,
    answerSource: q.answerSource,
    checked: false,
    touchedAnswer: false,
    warnings: q.warnings ?? [],
    sourcePage: q.sourcePage ?? null,
    sourceQuote: q.sourceQuote ? richTextToPlain(q.sourceQuote) : null,
    bloomLevel: q.bloomLevel ?? null,
  };
}

/** Why one included item blocks the insert, or `null`. */
export function blockingReason(item: ReviewItem): "missing" | "unchecked" | "invalid" | null {
  if (!item.include) return null;
  if (item.answerSource === "Missing" && !item.touchedAnswer) return "missing";
  if (item.answerSource === "AiSuggested" && !item.checked) return "unchecked";
  if (validateDraft(item.draft).length > 0) return "invalid";
  return null;
}

export function insertRequests(items: readonly ReviewItem[]): SaveQuestionRequest[] {
  return items.filter((i) => i.include).map((i) => toRequest(i.draft));
}

/** Server field `questions[3].options[1].text` → index 3 and the field inside the question. */
export function splitBulkField(field: string): { index: number; field: string } | null {
  const m = /^questions\[(\d+)\]\.?(.*)$/i.exec(field);
  if (!m) return null;
  const inner = m[2] ?? "";
  return { index: Number(m[1]), field: inner ? inner.charAt(0).toLowerCase() + inner.slice(1) : "" };
}
