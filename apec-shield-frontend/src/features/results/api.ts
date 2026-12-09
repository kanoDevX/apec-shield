import { keepPreviousData, useQuery } from "@tanstack/react-query";

import type { IntegrityReport, RiskLevel, StudentAnswer, TeacherVerdict } from "@/features/ai/api";
import type { AnswerKey, QuestionType } from "@/features/teacher/api";
import { api } from "@/lib/api";
import type { Language } from "@/lib/preferences";

/* Mirrors of ApecShield.Application/Features/{Results,Monitoring,Statistics,Gradebook}. */

export type AttemptStatus =
  | "InProgress"
  | "Paused"
  | "Submitted"
  | "AutoSubmittedTimeout"
  | "TerminatedViolation"
  | "TerminatedConnectionLost"
  | "TerminatedByTeacher"
  | "ResumeAllowed"
  | "Voided";
export type GradingStatus = "NotGraded" | "Auto" | "PendingManual" | "Graded";
export type ViolationAction = "Logged" | "Warned" | "Terminated";
export type RestoreMode = "ResumeSameAttempt" | "GrantNewAttempt";

export const TERMINATED_STATUSES: readonly AttemptStatus[] = [
  "TerminatedViolation",
  "TerminatedConnectionLost",
  "TerminatedByTeacher",
];

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number };

export type ResultRow = {
  studentId: string;
  fullName: string;
  userName: string;
  attemptCount: number;
  attemptId: string | null;
  attemptNumber: number | null;
  status: AttemptStatus | null;
  startedAt: string | null;
  endedAt: string | null;
  durationSeconds: number | null;
  score: number | null;
  maxScore: number | null;
  percent: number | null;
  passed: boolean | null;
  gradingStatus: GradingStatus | null;
  violationCount: number;
  warningCount: number;
  flagged: boolean;
  restoreCount: number;
  riskLevel: RiskLevel | null;
  riskScore: number | null;
  verdict: TeacherVerdict | null;
  adjustment?: string | null;
};

export type TestResults = {
  testId: string;
  title: string;
  passingPercent: number;
  assigned: number;
  started: number;
  finished: number;
  pendingManual: number;
  rows: Paged<ResultRow>;
};

export type ResultsQuery = {
  search?: string | undefined;
  status?: string | undefined;
  risk?: RiskLevel | undefined;
  flagged?: boolean | undefined;
  sort?: string | undefined;
  descending?: boolean | undefined;
  page: number;
  pageSize: number;
};

export type AttemptQuestion = {
  position: number;
  questionId: string;
  type: QuestionType;
  text: string;
  maxPoints: number;
  pointsAwarded: number | null;
  isCorrect: boolean | null;
  needsManualGrading: boolean;
  manuallyGraded: boolean;
  answer: StudentAnswer | null;
  answerKey: AnswerKey | null;
  options: { id: string; text: string; isCorrect: boolean; orderIndex: number }[];
  totalTimeMs: number;
  visitCount: number;
  answerChangeCount: number;
  firstViewedAt: string | null;
  answeredAt: string | null;
  teacherComment: string | null;
  variables?: Record<string, number> | null;
  expectedValue?: number | null;
};

export type QuestionVisit = {
  position: number;
  questionId: string;
  enteredAt: string;
  leftAt: string | null;
  durationMs: number | null;
};

export type ViolationEvent = {
  id: string;
  type: string;
  action: ViolationAction;
  serverTimestamp: string;
  clientTimestamp: string | null;
  durationMs: number | null;
  detailsJson: string | null;
};

export type Restoration = {
  id: string;
  mode: RestoreMode;
  extraMinutes: number;
  reason: string;
  teacherName: string;
  createdAt: string;
};

export type AttemptDetail = {
  attemptId: string;
  testId: string;
  testTitle: string;
  studentId: string;
  fullName: string;
  userName: string;
  attemptNumber: number;
  status: AttemptStatus;
  endedReason: string | null;
  startedAt: string;
  deadlineAt: string;
  endedAt: string | null;
  remainingSeconds: number;
  score: number | null;
  maxScore: number | null;
  percent: number | null;
  passed: boolean | null;
  gradingStatus: GradingStatus;
  violationCount: number;
  warningCount: number;
  flagged: boolean;
  restoreCount: number;
  startUserAgent: string | null;
  startIpHash: string | null;
  questions: AttemptQuestion[];
  visits: QuestionVisit[];
  violations: ViolationEvent[];
  restorations: Restoration[];
  integrity: IntegrityReport | null;
};

export type RestoreRequest = { mode: RestoreMode; extraMinutes: number; reason: string };
export type RestoreResult = {
  attemptId: string;
  status: AttemptStatus;
  remainingSeconds: number;
  restoreCount: number;
  frequentRestores: boolean;
};
export type AttemptTime = { attemptId: string; status: AttemptStatus; deadlineAt: string; remainingSeconds: number };
export type GradeItem = { questionId: string; points: number; comment: string | null };

export type LiveAttempt = {
  attemptId: string;
  studentId: string;
  fullName: string;
  userName: string;
  attemptNumber: number;
  status: AttemptStatus;
  startedAt: string;
  deadlineAt: string;
  remainingSeconds: number;
  answered: number;
  questionCount: number;
  violationCount: number;
  warningCount: number;
  cheatingSuspected: boolean;
  restoreCount: number;
  online: boolean;
  lastHeartbeatAt: string | null;
};

export type LiveTest = {
  testId: string;
  title: string;
  serverTime: string;
  assignedStudents: number;
  notStarted: number;
  finished: number;
  attempts: LiveAttempt[];
};

export type ScoreSummary = {
  count: number;
  mean: number | null;
  median: number | null;
  stdDev: number | null;
  min: number | null;
  max: number | null;
  passRate: number | null;
};

export type ItemStatistics = {
  questionId: string;
  orderIndex: number;
  type: QuestionType;
  text: string;
  maxPoints: number;
  served: number;
  answered: number;
  difficulty: number | null;
  discrimination: number | null;
  pointBiserial: number | null;
  averageTimeMs: number | null;
  medianTimeMs: number | null;
  options: { optionId: string; text: string; isCorrect: boolean; count: number }[];
  mostCommonWrongAnswer: string | null;
  needsReview: boolean;
  reviewReasons: string[];
};

export type TestStatistics = {
  testId: string;
  title: string;
  passingPercent: number;
  assigned: number;
  started: number;
  completed: number;
  terminated: number;
  pendingManual: number;
  scores: ScoreSummary;
  averageDurationSeconds: number | null;
  histogram: { fromPercent: number; toPercent: number; count: number }[];
  items: ItemStatistics[];
};

export type ModuleStatistics = {
  moduleId: string;
  subjectName: string;
  code: string;
  students: number;
  overall: ScoreSummary;
  tests: {
    testId: string;
    title: string;
    status: string;
    availableFrom: string;
    availableUntil: string;
    started: number;
    completed: number;
    terminated: number;
    scores: ScoreSummary;
  }[];
};

export type Gradebook = {
  moduleId: string;
  items: { testId: string; title: string; position: number }[];
  students: {
    studentId: string;
    fullName: string;
    groupName: string | null;
    cells: { testId: string; percent: number | null; attemptCount: number }[];
    weightedPercent: number;
  }[];
};

export const resultKeys = {
  all: ["results"] as const,
  list: (testId: string, q: ResultsQuery) => [...resultKeys.all, "list", testId, q] as const,
  listAll: (testId: string) => [...resultKeys.all, "list", testId] as const,
  attempt: (id: string) => [...resultKeys.all, "attempt", id] as const,
  live: (testId: string) => [...resultKeys.all, "live", testId] as const,
  stats: (testId: string) => [...resultKeys.all, "stats", testId] as const,
  moduleStats: (moduleId: string) => [...resultKeys.all, "moduleStats", moduleId] as const,
  gradebook: (moduleId: string) => [...resultKeys.all, "gradebook", moduleId] as const,
};

export const resultsApi = {
  list: (testId: string, q: ResultsQuery) => api<TestResults>(`/tests/${testId}/attempts`, { query: { ...q } }),
  attempt: (id: string) => api<AttemptDetail>(`/attempts/${id}`),
  restore: (id: string, body: RestoreRequest) =>
    api<RestoreResult>(`/attempts/${id}/restore`, { method: "POST", body }),
  forceEnd: (id: string, reason: string) =>
    api<AttemptTime>(`/attempts/${id}/force-end`, { method: "POST", body: { reason } }),
  addTime: (id: string, minutes: number, reason: string) =>
    api<AttemptTime>(`/attempts/${id}/add-time`, { method: "POST", body: { minutes, reason } }),
  addTimeAll: (testId: string, minutes: number, reason: string) =>
    api<{ adjusted: number }>(`/tests/${testId}/add-time-all`, { method: "POST", body: { minutes, reason } }),
  grade: (id: string, items: GradeItem[]) => api<unknown>(`/attempts/${id}/grade`, { method: "POST", body: { items } }),
  live: (testId: string) => api<LiveTest>(`/tests/${testId}/live`),
  stats: (testId: string) => api<TestStatistics>(`/tests/${testId}/statistics`),
  moduleStats: (moduleId: string) => api<ModuleStatistics>(`/modules/${moduleId}/statistics`),
  gradebook: (moduleId: string) => api<Gradebook>(`/modules/${moduleId}/gradebook`),
  exportFile: (testId: string, format: "xlsx" | "csv", lang: Language) =>
    api<Response>(`/tests/${testId}/export`, { query: { format, lang }, raw: true }),
};

export function useResults(testId: string, q: ResultsQuery) {
  return useQuery({
    queryKey: resultKeys.list(testId, q),
    queryFn: () => resultsApi.list(testId, q),
    placeholderData: keepPreviousData,
  });
}

export function useAttempt(id: string) {
  return useQuery({ queryKey: resultKeys.attempt(id), queryFn: () => resultsApi.attempt(id) });
}

export function useTestStatistics(testId: string) {
  return useQuery({ queryKey: resultKeys.stats(testId), queryFn: () => resultsApi.stats(testId) });
}

export function useModuleStatistics(moduleId: string) {
  return useQuery({ queryKey: resultKeys.moduleStats(moduleId), queryFn: () => resultsApi.moduleStats(moduleId) });
}

export function useGradebook(moduleId: string) {
  return useQuery({
    queryKey: resultKeys.gradebook(moduleId),
    queryFn: () => resultsApi.gradebook(moduleId),
    retry: false,
  });
}
