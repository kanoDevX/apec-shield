import { useQuery } from "@tanstack/react-query";
import type { QuestionAnswer } from "@/features/exam/api";
import type { ReviewKey, ReviewOption } from "./review";

import { api } from "@/lib/api";
import type { Language } from "@/lib/preferences";

/* Mirrors of ApecShield.Application/Features/{Exam,StudentResults,Gradebook} student DTOs. */

export type StudentTestState =
  "Upcoming" | "Available" | "InProgress" | "ResumeAllowed" | "Completed" | "Terminated" | "Missed";

export type TestKind = "Exam" | "Quiz" | "Practice";
export type NavigationMode = "Free" | "Linear";
export type ViolationMode = "TerminateImmediately" | "WarnThenTerminate";
export type ViolationType =
  | "TabHidden"
  | "WindowBlur"
  | "FullscreenExit"
  | "PageUnload"
  | "MultipleSessions"
  | "HeartbeatLost"
  | "ExtendedDisplay"
  | "BlockedShortcut"
  | "ClipboardAttempt"
  | "ClientTampering"
  | "DevToolsSuspected"
  | "BriefFocusLoss"
  | "NetworkNotAllowed"
  | "NetworkChanged"
  | "AnswerTooFast"
  | "UnservedQuestionAnswer"
  | "ClockDrift";

export type ExamRules = {
  violationMode: ViolationMode;
  maxWarnings: number;
  requireFullscreen: boolean;
  blurToleranceMs: number;
  blockClipboard: boolean;
  blockExtendedDisplay: boolean;
  heartbeatTimeoutSeconds: number;
  heartbeatIntervalSeconds: number;
  mustAcknowledgeRules: boolean;
  endingActions: ViolationType[];
  kind?: TestKind;
};

export type StudentTestSummary = {
  id: string;
  moduleId: string;
  moduleName: string;
  title: string;
  language: Language;
  durationMinutes: number;
  availableFrom: string;
  availableUntil: string;
  state: StudentTestState;
  attemptsUsed: number;
  attemptsAllowed: number;
  activeAttemptId: string | null;
  kind?: TestKind;
};

export type StudentTestDetails = {
  id: string;
  moduleName: string;
  title: string;
  description: string | null;
  instructions: string | null;
  language: Language;
  durationMinutes: number;
  availableFrom: string;
  availableUntil: string;
  questionCount: number;
  navigationMode: NavigationMode;
  requiresAccessCode: boolean;
  state: StudentTestState;
  attemptsUsed: number;
  attemptsAllowed: number;
  activeAttemptId: string | null;
  rules: ExamRules;
  kind?: TestKind;
  requiresSession?: boolean;
};

export type Eligibility = {
  eligible: boolean;
  failures: string[];
  kind: TestKind;
  requiresAccessCode: boolean;
  requiresSession: boolean;
  availableFrom: string;
  availableUntil: string;
  durationMinutes: number;
  attemptsLeft: number | null;
  activeAttemptId: string | null;
};

export type AttemptSession = {
  attemptId: string;
  deadlineAt: string;
  serverNow: string;
  questionCount: number;
  navigationMode: NavigationMode;
  antiCheat: ExamRules;
  language: Language;
  watermarkText: string;
  resumed: boolean;
  /** Added by the client for the exam header (not part of the DTO). */
  testTitle?: string;
  /** Added by the client: practice attempts get instant feedback and no lockdown UI. */
  kind?: TestKind;
};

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

export type ResultVisibility = "Hidden" | "ScoreOnly" | "ScoreAndReview";

export type ReviewQuestion = {
  position: number;
  type: string;
  text: string;
  points: number;
  pointsAwarded: number | null;
  isCorrect: boolean | null;
  teacherComment: string | null;
  explanation: string | null;
  yourAnswer: QuestionAnswer | null;
  correctAnswer: ReviewKey | null;
  options: ReviewOption[];
  correctValue?: string | null;
  /** What an appeal names (ТЗ 11). */
  questionId?: string | null;
};

export type StudentResult = {
  attemptId: string;
  testId: string;
  testTitle: string;
  attemptNumber: number;
  status: AttemptStatus;
  visibility: ResultVisibility;
  endedAt: string | null;
  messageCode: string | null;
  gradingPending: boolean;
  score: number | null;
  maxScore: number | null;
  percent: number | null;
  passed: boolean | null;
  reviewAvailable: boolean;
  review: ReviewQuestion[] | null;
  /** Last moment a reviewed question can be appealed (null: appeals off or review hidden). */
  appealClosesAt?: string | null;
};

export type StudentGradebook = {
  modules: {
    moduleId: string;
    subjectName: string;
    code: string;
    semesterName: string;
    items: {
      testId: string;
      title: string;
      weight: number;
      percent: number | null;
      letter: string | null;
      publishedAt: string;
    }[];
    final: { percent: number; letter: string; gpa: number; traditional: number } | null;
  }[];
};

export type ClientInfo = {
  screenWidth: number | null;
  screenHeight: number | null;
  extendedDisplay: boolean | null;
  timeZone: string | null;
};

export const studentKeys = {
  all: ["student"] as const,
  tests: () => [...studentKeys.all, "tests"] as const,
  test: (id: string) => [...studentKeys.all, "test", id] as const,
  eligibility: (id: string) => [...studentKeys.all, "eligibility", id] as const,
  result: (id: string) => [...studentKeys.all, "result", id] as const,
  gradebook: () => [...studentKeys.all, "gradebook"] as const,
};

export const studentApi = {
  tests: () => api<StudentTestSummary[]>("/me/tests"),
  test: (id: string) => api<StudentTestDetails>(`/me/tests/${id}`),
  eligibility: (id: string) => api<Eligibility>(`/me/tests/${id}/eligibility`),
  start: (id: string, body: { accessCode: string | null; clientInfo: ClientInfo }) =>
    api<AttemptSession>(`/me/tests/${id}/attempts`, { method: "POST", body }),
  result: (attemptId: string) => api<StudentResult>(`/me/attempts/${attemptId}/result`),
  gradebook: () => api<StudentGradebook>("/me/gradebook"),
};

export function useMyTests() {
  return useQuery({ queryKey: studentKeys.tests(), queryFn: studentApi.tests, refetchInterval: 60_000 });
}

export function useStudentTest(id: string) {
  return useQuery({ queryKey: studentKeys.test(id), queryFn: () => studentApi.test(id), enabled: !!id });
}

export function useEligibility(id: string) {
  return useQuery({ queryKey: studentKeys.eligibility(id), queryFn: () => studentApi.eligibility(id) });
}

export function useStudentResult(attemptId: string) {
  return useQuery({ queryKey: studentKeys.result(attemptId), queryFn: () => studentApi.result(attemptId) });
}

export function useMyGradebook() {
  return useQuery({ queryKey: studentKeys.gradebook(), queryFn: studentApi.gradebook, retry: false });
}

/*
 * The running attempt's start data (rules, deadline, watermark; never question content). Kept in memory and in the
 * history entry of the exam page (`location.state`), so a reload in WarnThenTerminate mode still has the rules.
 */
const sessions = new Map<string, AttemptSession>();

export function rememberSession(session: AttemptSession): void {
  sessions.set(session.attemptId, session);
}

export function recallSession(attemptId: string, historyState?: unknown): AttemptSession | null {
  const fromMemory = sessions.get(attemptId);
  if (fromMemory) return fromMemory;
  const candidate = (historyState as { session?: AttemptSession } | null | undefined)?.session;
  return candidate && candidate.attemptId === attemptId && candidate.antiCheat ? candidate : null;
}

export function forgetSession(attemptId: string): void {
  sessions.delete(attemptId);
}
