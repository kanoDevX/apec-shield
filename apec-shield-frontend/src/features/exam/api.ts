import { api } from "@/lib/api";
import type { AttemptStatus, NavigationMode, ViolationType } from "@/features/student/api";

import type { ViewAnswer, ViewQuestion, ViewType } from "./questions/QuestionView";

/* Mirrors of ApecShield.Application/Features/Exam (running attempt). */

export type QuestionAnswer =
  | { type: "singleChoice"; optionId: string }
  | { type: "multipleChoice"; optionIds: string[] }
  | { type: "trueFalse"; value: boolean }
  | { type: "shortAnswer"; text: string }
  | { type: "numeric"; value: number }
  | { type: "calculated"; value: string }
  | { type: "fillInTheBlanks"; blanks: Record<string, string> }
  | { type: "matching"; pairs: Record<string, string> }
  | { type: "ordering"; optionIds: string[] }
  | { type: "essay"; text: string };

export type StudentOption = { id: string; text: string };

export type StudentQuestion = {
  id: string;
  position: number;
  questionCount: number;
  type: ViewType;
  text: string;
  points: number;
  imageFileId: string | null;
  imageAltText: string | null;
  options: StudentOption[];
  matchTargets: StudentOption[];
  maxWords: number | null;
  savedAnswer: QuestionAnswer | null;
  unit?: string | null;
  questionDeadlineAt?: string | null;
};

export type AttemptState = {
  attemptId: string;
  status: AttemptStatus;
  serverNow: string;
  deadlineAt: string;
  questionCount: number;
  answeredPositions: number[];
  currentPosition: number | null;
  navigationMode: NavigationMode;
  warningsUsed: number;
  maxWarnings: number;
};

/** Practice attempts only (F10): the result right after answering, with the correct answer and explanation. */
export type PracticeFeedback = {
  isCorrect: boolean | null;
  points: number;
  maxPoints: number;
  pendingManual: boolean;
  correctOptionIds: string[];
  correctPairs: { left: string; right: string }[];
  acceptedAnswers: string[];
  acceptedBlanks: Record<string, string[]>;
  correctValue: string | null;
  explanation: string | null;
};

export type SaveAnswerResult = {
  position: number;
  savedAt: string;
  changed: boolean;
  feedback?: PracticeFeedback | null;
};

export type SubmitResult = {
  attemptId: string;
  status: AttemptStatus;
  submittedAt: string;
  resultVisibility: string;
  gradingPending: boolean;
  score: number | null;
  maxScore: number | null;
  percent: number | null;
};

export type ViolationOutcome = {
  action: "Logged" | "Warned" | "Terminated";
  status: AttemptStatus;
  warningsLeft: number;
};

export type ViolationReport = {
  type: ViolationType;
  clientTimestamp: string;
  durationMs: number | null;
  details: string | null;
};

const base = (attemptId: string) => `/me/attempts/${attemptId}`;

export const examApi = {
  state: (attemptId: string) => api<AttemptState>(`${base(attemptId)}/state`),
  question: (attemptId: string, position: number, signal?: AbortSignal) =>
    api<StudentQuestion>(`${base(attemptId)}/questions/${position}`, { signal }),
  save: (attemptId: string, position: number, answer: QuestionAnswer | null) =>
    api<SaveAnswerResult>(`${base(attemptId)}/questions/${position}/answer`, {
      method: "PUT",
      body: { answer, clientSentAt: new Date().toISOString() },
    }),
  submit: (attemptId: string) => api<SubmitResult>(`${base(attemptId)}/submit`, { method: "POST" }),
  violation: (attemptId: string, report: ViolationReport) =>
    api<ViolationOutcome>(`${base(attemptId)}/violations`, { method: "POST", body: report }),
};

export const examKeys = {
  all: ["exam"] as const,
  state: (attemptId: string) => [...examKeys.all, attemptId, "state"] as const,
  question: (attemptId: string, position: number) => [...examKeys.all, attemptId, "question", position] as const,
};

export const TERMINATED: readonly AttemptStatus[] = [
  "TerminatedViolation",
  "TerminatedConnectionLost",
  "TerminatedByTeacher",
  "Voided",
];
export const FINISHED: readonly AttemptStatus[] = ["Submitted", "AutoSubmittedTimeout", ...TERMINATED];

// ---------- DTO ↔ view conversion ----------

export function toViewQuestion(q: StudentQuestion): ViewQuestion {
  const view: ViewQuestion = {
    id: q.id,
    type: q.type,
    text: q.text,
    points: q.points,
    imageUrl: q.imageFileId ? `/api/v1/files/${q.imageFileId}` : null,
    imageAlt: q.imageAltText,
    options: q.type === "Matching" ? [] : q.options,
    unit: q.unit ?? null,
    maxWords: q.maxWords,
  };
  if (q.type === "Matching") {
    view.lefts = q.options;
    view.rights = q.matchTargets;
  }
  return view;
}

export function toViewAnswer(answer: QuestionAnswer | null): ViewAnswer | null {
  if (!answer) return null;
  switch (answer.type) {
    case "singleChoice":
      return { kind: "options", ids: [answer.optionId] };
    case "multipleChoice":
    case "ordering":
      return { kind: "options", ids: [...answer.optionIds] };
    case "trueFalse":
      return { kind: "options", ids: [answer.value ? "true" : "false"] };
    case "shortAnswer":
    case "essay":
      return { kind: "text", value: answer.text };
    case "numeric":
      return { kind: "number", value: answer.value };
    case "calculated": {
      const value = Number(answer.value);
      return { kind: "number", value: Number.isFinite(value) ? value : null };
    }
    case "fillInTheBlanks":
      return { kind: "blanks", values: { ...answer.blanks } };
    case "matching":
      return { kind: "pairs", values: { ...answer.pairs } };
    default:
      return null;
  }
}

/** The answer to send, or `null` when the student cleared it. */
export function toQuestionAnswer(type: ViewType, answer: ViewAnswer | null): QuestionAnswer | null {
  if (!answer) return null;
  switch (type) {
    case "SingleChoice":
      return answer.kind === "options" && answer.ids[0] ? { type: "singleChoice", optionId: answer.ids[0] } : null;
    case "TrueFalse":
      return answer.kind === "options" && answer.ids[0] ? { type: "trueFalse", value: answer.ids[0] === "true" } : null;
    case "MultipleChoice":
      return answer.kind === "options" && answer.ids.length ? { type: "multipleChoice", optionIds: answer.ids } : null;
    case "Ordering":
      return answer.kind === "options" && answer.ids.length ? { type: "ordering", optionIds: answer.ids } : null;
    case "ShortAnswer":
      return answer.kind === "text" && answer.value.trim() ? { type: "shortAnswer", text: answer.value } : null;
    case "Essay":
      return answer.kind === "text" && answer.value.trim() ? { type: "essay", text: answer.value } : null;
    case "Numeric":
      return answer.kind === "number" && answer.value !== null ? { type: "numeric", value: answer.value } : null;
    case "Calculated":
      return answer.kind === "number" && answer.value !== null
        ? { type: "calculated", value: String(answer.value) }
        : null;
    case "FillInTheBlanks": {
      if (answer.kind !== "blanks") return null;
      const blanks = Object.fromEntries(Object.entries(answer.values).filter(([, v]) => v.trim() !== ""));
      return Object.keys(blanks).length ? { type: "fillInTheBlanks", blanks } : null;
    }
    case "Matching": {
      if (answer.kind !== "pairs") return null;
      const pairs = Object.fromEntries(Object.entries(answer.values).filter(([, v]) => v !== ""));
      return Object.keys(pairs).length ? { type: "matching", pairs } : null;
    }
    default:
      return null;
  }
}
