import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api, buildUrl } from "@/lib/api";
import type { Language } from "@/lib/preferences";

/* Types mirror the backend DTOs (ApecShield.Application/Features/Admin/*). Responses of the minimal-API
   result helpers have no schema in the OpenAPI document, so they are written by hand like the auth ones. */

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number };

export type StaffRole = "Teacher" | "Student";

export type AdminUser = {
  id: string;
  userName: string;
  fullName: string;
  role: "Admin" | StaffRole;
  preferredLanguage: Language;
  isActive: boolean;
  isLockedOut: boolean;
  mfaEnabled: boolean;
  mustChangePassword: boolean;
  groupId: string | null;
  groupName: string | null;
  createdAt: string;
  lastLoginAt: string | null;
  isMinor?: boolean;
  guardianConsentOnFile?: boolean;
  canSignIn?: boolean;
};

export type UserListQuery = {
  role?: StaffRole | undefined;
  groupId?: string | undefined;
  isActive?: boolean | undefined;
  isLockedOut?: boolean | undefined;
  search?: string | undefined;
  /** name | lastLogin | created, "-" prefix for descending. */
  sort?: string | undefined;
  page: number;
  pageSize: number;
};

export type CreateUserRequest = {
  role: StaffRole;
  fullName: string;
  userName: string | null;
  preferredLanguage: Language;
  groupId: string | null;
  isMinor: boolean;
};
export type UpdateUserRequest = {
  fullName: string;
  preferredLanguage: Language;
  groupId: string | null;
  isMinor: boolean | null;
};
/** The only responses that carry a temporary password; never stored in the query cache. */
export type CreatedUserResponse = { user: AdminUser; temporaryPassword: string };
export type ResetPasswordResponse = { temporaryPassword: string };

export type Group = { id: string; name: string; admissionYear: number; isArchived: boolean; memberCount: number };
export type GroupMember = { studentId: string; userName: string; fullName: string };
export type GroupDetails = { group: Group; members: GroupMember[] };
export type SaveGroupRequest = { name: string; admissionYear: number };

export type AdminOverview = {
  teachers: number;
  students: number;
  inactiveUsers: number;
  lockedOutUsers: number;
  activeAttempts: number;
  aiJobsQueued: number;
  aiJobsProcessing: number;
  aiJobsFailedLast24Hours: number;
  generatedAt: string;
  missingBusinessDetails?: string[] | null;
  minorsWithoutGuardianConsent?: number;
};

export type AuditEntry = {
  id: number;
  actorId: string | null;
  actorUserName: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  at: string;
  detailsJson: string | null;
};
export type AuditQuery = {
  actorId?: string | undefined;
  action?: string | undefined;
  from?: string | undefined;
  to?: string | undefined;
  page: number;
  pageSize: number;
};

export type AdminModule = {
  id: string;
  subjectName: string;
  code: string;
  isArchived: boolean;
  ownerTeacherId: string;
  ownerFullName: string;
  ownerUserName: string;
  semesterName: string;
  createdAt: string;
};
export type AdminModuleQuery = {
  search?: string | undefined;
  includeArchived?: boolean;
  page: number;
  pageSize: number;
};

export type ImportRow = {
  rowNumber: number;
  fullName: string;
  groupName: string | null;
  preferredLanguage: string;
  suggestedUserName: string;
  errors: string[];
  isMinor: boolean;
};
export type ImportPreview = {
  importId: string;
  totalRows: number;
  validRows: number;
  rows: ImportRow[];
  newGroups: string[];
};
export type ImportResult = { created: number; slipToken: string; slipExpiresAt: string };

export const adminKeys = {
  all: ["admin"] as const,
  overview: () => [...adminKeys.all, "overview"] as const,
  users: (query: UserListQuery) => [...adminKeys.all, "users", query] as const,
  usersAll: () => [...adminKeys.all, "users"] as const,
  groups: (includeArchived: boolean) => [...adminKeys.all, "groups", { includeArchived }] as const,
  groupsAll: () => [...adminKeys.all, "groups"] as const,
  group: (id: string) => [...adminKeys.all, "group", id] as const,
  audit: (query: AuditQuery) => [...adminKeys.all, "audit", query] as const,
  modules: (query: AdminModuleQuery) => [...adminKeys.all, "modules", query] as const,
  modulesAll: () => [...adminKeys.all, "modules"] as const,
};

const id = encodeURIComponent;

export const adminApi = {
  overview: (signal?: AbortSignal) => api<AdminOverview>("/admin/overview", { signal }),
  users: (
    { role, groupId, isActive, isLockedOut, search, sort, page, pageSize }: UserListQuery,
    signal?: AbortSignal,
  ) =>
    api<Paged<AdminUser>>("/admin/users", {
      signal,
      query: { role, groupId, isActive, isLockedOut, search, sort, page, pageSize },
    }),
  suggestUserName: (fullName: string, signal?: AbortSignal) =>
    api<{ userName: string }>("/admin/users/suggest-username", { query: { fullName }, signal }),
  createUser: (body: CreateUserRequest) => api<CreatedUserResponse>("/admin/users", { method: "POST", body }),
  updateUser: (userId: string, body: UpdateUserRequest) =>
    api<AdminUser>(`/admin/users/${id(userId)}`, { method: "PATCH", body }),
  deactivate: (userId: string) => api(`/admin/users/${id(userId)}/deactivate`, { method: "POST" }),
  reactivate: (userId: string) => api(`/admin/users/${id(userId)}/reactivate`, { method: "POST" }),
  unlock: (userId: string) => api(`/admin/users/${id(userId)}/unlock`, { method: "POST" }),
  resetMfa: (userId: string, reason: string) =>
    api(`/admin/users/${id(userId)}/reset-mfa`, { method: "POST", body: { reason } }),
  resetPassword: (userId: string) =>
    api<ResetPasswordResponse>(`/admin/users/${id(userId)}/reset-password`, { method: "POST" }),

  groups: (includeArchived: boolean, signal?: AbortSignal) =>
    api<Group[]>("/admin/groups", { query: { includeArchived }, signal }),
  group: (groupId: string, signal?: AbortSignal) => api<GroupDetails>(`/admin/groups/${id(groupId)}`, { signal }),
  createGroup: (body: SaveGroupRequest) => api<Group>("/admin/groups", { method: "POST", body }),
  updateGroup: (groupId: string, body: SaveGroupRequest) =>
    api<Group>(`/admin/groups/${id(groupId)}`, { method: "PUT", body }),
  archiveGroup: (groupId: string) => api(`/admin/groups/${id(groupId)}/archive`, { method: "POST" }),
  addMembers: (groupId: string, studentIds: string[]) =>
    api<Group>(`/admin/groups/${id(groupId)}/members`, { method: "POST", body: { studentIds } }),
  removeMembers: (groupId: string, studentIds: string[]) =>
    api<Group>(`/admin/groups/${id(groupId)}/members/remove`, { method: "POST", body: { studentIds } }),

  audit: ({ actorId, action, from, to, page, pageSize }: AuditQuery, signal?: AbortSignal) =>
    api<Paged<AuditEntry>>("/admin/audit-log", { signal, query: { actorId, action, from, to, page, pageSize } }),
  /** Server-side CSV; a plain link keeps the download streaming and out of JS memory. */
  auditExportUrl: ({ actorId, action, from, to }: Omit<AuditQuery, "page" | "pageSize">) =>
    buildUrl("/admin/audit-log/export", { actorId, action, from, to }),

  modules: ({ search, includeArchived, page, pageSize }: AdminModuleQuery, signal?: AbortSignal) =>
    api<Paged<AdminModule>>("/admin/modules", { signal, query: { search, includeArchived, page, pageSize } }),
  transferModule: (moduleId: string, newTeacherId: string, reason: string) =>
    api(`/admin/modules/${id(moduleId)}/transfer`, { method: "POST", body: { newTeacherId, reason } }),

  previewImport: (file: File) => {
    const form = new FormData();
    form.append("file", file);
    return api<ImportPreview>("/admin/students/import", { method: "POST", body: form });
  },
  confirmImport: (importId: string, slipLanguage: Language) =>
    api<ImportResult>(`/admin/students/import/${id(importId)}/confirm`, {
      method: "POST",
      query: { slipLanguage },
    }),
  /** One-time link: the server deletes the slip after the first download or after 10 minutes. */
  slipUrl: (token: string) => buildUrl(`/admin/students/import/slips/${id(token)}`),
};

export function useOverview() {
  return useQuery({ queryKey: adminKeys.overview(), queryFn: ({ signal }) => adminApi.overview(signal) });
}

export function useUsers(query: UserListQuery) {
  return useQuery({
    queryKey: adminKeys.users(query),
    queryFn: ({ signal }) => adminApi.users(query, signal),
    placeholderData: keepPreviousData,
  });
}

export function useGroups(includeArchived = false) {
  return useQuery({
    queryKey: adminKeys.groups(includeArchived),
    queryFn: ({ signal }) => adminApi.groups(includeArchived, signal),
    staleTime: 60_000,
  });
}

export function useGroup(groupId: string | null) {
  return useQuery({
    queryKey: adminKeys.group(groupId ?? ""),
    queryFn: ({ signal }) => adminApi.group(groupId ?? "", signal),
    enabled: !!groupId,
  });
}

export function useAudit(query: AuditQuery) {
  return useQuery({
    queryKey: adminKeys.audit(query),
    queryFn: ({ signal }) => adminApi.audit(query, signal),
    placeholderData: keepPreviousData,
  });
}

export function useAdminModules(query: AdminModuleQuery) {
  return useQuery({
    queryKey: adminKeys.modules(query),
    queryFn: ({ signal }) => adminApi.modules(query, signal),
    placeholderData: keepPreviousData,
  });
}

/** Invalidates user lists and the overview after any account change. */
export function useInvalidateUsers() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: adminKeys.usersAll() }),
      queryClient.invalidateQueries({ queryKey: adminKeys.overview() }),
      queryClient.invalidateQueries({ queryKey: adminKeys.groupsAll() }),
    ]);
}

/**
 * Mutations returning a temporary password: `gcTime: 0` so the result leaves memory as soon as the
 * component unmounts, and the password never enters a query cache.
 */
export function useCreateUser() {
  const invalidate = useInvalidateUsers();
  return useMutation({ mutationFn: adminApi.createUser, gcTime: 0, onSuccess: () => void invalidate() });
}

export function useResetPassword() {
  const invalidate = useInvalidateUsers();
  return useMutation({ mutationFn: adminApi.resetPassword, gcTime: 0, onSuccess: () => void invalidate() });
}
