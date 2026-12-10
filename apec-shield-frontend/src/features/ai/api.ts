import { useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api";

import type { AnswerKey, Difficulty, QuestionType, SaveQuestionRequest } from "../teacher/api";

/*
 * Hand-written mirrors of the AI DTOs (Application/Features/Ai, Infrastructure/Ai/Contracts).
 * Everything inside `result` and `signalsJson` was produced by the AI service: untrusted input.
 */

export type AiJobStatus = "Queued" | "Processing" | "Completed" | "Failed";
export type AiJobType = "QuestionImport" | "AttemptAnalysis" | "CohortAnalysis" | string;

export type AiJob = {
  id: string;
  type: AiJobType;
  status: AiJobStatus;
  testId: string | null;
  targetId: string | null;
  isAutomatic: boolean;
  createdAt: string;
  completedAt: string | null;
  errorCode: string | null;
  modelUsed: string | null;
  result: unknown;
  reportIds: string[] | null;
};

export type AnswerSource = "Marked" | "AiSuggested" | "Missing";

export type DraftQuestion = {
  clientRef: string;
  type: QuestionType;
  text: string;
  points: number;
  difficulty: Difficulty;
  answerSource: AnswerSource;
  confidence: number;
  options?: { text: string; isCorrect: boolean }[] | null;
  answerKey?: AnswerKey | null;
  explanation?: string | null;
  warnings?: string[] | null;
  sourcePage?: number | null;
  /** Generation: the lecture sentence the question is based on; Bloom level (Remember … Create). */
  sourceQuote?: string | null;
  bloomLevel?: string | null;
};

export type ImportDraft = {
  questions: DraftQuestion[];
  detectedLanguage?: string | null;
  warnings?: string[] | null;
  stats?: { pages: number; characters: number; questionsFound: number; chunks: number } | null;
};

export type RiskLevel = "Low" | "Medium" | "High";
export type TeacherVerdict = "None" | "Cleared" | "Confirmed";

export type IntegrityReport = {
  id: string;
  riskScore: number;
  riskLevel: RiskLevel;
  summaryText: string;
  signalsJson: string;
  modelUsed: string | null;
  generatedAt: string;
  verdict: TeacherVerdict;
  teacherNote: string | null;
  reviewedAt: string | null;
};

export type IntegrityReportDetail = {
  testId: string;
  attemptId: string | null;
  kind: "Attempt" | "Cohort";
  sourceJobId: string | null;
  report: IntegrityReport;
};

export type Signal = {
  code: string;
  severity: RiskLevel;
  weight: number;
  questionIds: string[];
  evidence: Record<string, unknown> | null;
};

export type CohortPair = {
  attemptIdA: string;
  attemptIdB: string;
  level: RiskLevel;
  sharedWrongAnswers: number;
  sharedWrongRate: number;
  answerSyncScore: number;
  essaySimilarity: number | null;
  evidence: Record<string, unknown> | null;
};

export type ResultRow = {
  studentId: string;
  fullName: string;
  userName: string;
  attemptId: string | null;
  status: string | null;
  score: number | null;
  maxScore: number | null;
  riskLevel: RiskLevel | null;
  riskScore: number | null;
  verdict: TeacherVerdict | null;
};

export type TestResults = {
  testId: string;
  title: string;
  rows: { items: ResultRow[]; page: number; pageSize: number; totalCount: number };
};

/** Student answer shapes (Domain/Questions/Answers, discriminator `type`). */
export type StudentAnswer =
  | { type: "singleChoice"; optionId: string }
  | { type: "multipleChoice" | "ordering"; optionIds: string[] }
  | { type: "trueFalse"; value: boolean }
  | { type: "shortAnswer" | "essay"; text: string }
  | { type: "numeric"; value: number }
  | { type: "calculated"; value: string }
  | { type: "fillInTheBlanks"; blanks: Record<string, string> }
  | { type: "matching"; pairs: Record<string, string> };

export type AttemptQuestionReview = {
  position: number;
  questionId: string;
  type: QuestionType;
  text: string;
  maxPoints: number;
  pointsAwarded: number | null;
  isCorrect: boolean | null;
  answer: StudentAnswer | null;
  answerKey: AnswerKey | null;
  options: { id: string; text: string; isCorrect: boolean; orderIndex: number }[];
  totalTimeMs: number;
};

export type AttemptDetail = {
  attemptId: string;
  testId: string;
  fullName: string;
  userName: string;
  questions: AttemptQuestionReview[];
  integrity: IntegrityReport | null;
};

export type QuotedJob = { jobId: string; quotaUnits: number };
export type DifficultyMix = { easy: number; medium: number; hard: number };
export type GenerateInput = {
  file: File;
  testId?: string | null;
  bankCategoryId?: string | null;
  count: number;
  types: QuestionType[];
  mix: DifficultyMix;
  language?: string | null;
  topicHint?: string | null;
};
export type QualityIssue = {
  questionId: string | null;
  code: string;
  severity: RiskLevel;
  message: string;
  suggestion: string | null;
};
export type QualityReport = {
  id: string;
  testId: string;
  createdAt: string;
  summary: string | null;
  language: string | null;
  modelUsed: string | null;
  issues: QualityIssue[];
};
export type CalculatedProposal = {
  text: string;
  answerKey: AnswerKey | null;
  explanation: string | null;
  warnings: string[];
};

export const aiKeys = {
  job: (id: string) => ["ai", "job", id] as const,
  reports: (testId: string) => ["ai", "reports", testId] as const,
  results: (testId: string) => ["ai", "results", testId] as const,
  attempt: (id: string) => ["ai", "attempt", id] as const,
};

export const aiApi = {
  importFile: (testId: string, file: File, defaultPoints: number, suggestAnswers: boolean) => {
    const form = new FormData();
    form.append("file", file);
    form.append("testId", testId);
    form.append("defaultPoints", String(defaultPoints));
    form.append("suggestAnswers", String(suggestAnswers));
    return api<{ jobId: string }>("/ai/import", { method: "POST", body: form });
  },
  job: (id: string, signal?: AbortSignal) => api<AiJob>(`/ai/jobs/${id}`, { signal }),
  bulkInsert: (testId: string, questions: SaveQuestionRequest[]) =>
    api<{ createdIds: string[] }>(`/tests/${testId}/questions/bulk`, {
      method: "POST",
      body: { questions, source: "AiImport" },
    }),
  analyseAttempt: (attemptId: string) =>
    api<{ jobId: string }>(`/ai/analysis/attempts/${attemptId}`, { method: "POST" }),
  analyseCohort: (testId: string) => api<{ jobId: string }>(`/ai/analysis/tests/${testId}`, { method: "POST" }),
  reports: (testId: string, signal?: AbortSignal) =>
    api<IntegrityReportDetail[]>(`/integrity-reports?testId=${encodeURIComponent(testId)}`, { signal }),
  verdict: (attemptId: string, verdict: "Cleared" | "Confirmed", note: string | null) =>
    api(`/attempts/${attemptId}/integrity-verdict`, { method: "PUT", body: { verdict, note } }),
  attempt: (attemptId: string, signal?: AbortSignal) => api<AttemptDetail>(`/attempts/${attemptId}`, { signal }),
  generate: (input: GenerateInput) => {
    const form = new FormData();
    form.append("file", input.file);
    if (input.testId) form.append("testId", input.testId);
    if (input.bankCategoryId) form.append("bankCategoryId", input.bankCategoryId);
    form.append("count", String(input.count));
    form.append("types", input.types.join(","));
    form.append("difficultyMix", JSON.stringify(input.mix));
    if (input.language) form.append("language", input.language);
    if (input.topicHint) form.append("topicHint", input.topicHint);
    return api<QuotedJob>("/ai/generate-questions", { method: "POST", body: form });
  },
  translate: (testId: string, questionIds: string[], targetLanguage: string) =>
    api<QuotedJob>("/ai/translate", { method: "POST", body: { testId, questionIds, targetLanguage } }),
  createTranslatedTest: (jobId: string, title: string, questions: SaveQuestionRequest[]) =>
    api<{ id: string }>(`/ai/jobs/${jobId}/translated-test`, { method: "POST", body: { title, questions } }),
  qualityReview: (testId: string) => api<QuotedJob>("/ai/quality-review", { method: "POST", body: { testId } }),
  qualityReports: (testId: string, signal?: AbortSignal) =>
    api<QualityReport[]>(`/tests/${testId}/quality-reports`, { signal }),
  calculatedVariants: (questionId: string) =>
    api<QuotedJob>("/ai/calculated-variants", { method: "POST", body: { questionId } }),
  /** One results page (max 100 rows) is enough to name the students of the pairs on screen. */
  results: (testId: string, page = 1, signal?: AbortSignal) =>
    api<TestResults>(`/tests/${testId}/attempts?page=${page}&pageSize=100`, { signal }),
};

export function useIntegrityReports(testId: string) {
  return useQuery({ queryKey: aiKeys.reports(testId), queryFn: ({ signal }) => aiApi.reports(testId, signal) });
}

export function useTestResults(testId: string) {
  return useQuery({ queryKey: aiKeys.results(testId), queryFn: ({ signal }) => aiApi.results(testId, 1, signal) });
}

export function useAttemptDetail(attemptId: string | null) {
  return useQuery({
    queryKey: aiKeys.attempt(attemptId ?? ""),
    queryFn: ({ signal }) => aiApi.attempt(attemptId ?? "", signal),
    enabled: !!attemptId,
  });
}

/* ---------- parsing of untrusted AI output ---------- */

const isRecord = (v: unknown): v is Record<string, unknown> => typeof v === "object" && v !== null && !Array.isArray(v);
const LEVELS: readonly RiskLevel[] = ["Low", "Medium", "High"];
const level = (v: unknown): RiskLevel => (LEVELS.includes(v as RiskLevel) ? (v as RiskLevel) : "Medium");
const num = (v: unknown, fallback = 0) => (typeof v === "number" && Number.isFinite(v) ? v : fallback);
const str = (v: unknown) => (typeof v === "string" ? v : "");
const CODE = /^[A-Z][A-Z0-9_]{1,63}$/;
const BLOOM = ["Remember", "Understand", "Apply", "Analyze", "Evaluate", "Create"];
const codes = (v: unknown) =>
  Array.isArray(v) ? v.filter((c): c is string => typeof c === "string" && CODE.test(c)) : [];

/** The import draft from a completed job, defensively: unknown members are dropped. */
export function parseImportDraft(result: unknown): ImportDraft {
  if (!isRecord(result) || !Array.isArray(result.questions)) return { questions: [] };
  const questions: DraftQuestion[] = [];
  result.questions.forEach((raw, i) => {
    if (!isRecord(raw)) return;
    questions.push({
      clientRef: str(raw.clientRef) || `q${i + 1}`,
      type: str(raw.type) as QuestionType,
      text: str(raw.text),
      points: num(raw.points, 1),
      difficulty: (["Easy", "Medium", "Hard"].includes(str(raw.difficulty)) ? raw.difficulty : "Medium") as Difficulty,
      answerSource: (["Marked", "AiSuggested", "Missing"].includes(str(raw.answerSource))
        ? raw.answerSource
        : "Missing") as AnswerSource,
      confidence: Math.min(1, Math.max(0, num(raw.confidence))),
      options: Array.isArray(raw.options)
        ? raw.options.filter(isRecord).map((o) => ({ text: str(o.text), isCorrect: o.isCorrect === true }))
        : null,
      answerKey: isRecord(raw.answerKey) ? (raw.answerKey as AnswerKey) : null,
      explanation: typeof raw.explanation === "string" ? raw.explanation : null,
      warnings: codes(raw.warnings),
      sourcePage: typeof raw.sourcePage === "number" ? raw.sourcePage : null,
      sourceQuote: typeof raw.sourceQuote === "string" ? raw.sourceQuote.slice(0, 1000) : null,
      bloomLevel: BLOOM.includes(str(raw.bloomLevel)) ? str(raw.bloomLevel) : null,
    });
  });
  return {
    questions,
    detectedLanguage: typeof result.detectedLanguage === "string" ? result.detectedLanguage : null,
    warnings: codes(result.warnings),
    stats: isRecord(result.stats)
      ? {
          pages: num(result.stats.pages),
          characters: num(result.stats.characters),
          questionsFound: num(result.stats.questionsFound),
          chunks: num(result.stats.chunks),
        }
      : null,
  };
}

function parseJsonArray(json: string): unknown[] {
  try {
    const value: unknown = JSON.parse(json);
    return Array.isArray(value) ? value : [];
  } catch {
    return [];
  }
}

export function parseSignals(json: string): Signal[] {
  return parseJsonArray(json)
    .filter(isRecord)
    .filter((s) => CODE.test(str(s.code)))
    .map((s) => ({
      code: str(s.code),
      severity: level(s.severity),
      weight: num(s.weight),
      questionIds: Array.isArray(s.questionIds) ? s.questionIds.filter((q): q is string => typeof q === "string") : [],
      evidence: isRecord(s.evidence) ? s.evidence : null,
    }));
}

export function parsePairs(json: string): CohortPair[] {
  return parseJsonArray(json)
    .filter(isRecord)
    .filter((p) => typeof p.attemptIdA === "string" && typeof p.attemptIdB === "string")
    .map((p) => ({
      attemptIdA: str(p.attemptIdA),
      attemptIdB: str(p.attemptIdB),
      level: level(p.level),
      sharedWrongAnswers: num(p.sharedWrongAnswers),
      sharedWrongRate: num(p.sharedWrongRate),
      answerSyncScore: num(p.answerSyncScore),
      essaySimilarity: typeof p.essaySimilarity === "number" ? p.essaySimilarity : null,
      evidence: isRecord(p.evidence) ? p.evidence : null,
    }));
}

/** Quality issues from a job result or report, defensively (texts are shown as plain text only). */
export function parseQualityIssues(result: unknown): QualityIssue[] {
  const list = Array.isArray(result) ? result : isRecord(result) && Array.isArray(result.issues) ? result.issues : [];
  return list.filter(isRecord).map((i) => ({
    questionId: typeof i.questionId === "string" ? i.questionId : null,
    code: CODE.test(str(i.code)) ? str(i.code) : "OTHER",
    severity: level(i.severity),
    message: str(i.message).slice(0, 2000),
    suggestion: typeof i.suggestion === "string" ? i.suggestion.slice(0, 2000) : null,
  }));
}

export function parseCalculatedProposal(result: unknown): CalculatedProposal | null {
  if (!isRecord(result) || typeof result.text !== "string") return null;
  return {
    text: result.text,
    answerKey:
      isRecord(result.answerKey) && result.answerKey.type === "calculated" ? (result.answerKey as AnswerKey) : null,
    explanation: typeof result.explanation === "string" ? result.explanation : null,
    warnings: codes(result.warnings),
  };
}
