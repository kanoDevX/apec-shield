import { keepPreviousData, useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api";
import type { Language } from "@/lib/preferences";

/* Hand-written mirrors of the backend DTOs (ApecShield.Application/Features/{Modules,Tests,Questions}). */

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number };

export type ModuleRole = "Owner" | "Editor" | "Grader" | "Viewer";

export type Module = {
  id: string;
  subjectName: string;
  code: string;
  description: string | null;
  isArchived: boolean;
  testCount: number;
  studentCount: number;
  activeAttemptCount: number;
  createdAt: string;
  rowVersion: string;
  semesterId: string;
  semesterName: string;
  myRole: ModuleRole;
  gradingScaleId: string | null;
};

export type SaveModuleRequest = { subjectName: string; code: string; description: string | null; rowVersion?: string };

export type ModuleStudent = {
  studentId: string;
  fullName: string;
  userName: string;
  groupName: string | null;
  assignedAt: string;
  sourceGroupId: string | null;
  canSignIn: boolean;
};

export type StudentLookup = {
  id: string;
  fullName: string;
  userName: string;
  groupId: string | null;
  groupName: string | null;
};
export type TeacherGroup = { id: string; name: string; admissionYear: number; memberCount: number };
export type GroupSyncResult = { added: string[]; removed: string[]; kept: string[] };

export type TestStatus = "Draft" | "Published" | "Closed" | "Archived";
export type NavigationMode = "Free" | "Linear";
export type ResultVisibility = "Hidden" | "ScoreOnly" | "ScoreAndReview";
export type ViolationMode = "TerminateImmediately" | "WarnThenTerminate";
export type TestKind = "Exam" | "Quiz" | "Practice";

export type AntiCheatSettings = {
  violationMode: ViolationMode;
  maxWarnings: number;
  requireFullscreen: boolean;
  blurToleranceMs: number;
  blockClipboard: boolean;
  blockExtendedDisplay: boolean;
  heartbeatTimeoutSeconds: number;
  showViolationRulesBeforeStart: boolean;
};

export type Test = {
  id: string;
  moduleId: string;
  title: string;
  description: string | null;
  instructions: string | null;
  language: Language;
  status: TestStatus;
  durationMinutes: number;
  availableFrom: string;
  availableUntil: string;
  maxAttempts: number;
  shuffleQuestions: boolean;
  shuffleOptions: boolean;
  questionsPerAttempt: number | null;
  navigationMode: NavigationMode;
  resultVisibility: ResultVisibility;
  passingPercent: number;
  antiCheat: AntiCheatSettings;
  hasAccessCode: boolean;
  questionCount: number;
  maxScore: number;
  attemptCount: number;
  publishedAt: string | null;
  createdAt: string;
  rowVersion: string;
  drawRuleCount: number;
  drawnQuestionCount: number;
  kind: TestKind;
  requireSession: boolean;
  allowedNetworkIds: string[] | null;
  appealWindowDays: number;
};

/** Body of POST/PUT tests. Fields that other screens own (sessions, networks) are passed through unchanged. */
export type SaveTestRequest = {
  title: string;
  availableFrom: string;
  availableUntil: string;
  durationMinutes: number;
  language: Language;
  description: string | null;
  instructions: string | null;
  maxAttempts: number;
  shuffleQuestions: boolean;
  shuffleOptions: boolean;
  questionsPerAttempt: number | null;
  navigationMode: NavigationMode;
  resultVisibility: ResultVisibility;
  passingPercent: number;
  antiCheat: AntiCheatSettings;
  accessCode: string | null;
  removeAccessCode: boolean;
  rowVersion?: string;
  kind: TestKind;
  requireSession: boolean;
  allowedNetworkIds: string[] | null;
  appealWindowDays: number | null;
};

export type TestProgress = { testId: string; submitted: number; assigned: number; flagged: number; active: number };

export type TodayTest = {
  testId: string;
  moduleId: string;
  moduleName: string;
  title: string;
  availableFrom: string;
  availableUntil: string;
  durationMinutes: number;
  isOpen: boolean;
  activeAttemptCount: number;
};

export const QUESTION_TYPES = [
  "SingleChoice",
  "MultipleChoice",
  "TrueFalse",
  "ShortAnswer",
  "Numeric",
  "FillInTheBlanks",
  "Matching",
  "Ordering",
  "Essay",
] as const;
/** `Calculated` is not part of AI import; the builder and the bank edit it. */
export type QuestionType = (typeof QUESTION_TYPES)[number] | "Calculated";
export const EDITABLE_TYPES = [...QUESTION_TYPES, "Calculated"] as const satisfies readonly QuestionType[];
export type Difficulty = "Easy" | "Medium" | "Hard";

export type ChoiceKey = { type: "choice"; allOrNothing: boolean; partialOrdering: boolean };
export type TrueFalseKey = { type: "trueFalse"; value: boolean };
export type TextMatchOptions = {
  caseSensitive: boolean;
  ignoreDiacritics: boolean;
  ignorePunctuation: boolean;
  treatYoAsYe: boolean;
};
export type ShortAnswerKey = { type: "shortAnswer"; accepted: string[] } & TextMatchOptions;
export type NumericKey = { type: "numeric"; value: number; tolerance: number; unit: string | null };
export type BlankKey = { id: string; accepted: string[] };
export type FillInTheBlanksKey = { type: "fillInTheBlanks"; blanks: BlankKey[] } & TextMatchOptions;
export type MatchingPair = { id: string; left: string; right: string };
export type MatchingKey = { type: "matching"; pairs: MatchingPair[] };
export type EssayKey = { type: "essay"; maxWords: number; rubric: string | null };
export type CalculatedKey = { type: "calculated"; [key: string]: unknown };
export type AnswerKey =
  ChoiceKey | TrueFalseKey | ShortAnswerKey | NumericKey | FillInTheBlanksKey | MatchingKey | EssayKey | CalculatedKey;

export type TeacherOption = { id: string; text: string; isCorrect: boolean; orderIndex: number };
export type OptionInput = { text: string; isCorrect: boolean };

export type Question = {
  id: string;
  type: QuestionType;
  text: string;
  points: number;
  difficulty: Difficulty;
  orderIndex: number;
  options: TeacherOption[];
  answerKey: AnswerKey | null;
  explanation: string | null;
  imageFileId: string | null;
  imageAltText: string | null;
  source: string;
  aiConfidence: number | null;
  rowVersion: string;
  bankQuestionId: string | null;
  bankVersionNo: number | null;
  timeLimitSeconds: number | null;
};

export type SaveQuestionRequest = {
  type: QuestionType;
  text: string;
  points: number;
  difficulty: Difficulty;
  options: OptionInput[] | null;
  answerKey: AnswerKey | null;
  explanation: string | null;
  imageFileId: string | null;
  imageAltText: string | null;
  rowVersion?: string;
  timeLimitSeconds: number | null;
};

export type TestPreview = { test: Test; questions: Question[] };
export type StoredFile = { id: string; contentType: string; sizeBytes: number; width: number; height: number };

export const teacherKeys = {
  all: ["teacher"] as const,
  modules: (q: object) => ["teacher", "modules", q] as const,
  modulesAll: () => ["teacher", "modules"] as const,
  module: (id: string) => ["teacher", "module", id] as const,
  students: (id: string, q: object) => ["teacher", "module", id, "students", q] as const,
  studentsAll: (id: string) => ["teacher", "module", id, "students"] as const,
  tests: (moduleId: string, archived: boolean) => ["teacher", "module", moduleId, "tests", archived] as const,
  testsAll: (moduleId: string) => ["teacher", "module", moduleId, "tests"] as const,
  progress: (moduleId: string) => ["teacher", "module", moduleId, "progress"] as const,
  today: () => ["teacher", "today"] as const,
  groups: () => ["teacher", "groups"] as const,
  test: (id: string) => ["teacher", "test", id] as const,
  questions: (testId: string) => ["teacher", "test", testId, "questions"] as const,
  preview: (testId: string) => ["teacher", "test", testId, "preview"] as const,
};

export const teacherApi = {
  modules: (
    q: { search?: string | undefined; includeArchived?: boolean; page: number; pageSize: number },
    signal?: AbortSignal,
  ) => api<Paged<Module>>("/modules", { query: q, signal }),
  module: (id: string, signal?: AbortSignal) => api<Module>(`/modules/${id}`, { signal }),
  createModule: (body: SaveModuleRequest) => api<Module>("/modules", { method: "POST", body }),
  updateModule: (id: string, body: SaveModuleRequest) => api<Module>(`/modules/${id}`, { method: "PUT", body }),
  deleteModule: (id: string) => api<{ outcome: "Deleted" | "Archived" }>(`/modules/${id}`, { method: "DELETE" }),
  restoreModule: (id: string) => api<Module>(`/modules/${id}/restore`, { method: "POST" }),

  students: (id: string, q: { search?: string | undefined; page: number; pageSize: number }, signal?: AbortSignal) =>
    api<Paged<ModuleStudent>>(`/modules/${id}/students`, { query: q, signal }),
  assignStudents: (id: string, studentIds: string[]) =>
    api<{ added: number; alreadyAssigned: number }>(`/modules/${id}/students`, {
      method: "POST",
      body: { studentIds },
    }),
  addGroup: (id: string, groupId: string) =>
    api<{ added: number; alreadyAssigned: number }>(`/modules/${id}/students/add-group`, {
      method: "POST",
      body: { groupId },
    }),
  /** `dryRun`: only report the diff (confirm step); nothing is saved. */
  syncGroup: (id: string, groupId: string, removeDeparted: boolean, dryRun: boolean) =>
    api<GroupSyncResult>(`/modules/${id}/students/sync-group`, {
      method: "POST",
      body: { groupId, removeDeparted, dryRun },
    }),
  removeStudent: (id: string, studentId: string) => api(`/modules/${id}/students/${studentId}`, { method: "DELETE" }),
  lookupStudents: (search: string | undefined, groupId: string | undefined, signal?: AbortSignal) =>
    api<StudentLookup[]>("/students/lookup", { query: { search, groupId }, signal }),
  groups: (signal?: AbortSignal) => api<TeacherGroup[]>("/groups", { signal }),

  tests: (moduleId: string, includeArchived: boolean, signal?: AbortSignal) =>
    api<Test[]>(`/modules/${moduleId}/tests`, { query: { includeArchived }, signal }),
  progress: (moduleId: string, signal?: AbortSignal) =>
    api<TestProgress[]>(`/modules/${moduleId}/tests/progress`, { signal }),
  today: (until: string, signal?: AbortSignal) => api<TodayTest[]>("/tests/today", { query: { until }, signal }),
  createTest: (moduleId: string, body: SaveTestRequest) =>
    api<Test>(`/modules/${moduleId}/tests`, { method: "POST", body }),
  test: (id: string, signal?: AbortSignal) => api<Test>(`/tests/${id}`, { signal }),
  updateTest: (id: string, body: SaveTestRequest) => api<Test>(`/tests/${id}`, { method: "PUT", body }),
  transition: (id: string, action: "publish" | "unpublish" | "close" | "reopen" | "archive") =>
    api<Test>(`/tests/${id}/${action}`, { method: "POST" }),
  duplicateTest: (id: string) => api<Test>(`/tests/${id}/duplicate`, { method: "POST", body: {} }),
  preview: (id: string, signal?: AbortSignal) => api<TestPreview>(`/tests/${id}/preview`, { signal }),

  questions: (testId: string, signal?: AbortSignal) => api<Question[]>(`/tests/${testId}/questions`, { signal }),
  question: (testId: string, questionId: string) => api<Question>(`/tests/${testId}/questions/${questionId}`),
  createQuestion: (testId: string, body: SaveQuestionRequest) =>
    api<Question>(`/tests/${testId}/questions`, { method: "POST", body }),
  updateQuestion: (testId: string, questionId: string, body: SaveQuestionRequest) =>
    api<Question>(`/tests/${testId}/questions/${questionId}`, { method: "PUT", body }),
  deleteQuestion: (testId: string, questionId: string) =>
    api(`/tests/${testId}/questions/${questionId}`, { method: "DELETE" }),
  reorder: (testId: string, questionIds: string[]) =>
    api(`/tests/${testId}/questions/reorder`, { method: "PUT", body: { questionIds } }),

  uploadImage: (file: File) => {
    const form = new FormData();
    form.append("file", file);
    form.append("rightsConfirmed", "true");
    return api<StoredFile>("/files/question-images", { method: "POST", body: form });
  },
};

export const fileUrl = (id: string) => `/api/v1/files/${id}`;

export function useModules(q: {
  search?: string | undefined;
  includeArchived: boolean;
  page: number;
  pageSize: number;
}) {
  return useQuery({
    queryKey: teacherKeys.modules(q),
    queryFn: ({ signal }) => teacherApi.modules(q, signal),
    placeholderData: keepPreviousData,
  });
}

export function useModule(id: string) {
  return useQuery({ queryKey: teacherKeys.module(id), queryFn: ({ signal }) => teacherApi.module(id, signal) });
}

export function useModuleTests(moduleId: string, includeArchived: boolean) {
  return useQuery({
    queryKey: teacherKeys.tests(moduleId, includeArchived),
    queryFn: ({ signal }) => teacherApi.tests(moduleId, includeArchived, signal),
  });
}

export function useTestProgress(moduleId: string) {
  return useQuery({
    queryKey: teacherKeys.progress(moduleId),
    queryFn: ({ signal }) => teacherApi.progress(moduleId, signal),
    refetchInterval: 30_000,
  });
}

export function useModuleStudents(id: string, q: { search?: string | undefined; page: number; pageSize: number }) {
  return useQuery({
    queryKey: teacherKeys.students(id, q),
    queryFn: ({ signal }) => teacherApi.students(id, q, signal),
    placeholderData: keepPreviousData,
  });
}

export function useTeacherGroups() {
  return useQuery({
    queryKey: teacherKeys.groups(),
    queryFn: ({ signal }) => teacherApi.groups(signal),
    staleTime: 60_000,
  });
}

export function useToday(until: string) {
  return useQuery({
    queryKey: teacherKeys.today(),
    queryFn: ({ signal }) => teacherApi.today(until, signal),
    refetchInterval: 30_000,
  });
}

export function useTest(id: string) {
  return useQuery({
    queryKey: teacherKeys.test(id),
    queryFn: ({ signal }) => teacherApi.test(id, signal),
    enabled: !!id,
  });
}

export function useQuestions(testId: string) {
  return useQuery({
    queryKey: teacherKeys.questions(testId),
    queryFn: ({ signal }) => teacherApi.questions(testId, signal),
  });
}

export function usePreview(testId: string) {
  return useQuery({
    queryKey: teacherKeys.preview(testId),
    queryFn: ({ signal }) => teacherApi.preview(testId, signal),
    gcTime: 0,
  });
}

/** Request body from a loaded test (all settings), with optional overrides. */
/**
 * The editable settings of a test. The API leaves out fields that are null, so every nullable one is normalised
 * here: a missing `questionsPerAttempt` used to arrive as `undefined`, showed "NaN" and blocked every save.
 */
export function toSaveTest(test: Test, patch: Partial<SaveTestRequest> = {}): SaveTestRequest {
  return {
    title: test.title,
    availableFrom: test.availableFrom,
    availableUntil: test.availableUntil,
    durationMinutes: test.durationMinutes,
    language: test.language,
    description: test.description ?? null,
    instructions: test.instructions ?? null,
    maxAttempts: test.maxAttempts,
    shuffleQuestions: test.shuffleQuestions,
    shuffleOptions: test.shuffleOptions,
    questionsPerAttempt: test.questionsPerAttempt ?? null,
    navigationMode: test.navigationMode,
    resultVisibility: test.resultVisibility,
    passingPercent: test.passingPercent,
    antiCheat: test.antiCheat,
    accessCode: null,
    removeAccessCode: false,
    rowVersion: test.rowVersion,
    kind: test.kind,
    requireSession: test.requireSession,
    allowedNetworkIds: test.allowedNetworkIds ?? null,
    appealWindowDays: test.appealWindowDays,
    ...patch,
  };
}

/** Settings for a brand-new test: safe defaults from the spec (starts tomorrow 09:00 local, open 2 hours). */
export function newTestRequest(
  title: string,
  fromIso: string,
  untilIso: string,
  language: Language = "en",
): SaveTestRequest {
  return {
    title,
    availableFrom: fromIso,
    availableUntil: untilIso,
    durationMinutes: 45,
    language,
    description: null,
    instructions: null,
    maxAttempts: 1,
    shuffleQuestions: true,
    shuffleOptions: true,
    questionsPerAttempt: null,
    navigationMode: "Free",
    resultVisibility: "ScoreOnly",
    passingPercent: 50,
    antiCheat: {
      violationMode: "TerminateImmediately",
      maxWarnings: 1,
      requireFullscreen: true,
      blurToleranceMs: 1500,
      blockClipboard: true,
      blockExtendedDisplay: false,
      heartbeatTimeoutSeconds: 20,
      showViolationRulesBeforeStart: true,
    },
    accessCode: null,
    removeAccessCode: false,
    kind: "Exam",
    requireSession: false,
    allowedNetworkIds: null,
    appealWindowDays: null,
  };
}
