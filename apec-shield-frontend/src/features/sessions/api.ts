import { keepPreviousData, useQuery } from "@tanstack/react-query";

import type { AttemptStatus } from "@/features/student/api";
import type { AntiCheatSettings, ResultVisibility, TestKind } from "@/features/teacher/api";
import { api } from "@/lib/api";

// ---------- types (sessions , networks , overrides/accommodations , kinds) ----------

export type ExamSessionStatus = "Lobby" | "Running" | "Closed";
export type LateJoinTimeMode = "FromSessionStart" | "FromOwnStart";

export type SessionParticipant = {
  studentId: string;
  fullName: string;
  userName: string;
  joinedAt: string;
  kicked: boolean;
  attemptId: string | null;
  attemptStatus: AttemptStatus | null;
};

export type ExamSession = {
  id: string;
  testId: string;
  room: string;
  status: ExamSessionStatus;
  isPaused: boolean;
  lateJoinCutoffMinutes: number;
  lateJoinTimeMode: LateJoinTimeMode;
  startedAt: string | null;
  closedAt: string | null;
  createdAt: string;
  participants: SessionParticipant[];
};

export type CreateSession = {
  room: string;
  lateJoinCutoffMinutes: number;
  requireSession: boolean;
  lateJoinTimeMode: LateJoinTimeMode;
};

export type SessionPin = { pin: string; validUntil: string; stepSeconds: number };
export type SessionStartResult = {
  session: ExamSession;
  started: number;
  skipped: { studentId: string; code: string }[];
};

export type StudentSession = {
  sessionId: string;
  testId: string;
  testTitle: string;
  room: string;
  status: ExamSessionStatus;
  isPaused: boolean;
  startedAt: string | null;
  attemptId: string | null;
};

export type Network = { id: string; name: string; cidrs?: string[] };

export type KindPreset = {
  kind: TestKind;
  antiCheat: AntiCheatSettings;
  maxAttempts: number;
  resultVisibility: ResultVisibility;
  allowsSessionsAndNetworks: boolean;
};

export type TestOverride = {
  id: string;
  studentId: string | null;
  studentName: string | null;
  groupId: string | null;
  groupName: string | null;
  availableFrom: string | null;
  availableUntil: string | null;
  durationMinutes: number | null;
  extraAttempts: number | null;
  reason: string;
  createdAt: string;
};

export type SaveOverride = {
  reason: string;
  studentId: string | null;
  groupId: string | null;
  availableFrom: string | null;
  availableUntil: string | null;
  durationMinutes: number | null;
  extraAttempts: number | null;
};

export type StudentTerms = {
  studentId: string;
  fullName: string;
  userName: string;
  groupName: string | null;
  availableFrom: string;
  availableUntil: string;
  durationMinutes: number;
  maxAttempts: number;
  timeMultiplier: number;
  accommodationMinutes: number;
  hasOverride: boolean;
  adjustment: string | null;
};

export type Accommodation = {
  studentId: string;
  fullName: string;
  userName: string;
  timeMultiplier: number | null;
  extraMinutes: number | null;
  note: string | null;
  updatedAt: string;
};

export type SaveAccommodation = { timeMultiplier: number | null; extraMinutes: number | null; note: string | null };

export const ACCOMMODATION_LIMITS = { minMultiplier: 1, maxMultiplier: 3, maxExtraMinutes: 240 } as const;
export const MAX_EXTRA_ATTEMPTS = 10;
export const PIN_LENGTH = 6;

// ---------- calls ----------

const sessionsBase = (testId: string) => `/tests/${testId}/sessions`;

export const sessionKeys = {
  all: ["sessions"] as const,
  list: (testId: string) => [...sessionKeys.all, "list", testId] as const,
  session: (testId: string, id: string) => [...sessionKeys.all, "session", testId, id] as const,
  pin: (testId: string, id: string) => [...sessionKeys.all, "pin", testId, id] as const,
  mine: (id: string) => [...sessionKeys.all, "mine", id] as const,
  overrides: (testId: string) => [...sessionKeys.all, "overrides", testId] as const,
  terms: (testId: string) => [...sessionKeys.all, "terms", testId] as const,
  presets: () => [...sessionKeys.all, "presets"] as const,
  networks: () => [...sessionKeys.all, "networks"] as const,
  accommodations: () => [...sessionKeys.all, "accommodations"] as const,
};

export const sessionsApi = {
  list: (testId: string) => api<ExamSession[]>(sessionsBase(testId)),
  get: (testId: string, id: string) => api<ExamSession>(`${sessionsBase(testId)}/${id}`),
  create: (testId: string, body: CreateSession) => api<ExamSession>(sessionsBase(testId), { method: "POST", body }),
  pin: (testId: string, id: string) => api<SessionPin>(`${sessionsBase(testId)}/${id}/pin`),
  start: (testId: string, id: string) =>
    api<SessionStartResult>(`${sessionsBase(testId)}/${id}/start`, { method: "POST" }),
  pause: (testId: string, id: string, reason?: string) =>
    api<ExamSession>(`${sessionsBase(testId)}/${id}/pause`, { method: "POST", body: reason ? { reason } : undefined }),
  resume: (testId: string, id: string) => api<ExamSession>(`${sessionsBase(testId)}/${id}/resume`, { method: "POST" }),
  close: (testId: string, id: string) => api<ExamSession>(`${sessionsBase(testId)}/${id}/close`, { method: "POST" }),
  kick: (testId: string, id: string, studentId: string) =>
    api(`${sessionsBase(testId)}/${id}/participants/${studentId}`, { method: "DELETE" }),

  // student
  join: (pin: string) => api<StudentSession>("/me/sessions/join", { method: "POST", body: { pin } }),
  mine: (id: string) => api<StudentSession>(`/me/sessions/${id}`),

  // overrides & terms
  overrides: (testId: string) => api<TestOverride[]>(`/tests/${testId}/overrides`),
  createOverride: (testId: string, body: SaveOverride) =>
    api<TestOverride>(`/tests/${testId}/overrides`, { method: "POST", body }),
  updateOverride: (testId: string, id: string, body: SaveOverride) =>
    api<TestOverride>(`/tests/${testId}/overrides/${id}`, { method: "PUT", body }),
  deleteOverride: (testId: string, id: string) => api(`/tests/${testId}/overrides/${id}`, { method: "DELETE" }),
  terms: (testId: string) => api<StudentTerms[]>(`/tests/${testId}/terms`),

  presets: () => api<KindPreset[]>("/tests/kind-presets"),
  networks: () => api<Network[]>("/networks"),

  // admin
  accommodations: () => api<Accommodation[]>("/admin/accommodations"),
  saveAccommodation: (studentId: string, body: SaveAccommodation) =>
    api<Accommodation>(`/admin/students/${studentId}/accommodation`, { method: "PUT", body }),
  deleteAccommodation: (studentId: string) => api(`/admin/students/${studentId}/accommodation`, { method: "DELETE" }),
};

export function useSession(testId: string, id: string, live = true) {
  return useQuery({
    queryKey: sessionKeys.session(testId, id),
    queryFn: () => sessionsApi.get(testId, id),
    // The lobby list is short; a 2-second poll keeps it current without a second hub.
    refetchInterval: live ? 2000 : false,
    placeholderData: keepPreviousData,
  });
}

export function useTerms(testId: string, enabled = true) {
  return useQuery({
    queryKey: sessionKeys.terms(testId),
    queryFn: () => sessionsApi.terms(testId),
    enabled: enabled && !!testId,
    retry: false,
  });
}

export function useKindPresets() {
  return useQuery({ queryKey: sessionKeys.presets(), queryFn: sessionsApi.presets, staleTime: Infinity });
}

export function useNetworks(enabled = true) {
  return useQuery({ queryKey: sessionKeys.networks(), queryFn: sessionsApi.networks, enabled, retry: false });
}

// ---------- pure helpers ----------

/** Minutes a student really gets: duration × multiplier + extra minutes (rounded up, like the server). */
export function effectiveMinutes(duration: number, multiplier = 1, extra = 0): number {
  return Math.ceil(duration * multiplier) + extra;
}

/** "+50 % time" style label for a multiplier and extra minutes; null when nothing changes. */
export function timeBadge(multiplier: number, extraMinutes: number): { percent: number; minutes: number } | null {
  const percent = Math.round((multiplier - 1) * 100);
  if (percent <= 0 && extraMinutes <= 0) return null;
  return { percent: Math.max(percent, 0), minutes: Math.max(extraMinutes, 0) };
}

/** Seconds left of a PIN step (0…step), from the server's validity time. */
export function pinSecondsLeft(validUntil: string, now: number): number {
  return Math.max(0, Math.ceil((Date.parse(validUntil) - now) / 1000));
}

/** Students in the lobby (joined and not removed). */
export function activeParticipants(session: ExamSession): SessionParticipant[] {
  return session.participants.filter((p) => !p.kicked);
}
