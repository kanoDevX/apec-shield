import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api, ensureCsrf, isApiError } from "@/lib/api";
import type { Language } from "@/lib/preferences";

import { markSessionRenewed } from "./session";

/**
 * Auth contracts (backend `Features/Auth`). The OpenAPI document has no response schemas for these
 * minimal-API results, so they are written by hand; request bodies match `api-types.ts`.
 */
export type Role = "Admin" | "Teacher" | "Student";
export type LoginStatus = "Ok" | "MfaRequired" | "MfaEnrollmentRequired" | "PasswordChangeRequired";
export type SessionScope = "Full" | "PasswordChange" | "MfaEnroll";

export type AuthUser = {
  id: string;
  userName: string;
  fullName: string;
  role: Role;
  preferredLanguage: Language;
  mfaEnabled: boolean;
};

export type LoginResponse = { status: LoginStatus; user?: AuthUser | null };
export type MeResponse = { user: AuthUser; college: { name: string; timeZone: string }; scope: SessionScope };
export type MfaSetupResponse = { sharedKey: string; otpauthUri: string };
export type MfaEnableResponse = { recoveryCodes: string[]; user: AuthUser };

export const authKeys = {
  all: ["auth"] as const,
  me: () => [...authKeys.all, "me"] as const,
  setupStatus: () => [...authKeys.all, "setup-status"] as const,
};

export const authApi = {
  me: (signal?: AbortSignal) => api<MeResponse>("/auth/me", { signal }),
  login: (body: { userName: string; password: string }) => api<LoginResponse>("/auth/login", { method: "POST", body }),
  verifyMfa: (body: { code?: string | null; recoveryCode?: string | null }) =>
    api<LoginResponse>("/auth/mfa/verify", { method: "POST", body }),
  beginMfaSetup: () => api<MfaSetupResponse>("/auth/mfa/setup", { method: "POST" }),
  enableMfa: (body: { code: string }) => api<MfaEnableResponse>("/auth/mfa/enable", { method: "POST", body }),
  changePassword: (body: { currentPassword: string; newPassword: string }) =>
    api<LoginResponse>("/auth/change-password", { method: "POST", body }),
  logout: () => api("/auth/logout", { method: "POST" }),
  updatePreferences: (body: { preferredLanguage: Language }) => api("/auth/me/preferences", { method: "PATCH", body }),
  setupStatus: () => api<{ setupRequired: boolean }>("/setup/status"),
  setupAdmin: (body: {
    bootstrapSecret: string;
    userName: string;
    fullName: string;
    password: string;
    preferredLanguage: Language;
  }) => api("/setup/admin", { method: "POST", body }),
};

/** `GET /auth/me`, cached. A 401 resolves to `null` (signed out) instead of an error. */
export function useMe(options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: authKeys.me(),
    queryFn: async ({ signal }) => {
      try {
        return await authApi.me(signal);
      } catch (error) {
        if (isApiError(error) && error.status === 401) return null;
        throw error;
      }
    },
    staleTime: 5 * 60_000,
    retry: false,
    enabled: options.enabled ?? true,
  });
}

export function useSetupStatus() {
  return useQuery({ queryKey: authKeys.setupStatus(), queryFn: authApi.setupStatus, staleTime: 60_000, retry: false });
}

/** After login/logout the anti-forgery token is re-issued and the cached user is reloaded. */
async function afterSessionChange(queryClient: ReturnType<typeof useQueryClient>) {
  markSessionRenewed();
  await ensureCsrf(true);
  await queryClient.invalidateQueries({ queryKey: authKeys.me() });
}

export function useLogin() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: authApi.login,
    onSuccess: () => afterSessionChange(queryClient),
  });
}

export function useVerifyMfa() {
  const queryClient = useQueryClient();
  return useMutation({ mutationFn: authApi.verifyMfa, onSuccess: () => afterSessionChange(queryClient) });
}

export function useChangePassword() {
  const queryClient = useQueryClient();
  return useMutation({ mutationFn: authApi.changePassword, onSuccess: () => afterSessionChange(queryClient) });
}

export function useEnableMfa() {
  // The new session is written by the server; the cached user is refreshed when the user continues.
  return useMutation({ mutationFn: authApi.enableMfa });
}

export function useLogout() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: authApi.logout,
    onSettled: async () => {
      queryClient.clear();
      await ensureCsrf(true);
    },
  });
}

export function useUpdatePreferences() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: authApi.updatePreferences,
    onSuccess: (_data, vars) => {
      queryClient.setQueryData<MeResponse | null>(authKeys.me(), (me) =>
        me ? { ...me, user: { ...me.user, preferredLanguage: vars.preferredLanguage } } : me,
      );
    },
  });
}
