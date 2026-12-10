import { useQuery } from "@tanstack/react-query";

import type { TestKind } from "@/features/teacher/api";
import { api } from "@/lib/api";
import type { Language } from "@/lib/preferences";

/* Mirrors of ApecShield.Application/Features/{Gradebook,Appeals,Documents,Collaborators,Ai(EssaySuggestions)}. */

export type GradeAggregation = "Best" | "Last" | "Average";
export const AGGREGATIONS: readonly GradeAggregation[] = ["Best", "Last", "Average"];
export type GradeBadge = "Missing" | "InProgress" | "PendingGrading" | "Violation" | "Terminated" | "AppealOpen";

export type GradeBand = { minPercent: number; letter: string; gpa: number; traditional: number };
export type GradeSummary = { percent: number; letter: string; gpa: number; traditional: number };
export type GradingScale = { id: string; name: string; isDefault: boolean; bands: GradeBand[]; moduleCount: number };

export type GradebookItem = {
  testId: string;
  title: string;
  kind: TestKind;
  weight: number;
  aggregation: GradeAggregation;
  position: number;
  gradesPublishedAt: string | null;
};
export type GradebookCell = {
  testId: string;
  percent: number | null;
  letter: string | null;
  attemptCount: number;
  badges: GradeBadge[];
};
export type GradebookRow = {
  studentId: string;
  fullName: string;
  userName: string;
  groupName: string | null;
  cells: GradebookCell[];
  weightedPercent: number;
  isAdjusted: boolean;
  adjustedPercent: number | null;
  adjustmentComment: string | null;
  final: GradeSummary;
};
export type GradebookFull = {
  moduleId: string;
  scale: GradingScale;
  weightTotal: number;
  isFinal: boolean;
  warnings: string[];
  items: GradebookItem[];
  students: GradebookRow[];
};
export type SaveGradebookItems = {
  items: { testId: string; weight: number; aggregation: GradeAggregation }[];
  gradingScaleId?: string | null;
};
export type PublishResult = { testId: string; gradesPublishedAt: string | null; notifiedStudents: number };

export type StudentGradeItem = {
  testId: string;
  title: string;
  weight: number;
  percent: number | null;
  letter: string | null;
  publishedAt: string;
};
export type StudentModuleGrades = {
  moduleId: string;
  subjectName: string;
  code: string;
  semesterName: string;
  items: StudentGradeItem[];
  final: GradeSummary | null;
};

export type DocumentKind = "ExamRecordSheet" | "StudentResultSheet" | "IncidentReport";
export type DocumentVerification = { valid: boolean; kind: DocumentKind | null; issuedAt: string | null };

export type AppealStatus = "Open" | "Accepted" | "Rejected";
export type Appeal = {
  id: string;
  attemptId: string;
  testId: string;
  questionId: string;
  questionPosition: number | null;
  studentId: string;
  studentName: string;
  text: string;
  status: AppealStatus;
  reply: string | null;
  resolvedByName: string | null;
  resolvedAt: string | null;
  pointsBefore: number | null;
  pointsAfter: number | null;
  createdAt: string;
};
export type StudentAppeal = {
  id: string;
  questionId: string;
  text: string;
  status: AppealStatus;
  reply: string | null;
  createdAt: string;
  resolvedAt: string | null;
  pointsBefore: number | null;
  pointsAfter: number | null;
};
export type ResolveAppeal = { decision: "Accept" | "Reject"; reply: string | null; regrade: { points: number } | null };
export type AcceptForAllResult = { attempts: number; changed: number; appealsResolved: number };

export type RubricMatch = { criterion: string; points: number; evidenceQuote: string | null };
export type EssaySuggestion = {
  id: string;
  attemptId: string;
  questionId: string;
  suggestedPoints: number;
  maxPoints: number;
  justification: string;
  rubricMatches: RubricMatch[];
  flags: string[];
  createdAt: string;
  acceptedAt: string | null;
  acceptedPoints: number | null;
};

export type ModuleRole = "Owner" | "Editor" | "Grader" | "Viewer";
export const COLLABORATOR_ROLES: readonly Exclude<ModuleRole, "Owner">[] = ["Editor", "Grader", "Viewer"];
export type Collaborator = { teacherId: string; fullName: string; userName: string; role: ModuleRole; addedAt: string };
export type TeacherLookup = { id: string; fullName: string; userName: string };

/** Appeal text limits (backend CreateAppealRequestValidator). */
export const APPEAL_TEXT_MAX = 2000;
export const ADJUST_COMMENT_MAX = 500;

export const recordKeys = {
  all: ["records"] as const,
  gradebook: (moduleId: string) => ["results", "gradebook", moduleId] as const,
  scales: () => [...recordKeys.all, "scales"] as const,
  myGrades: () => ["student", "gradebook"] as const,
  appeals: (testId: string, status: AppealStatus | "") => [...recordKeys.all, "appeals", testId, status] as const,
  appealsAll: (testId: string) => [...recordKeys.all, "appeals", testId] as const,
  myAppeals: (attemptId: string) => [...recordKeys.all, "myAppeals", attemptId] as const,
  essays: (testId: string, questionId: string) => [...recordKeys.all, "essays", testId, questionId] as const,
  collaborators: (moduleId: string) => [...recordKeys.all, "collaborators", moduleId] as const,
  verify: (docId: string) => [...recordKeys.all, "verify", docId] as const,
};

export const recordsApi = {
  gradebook: (moduleId: string) => api<GradebookFull>(`/modules/${moduleId}/gradebook`),
  saveItems: (moduleId: string, body: SaveGradebookItems) =>
    api<GradebookFull>(`/modules/${moduleId}/gradebook/items`, { method: "PUT", body }),
  adjust: (
    moduleId: string,
    studentId: string,
    body: { adjustedPercent: number | null; comment: string | null; remove: boolean },
  ) => api<unknown>(`/modules/${moduleId}/gradebook/${studentId}`, { method: "PUT", body }),
  publish: (moduleId: string, testId: string, publish: boolean) =>
    api<PublishResult>(`/modules/${moduleId}/gradebook/items/${testId}/${publish ? "publish" : "unpublish"}`, {
      method: "POST",
    }),
  exportGradebook: (moduleId: string, lang: Language) =>
    api<Response>(`/modules/${moduleId}/gradebook/export`, { query: { lang }, raw: true }),
  scales: () => api<GradingScale[]>("/grading-scales"),
  myGrades: () => api<{ modules: StudentModuleGrades[] }>("/me/gradebook"),

  examRecord: (testId: string, lang: Language) =>
    api<Response>(`/tests/${testId}/documents/exam-record`, { method: "POST", query: { lang }, raw: true }),
  studentResult: (moduleId: string, studentId: string, lang: Language, testId?: string) =>
    api<Response>(`/modules/${moduleId}/documents/student-result/${studentId}`, {
      method: "POST",
      query: { lang, ...(testId ? { testId } : {}) },
      raw: true,
    }),
  incidentReport: (attemptId: string, lang: Language) =>
    api<Response>(`/attempts/${attemptId}/documents/incident-report`, { method: "POST", query: { lang }, raw: true }),
  verify: (docId: string) => api<DocumentVerification>(`/documents/verify/${docId}`),

  appeals: (testId: string, status: AppealStatus | "") =>
    api<Appeal[]>(`/tests/${testId}/appeals`, { query: status ? { status } : {} }),
  resolve: (id: string, body: ResolveAppeal) => api<Appeal>(`/appeals/${id}/resolve`, { method: "POST", body }),
  acceptForAll: (testId: string, questionId: string, reply: string | null) =>
    api<AcceptForAllResult>(`/tests/${testId}/appeals/accept-for-all`, { method: "POST", body: { questionId, reply } }),
  myAppeals: (attemptId: string) => api<StudentAppeal[]>(`/me/attempts/${attemptId}/appeals`),
  createAppeal: (attemptId: string, questionId: string, text: string) =>
    api<StudentAppeal>(`/me/attempts/${attemptId}/appeals`, { method: "POST", body: { questionId, text } }),

  essaySuggestions: (testId: string, questionId: string) =>
    api<EssaySuggestion[]>(`/tests/${testId}/essay-suggestions`, { query: { questionId } }),
  requestEssayAssist: (testId: string, questionId: string) =>
    api<unknown>("/ai/essay-assist", { method: "POST", body: { testId, questionId, attemptIds: null } }),
  acceptSuggestion: (id: string, points: number | null, comment: string | null) =>
    api<unknown>(`/essay-suggestions/${id}/accept`, { method: "POST", body: { points, comment } }),

  collaborators: (moduleId: string) => api<Collaborator[]>(`/modules/${moduleId}/collaborators`),
  addCollaborator: (moduleId: string, teacherId: string, role: ModuleRole) =>
    api<Collaborator>(`/modules/${moduleId}/collaborators`, { method: "POST", body: { teacherId, role } }),
  changeRole: (moduleId: string, teacherId: string, role: ModuleRole) =>
    api<Collaborator>(`/modules/${moduleId}/collaborators/${teacherId}`, { method: "PUT", body: { role } }),
  removeCollaborator: (moduleId: string, teacherId: string) =>
    api(`/modules/${moduleId}/collaborators/${teacherId}`, { method: "DELETE" }),
  teachers: (search: string) => api<TeacherLookup[]>("/teachers/lookup", { query: { search } }),
};

export function useGradebookFull(moduleId: string) {
  return useQuery({ queryKey: recordKeys.gradebook(moduleId), queryFn: () => recordsApi.gradebook(moduleId) });
}

export function useMyGrades() {
  return useQuery({ queryKey: recordKeys.myGrades(), queryFn: recordsApi.myGrades });
}

/* ---------------- pure helpers (unit-tested) ---------------- */

/** Sum of item weights, rounded to 2 decimals (the server requires 100 for a final grade). */
export function weightSum(items: readonly { weight: number }[]): number {
  return Math.round(items.reduce((sum, i) => sum + i.weight, 0) * 100) / 100;
}

/** The band a percentage falls in: the highest band whose minimum it reaches. */
export function bandFor(bands: readonly GradeBand[], percent: number): GradeBand | null {
  return [...bands].sort((a, b) => b.minPercent - a.minPercent).find((b) => percent >= b.minPercent) ?? null;
}

export type BandProblem = "noZero" | "duplicate" | "range" | "letter" | "gpa" | "traditional" | "order" | "count";

/**
 * Validates a grading scale before saving (mirror of the backend rules, plus ordering): 2–20 bands, one starting at
 * 0 %, distinct minimums inside 0–100, a letter, GPA 0–5 and a traditional grade 1–5, and GPA never rising as the
 * percentage falls. Bands are ranges "from this minimum up to the next one", so there are no gaps by construction;
 * equal minimums would overlap.
 */
export function validateBands(bands: readonly GradeBand[]): { index: number | null; problem: BandProblem }[] {
  const problems: { index: number | null; problem: BandProblem }[] = [];
  if (bands.length < 2 || bands.length > 20) problems.push({ index: null, problem: "count" });
  if (!bands.some((b) => b.minPercent === 0)) problems.push({ index: null, problem: "noZero" });
  const seen = new Map<number, number>();
  bands.forEach((b, index) => {
    if (!(b.minPercent >= 0 && b.minPercent <= 100)) problems.push({ index, problem: "range" });
    if (seen.has(b.minPercent)) problems.push({ index, problem: "duplicate" });
    seen.set(b.minPercent, index);
    if (!b.letter.trim()) problems.push({ index, problem: "letter" });
    if (!(b.gpa >= 0 && b.gpa <= 5)) problems.push({ index, problem: "gpa" });
    if (!(Number.isInteger(b.traditional) && b.traditional >= 1 && b.traditional <= 5))
      problems.push({ index, problem: "traditional" });
  });
  const sorted = bands.map((b, index) => ({ b, index })).sort((x, y) => y.b.minPercent - x.b.minPercent);
  for (let i = 1; i < sorted.length; i++) {
    const higher = sorted[i - 1]!;
    const lower = sorted[i]!;
    if (lower.b.gpa > higher.b.gpa || lower.b.traditional > higher.b.traditional)
      problems.push({ index: lower.index, problem: "order" });
  }
  return problems;
}

/** "Up to" bound of each band for display: the next band's minimum (exclusive) or 100. */
export function bandRanges(bands: readonly GradeBand[]): { band: GradeBand; to: number }[] {
  const sorted = [...bands].sort((a, b) => a.minPercent - b.minPercent);
  return sorted.map((band, i) => ({ band, to: sorted[i + 1]?.minPercent ?? 100 }));
}

/** Whole days (rounded up) until the appeal window closes; 0 once it closed. */
export function appealDaysLeft(closesAt: string, now = Date.now()): number {
  return Math.max(0, Math.ceil((Date.parse(closesAt) - now) / 86_400_000));
}
