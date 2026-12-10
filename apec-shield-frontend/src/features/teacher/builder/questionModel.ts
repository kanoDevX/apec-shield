import { z } from "zod";

import type { FieldError } from "@/lib/api";
import { escapeHtml, richTextToPlain } from "@/lib/sanitize";

import { defaultDefinition, toDefinition, toKey, variableProblems } from "./calculatedModel";

import type {
  AnswerKey,
  BlankKey,
  Difficulty,
  MatchingPair,
  Question,
  QuestionType,
  SaveQuestionRequest,
  TextMatchOptions,
} from "../api";

/* Editor state for one question. Option rows carry a local `key` so React keeps focus while they move. */

export type DraftOption = { key: string; text: string; isCorrect: boolean };

export type QuestionDraft = {
  type: QuestionType;
  text: string;
  points: number;
  difficulty: Difficulty;
  explanation: string;
  imageFileId: string | null;
  imageAltText: string;
  timeLimitSeconds: number | null;
  options: DraftOption[];
  /** MultipleChoice: `false` = partial credit. Ordering: partial ordering credit lives in `partialOrdering`. */
  allOrNothing: boolean;
  partialOrdering: boolean;
  trueFalse: boolean;
  accepted: string[];
  match: TextMatchOptions;
  numericValue: number | null;
  tolerance: number;
  unit: string;
  blanks: BlankKey[];
  pairs: MatchingPair[];
  maxWords: number;
  rubric: string;
  /** Answer keys edited as a whole (Calculated: see calculatedModel.ts). */
  rawKey: AnswerKey | null;
};

export const LIMITS = {
  text: 20_000,
  explanation: 4000,
  option: 1000,
  minOptions: 2,
  maxOptions: 10,
  accepted: 20,
  shortAnswer: 200,
  unit: 20,
  altMin: 5,
  altMax: 250,
  minWords: 10,
  maxWords: 2000,
} as const;

let counter = 0;
export const newKey = (prefix = "k") => `${prefix}${Date.now().toString(36)}${(counter++).toString(36)}`;

const DEFAULT_MATCH: TextMatchOptions = {
  caseSensitive: false,
  ignoreDiacritics: false,
  ignorePunctuation: false,
  treatYoAsYe: true,
};

export function usesOptions(type: QuestionType) {
  return type === "SingleChoice" || type === "MultipleChoice" || type === "Ordering";
}

/** The API leaves out null fields: every nullable one is normalised so the draft validates (no "format not valid"). */
export function fromQuestion(q: Question): QuestionDraft {
  const key = q.answerKey;
  const draft: QuestionDraft = {
    type: q.type,
    text: q.text,
    points: q.points,
    difficulty: q.difficulty,
    explanation: q.explanation ?? "",
    imageFileId: q.imageFileId ?? null,
    imageAltText: q.imageAltText ?? "",
    timeLimitSeconds: q.timeLimitSeconds ?? null,
    options: [...q.options]
      .sort((a, b) => a.orderIndex - b.orderIndex)
      // Options are edited as plain text (stored HTML is decoded here and escaped again on save).
      .map((o) => ({ key: o.id, text: richTextToPlain(o.text), isCorrect: o.isCorrect })),
    allOrNothing: false,
    partialOrdering: false,
    trueFalse: true,
    accepted: [],
    match: DEFAULT_MATCH,
    numericValue: null,
    tolerance: 0,
    unit: "",
    blanks: [],
    pairs: [],
    maxWords: 300,
    rubric: "",
    rawKey: null,
  };
  switch (key?.type) {
    case "choice":
      draft.allOrNothing = key.allOrNothing;
      draft.partialOrdering = key.partialOrdering;
      break;
    case "trueFalse":
      draft.trueFalse = key.value;
      break;
    case "shortAnswer":
      draft.accepted = [...key.accepted];
      draft.match = pickMatch(key);
      break;
    case "numeric":
      draft.numericValue = key.value;
      draft.tolerance = key.tolerance;
      draft.unit = key.unit ?? "";
      break;
    case "fillInTheBlanks":
      draft.blanks = key.blanks.map((b) => ({ id: b.id, accepted: [...b.accepted] }));
      draft.match = pickMatch(key);
      break;
    case "matching":
      draft.pairs = key.pairs.map((p) => ({ ...p }));
      break;
    case "essay":
      draft.maxWords = key.maxWords;
      draft.rubric = key.rubric ?? "";
      break;
    default:
      draft.rawKey = key;
  }
  return draft;
}

function pickMatch(k: TextMatchOptions): TextMatchOptions {
  return {
    caseSensitive: k.caseSensitive,
    ignoreDiacritics: k.ignoreDiacritics,
    ignorePunctuation: k.ignorePunctuation,
    treatYoAsYe: k.treatYoAsYe,
  };
}

export function toRequest(d: QuestionDraft, rowVersion?: string): SaveQuestionRequest {
  const options = usesOptions(d.type)
    ? d.options.map((o) => ({
        text: escapeHtml(o.text.trim()),
        isCorrect: d.type === "Ordering" ? false : o.isCorrect,
      }))
    : null;
  return {
    type: d.type,
    text: d.text,
    points: d.points,
    difficulty: d.difficulty,
    options,
    answerKey: keyFor(d),
    explanation: d.explanation.trim() ? d.explanation : null,
    imageFileId: d.imageFileId,
    imageAltText: d.imageFileId ? d.imageAltText.trim() : null,
    timeLimitSeconds: d.timeLimitSeconds,
    ...(rowVersion ? { rowVersion } : {}),
  };
}

function keyFor(d: QuestionDraft): AnswerKey | null {
  switch (d.type) {
    case "SingleChoice":
    case "MultipleChoice":
    case "Ordering":
      return {
        type: "choice",
        allOrNothing: d.type === "MultipleChoice" ? d.allOrNothing : false,
        partialOrdering: d.partialOrdering,
      };
    case "TrueFalse":
      return { type: "trueFalse", value: d.trueFalse };
    case "ShortAnswer":
      return { type: "shortAnswer", accepted: d.accepted.map((a) => a.trim()), ...d.match };
    case "Numeric":
      return { type: "numeric", value: d.numericValue ?? 0, tolerance: d.tolerance, unit: d.unit.trim() || null };
    case "FillInTheBlanks":
      return {
        type: "fillInTheBlanks",
        blanks: d.blanks.map((b) => ({ id: b.id, accepted: b.accepted.map((a) => a.trim()) })),
        ...d.match,
      };
    case "Matching":
      return {
        type: "matching",
        pairs: d.pairs.map((p) => ({ id: p.id, left: p.left.trim(), right: p.right.trim() })),
      };
    case "Essay":
      return { type: "essay", maxWords: d.maxWords, rubric: d.rubric.trim() || null };
    default:
      return d.rawKey;
  }
}

/** Localised starter content, so a freshly added question is already valid and autosaves. */
export type StarterTexts = {
  question: string;
  option: (n: number) => string;
  answer: string;
  blankSentence: string;
  left: (n: number) => string;
  right: (n: number) => string;
  trueLabel: string;
};

export function starterDraft(type: QuestionType, s: StarterTexts): QuestionDraft {
  const base: QuestionDraft = {
    ...fromQuestion({
      id: "",
      type,
      text: `<p>${s.question}</p>`,
      points: 1,
      difficulty: "Medium",
      orderIndex: 0,
      options: [],
      answerKey: null,
      explanation: null,
      imageFileId: null,
      imageAltText: null,
      source: "Manual",
      aiConfidence: null,
      rowVersion: "",
      bankQuestionId: null,
      bankVersionNo: null,
      timeLimitSeconds: null,
    }),
  };
  switch (type) {
    case "SingleChoice":
    case "MultipleChoice":
    case "Ordering":
      base.options = [1, 2, 3].map((n) => ({
        key: newKey("o"),
        text: s.option(n),
        isCorrect: type !== "Ordering" && n === 1,
      }));
      break;
    case "ShortAnswer":
      base.accepted = [s.answer];
      break;
    case "Numeric":
      base.numericValue = 0;
      break;
    case "FillInTheBlanks":
      base.text = `<p>${s.blankSentence} [[b1]]</p>`;
      base.blanks = [{ id: "b1", accepted: [s.answer] }];
      break;
    case "Matching":
      base.pairs = [1, 2].map((n) => ({ id: `p${n}`, left: s.left(n), right: s.right(n) }));
      break;
    case "Essay":
      base.points = 5;
      break;
    case "Calculated":
      base.text = `<p>${s.question} {a} + {b}</p>`;
      base.rawKey = toKey(defaultDefinition());
      break;
    default:
      break;
  }
  return base;
}

/** Changes the type of a draft, keeping the text, points and as much of the answer as makes sense. */
export function changeType(d: QuestionDraft, type: QuestionType, s: StarterTexts): QuestionDraft {
  const fresh = starterDraft(type, s);
  const next: QuestionDraft = {
    ...fresh,
    text: type === "FillInTheBlanks" && !/\[\[[A-Za-z0-9_-]+\]\]/.test(d.text) ? fresh.text : d.text,
    points: d.points,
    difficulty: d.difficulty,
    explanation: d.explanation,
    imageFileId: d.imageFileId,
    imageAltText: d.imageAltText,
  };
  if (usesOptions(type) && usesOptions(d.type) && d.options.length >= 2) {
    const firstCorrect = d.options.findIndex((o) => o.isCorrect);
    next.options = d.options.map((o, i) => ({
      ...o,
      isCorrect:
        type === "Ordering"
          ? false
          : type === "SingleChoice"
            ? i === Math.max(firstCorrect, 0)
            : o.isCorrect || (firstCorrect < 0 && i === 0),
    }));
  }
  if (type === "Calculated" && d.type !== "Calculated" && !/\{[A-Za-z_]\w*\}/.test(d.text)) {
    // Keep the teacher's text and append the starter placeholders, so the question stays valid.
    const names = toDefinition(next.rawKey)
      .variables.map((v) => `{${v.name}}`)
      .join(", ");
    next.text = `${d.text}<p>${names}</p>`;
  }
  if (type === "FillInTheBlanks")
    next.blanks = syncBlanks(next.text, d.type === "FillInTheBlanks" ? d.blanks : fresh.blanks, s.answer);
  return next;
}

export const BLANK_PATTERN = /\[\[([A-Za-z0-9_-]{1,20})\]\]/g;

export function blankIds(html: string): string[] {
  return [...html.matchAll(BLANK_PATTERN)].map((m) => m[1] ?? "");
}

/** Keeps one key entry per `[[id]]` in the text, preserving answers that still have their token. */
export function syncBlanks(html: string, current: BlankKey[], fallback = ""): BlankKey[] {
  const ids = [...new Set(blankIds(html))];
  return ids.map((id) => current.find((b) => b.id === id) ?? { id, accepted: fallback ? [fallback] : [] });
}

export function nextBlankId(html: string): string {
  const used = new Set(blankIds(html));
  let n = 1;
  while (used.has(`b${n}`)) n++;
  return `b${n}`;
}

/* ---------- validation: zod schemas per type mirroring SaveQuestionRequestValidator ---------- */

const issue = (code: string, params?: Record<string, number>) => ({ message: code, ...(params ? { params } : {}) });

const common = z.object({
  text: z
    .string()
    .refine((t) => richTextToPlain(t).length > 0, issue("REQUIRED"))
    .refine((t) => t.length <= LIMITS.text, issue("TOO_LONG")),
  points: z
    .number()
    .min(0.5, issue("OUT_OF_RANGE"))
    .max(100, issue("OUT_OF_RANGE"))
    .refine((p) => Number.isInteger(p * 2), issue("POINTS_STEP")),
  explanation: z.string().max(LIMITS.explanation, issue("TOO_LONG")),
  timeLimitSeconds: z.number().int().min(10, issue("OUT_OF_RANGE")).max(3600, issue("OUT_OF_RANGE")).nullable(),
});

const optionRows = z
  .array(z.object({ text: z.string().trim().min(1, issue("REQUIRED")).max(LIMITS.option, issue("TOO_LONG")) }).loose())
  .min(LIMITS.minOptions, issue("OPTIONS_COUNT"))
  .max(LIMITS.maxOptions, issue("OPTIONS_COUNT"));

const acceptedList = (max: number) =>
  z
    .array(z.string().trim().min(1, issue("REQUIRED")).max(LIMITS.shortAnswer, issue("TOO_LONG")))
    .min(1, issue("ACCEPTED_COUNT"))
    .max(max, issue("ACCEPTED_COUNT"));

const schemas: Partial<Record<QuestionType, z.ZodType>> = {
  SingleChoice: z.object({
    options: optionRows.refine(
      (o) => o.filter((x) => x.isCorrect).length === 1,
      issue("SINGLE_CHOICE_NEEDS_ONE_CORRECT"),
    ),
  }),
  MultipleChoice: z.object({
    options: optionRows.refine((o) => o.some((x) => x.isCorrect), issue("NO_CORRECT_OPTION")),
  }),
  Ordering: z.object({ options: optionRows }),
  ShortAnswer: z.object({ accepted: acceptedList(LIMITS.accepted) }),
  Numeric: z.object({
    numericValue: z.number(issue("REQUIRED")),
    tolerance: z.number().min(0, issue("NUMERIC_TOLERANCE_NEGATIVE")),
    unit: z.string().max(LIMITS.unit, issue("TOO_LONG")),
  }),
  FillInTheBlanks: z.object({
    blanks: z
      .array(z.object({ id: z.string(), accepted: acceptedList(LIMITS.accepted) }))
      .min(1, issue("BLANKS_REQUIRED")),
  }),
  Matching: z.object({
    pairs: z
      .array(
        z
          .object({
            left: z.string().trim().min(1, issue("MATCHING_PAIR_TEXT_REQUIRED")),
            right: z.string().trim().min(1, issue("MATCHING_PAIR_TEXT_REQUIRED")),
          })
          .loose(),
      )
      .min(LIMITS.minOptions, issue("PAIRS_COUNT"))
      .max(LIMITS.maxOptions, issue("PAIRS_COUNT"))
      .refine(
        (p) => new Set(p.map((x) => x.left.trim().toLowerCase())).size === p.length,
        issue("PAIR_LEFT_DUPLICATE"),
      ),
  }),
  Essay: z.object({
    maxWords: z
      .number()
      .int()
      .min(LIMITS.minWords, issue("ESSAY_MAX_WORDS_INVALID"))
      .max(LIMITS.maxWords, issue("ESSAY_MAX_WORDS_INVALID")),
  }),
};

/** Problems with the draft as `{field, code}` (same shape as server field errors). Empty = savable. */
export function validateDraft(d: QuestionDraft): FieldError[] {
  const problems: FieldError[] = [];
  const collect = (result: { success: boolean; error?: z.ZodError }) => {
    if (result.success || !result.error) return;
    for (const i of result.error.issues) problems.push({ field: i.path.join("."), code: i.message });
  };
  collect(common.safeParse(d));
  const schema = schemas[d.type];
  if (schema) collect(schema.safeParse(d));
  if (d.type === "FillInTheBlanks") {
    const ids = blankIds(d.text);
    const unique = new Set(ids);
    const keyIds = new Set(d.blanks.map((b) => b.id));
    if (
      ids.length === 0 ||
      unique.size !== ids.length ||
      unique.size !== keyIds.size ||
      [...unique].some((id) => !keyIds.has(id))
    ) {
      problems.push({ field: "text", code: "BLANKS_MISMATCH" });
    }
  }
  if (d.type === "Calculated") {
    const def = toDefinition(d.rawKey);
    const bad = variableProblems(def.variables).find((p) => p !== null);
    const field = "answerKey";
    if (def.variables.length < 1 || def.variables.length > 8) problems.push({ field, code: "CALC_VARIABLES_COUNT" });
    else if (bad === "nameInvalid") problems.push({ field, code: "CALC_VARIABLE_NAME_INVALID" });
    else if (bad === "nameDuplicate") problems.push({ field, code: "CALC_VARIABLE_DUPLICATE" });
    else if (bad === "decimals") problems.push({ field, code: "CALC_VARIABLE_DECIMALS_INVALID" });
    else if (bad) problems.push({ field, code: "CALC_VARIABLE_RANGE_INVALID" });
    if (!def.formula.trim()) problems.push({ field, code: "FORMULA_EMPTY" });
  }
  if (d.imageFileId) {
    const alt = d.imageAltText.trim();
    if (alt.length < LIMITS.altMin || alt.length > LIMITS.altMax || alt === "[Describe this image]") {
      problems.push({ field: "imageAltText", code: "IMAGE_ALT_TEXT_REQUIRED" });
    }
  }
  return problems;
}

/** First problem for a field path (exact) or under it (`prefix.`), for inline messages. */
export function problemFor(problems: readonly FieldError[], field: string, nested = false): FieldError | undefined {
  const lower = field.toLowerCase();
  return problems.find((p) => {
    const f = p.field.toLowerCase();
    return f === lower || (nested && f.startsWith(`${lower}.`));
  });
}

/** Server field names (`answerKey.accepted`, `options[1].text`) → draft paths used by the editors. */
export function normaliseServerField(field: string): string {
  return field
    .replace(/\[(\d+)\]/g, ".$1")
    .replace(/^answerKey\.(accepted|blanks|pairs|maxWords|tolerance|unit)/i, (_, f: string) =>
      f.toLowerCase() === "maxwords" ? "maxWords" : f,
    )
    .replace(/^answerKey$/i, "answerKey");
}
