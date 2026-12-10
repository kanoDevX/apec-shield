import { useQuery } from "@tanstack/react-query";

import { type LegalKind, settingsApi, settingsKeys } from "@/features/settings/api";
import { api } from "@/lib/api";
import type { Language } from "@/lib/preferences";

/* Public legal pages, privacy self-service and guardian consents (ТЗ 12). Mirrors ApecShield.Application/Features/Compliance. */

export type CookieCategory = "StrictlyNecessary" | "Functional" | "Analytics";
export type CookieEntry = { name: string; purpose: string; lifetime: string; category: CookieCategory };
export type BrowserStorageEntry = { key: string; purpose: string; lifetime: string };
export type CookieRegistry = {
  cookies: CookieEntry[];
  browserStorage: BrowserStorageEntry[];
  consentBannerRequired: boolean;
};

export type MyDataRequest = {
  id: string;
  kind: "Export" | "Erase";
  status: "Pending" | "Completed" | "Restricted" | "Rejected";
  requestedAt: string;
  processedAt: string | null;
  note: string | null;
  downloadAvailable: boolean;
  downloadExpiresAt: string | null;
  dueAt: string;
};

export type GuardianConsent = {
  studentId: string;
  fullName: string;
  userName: string;
  groupName: string | null;
  isMinor: boolean;
  consentOnFile: boolean;
  documentRef: string | null;
  recordedAt: string | null;
  revokedAt: string | null;
  revokeReason: string | null;
};
export type GuardianImportResult = { recorded: number; errors: { rowNumber: number; code: string }[] };

export const legalKeys = {
  registry: () => ["legal", "registry"] as const,
  thirdParty: () => ["legal", "third-party"] as const,
  myRequests: () => ["me", "data-requests"] as const,
  guardians: () => ["admin", "guardian-consents"] as const,
};

export const legalApi = {
  registry: () => api<CookieRegistry>("/legal/cookies/registry"),
  thirdParty: async () => (await api<Response>("/legal/third-party", { raw: true })).text(),
  myRequests: () => api<MyDataRequest[]>("/me/data-requests"),
  createRequest: (kind: "Export" | "Erase", note: string | null) =>
    api<MyDataRequest>("/me/data-requests", { method: "POST", body: { kind, note } }),
  guardiansMissing: () => api<GuardianConsent[]>("/admin/guardian-consents/missing"),
  guardian: (studentId: string) => api<GuardianConsent>(`/admin/guardian-consents/${studentId}`),
  recordGuardian: (studentId: string, documentRef: string) =>
    api<GuardianConsent>(`/admin/guardian-consents/${studentId}`, { method: "PUT", body: { documentRef } }),
  revokeGuardian: (studentId: string, reason: string) =>
    api<GuardianConsent>(`/admin/guardian-consents/${studentId}/revoke`, { method: "POST", body: { reason } }),
  importGuardians: (file: File) => {
    const form = new FormData();
    form.append("file", file);
    return api<GuardianImportResult>("/admin/guardian-consents/import", { method: "POST", body: form });
  },
  unsubscribe: (token: string) =>
    api<Response>("/email/unsubscribe", { method: "POST", query: { t: token }, raw: true }),
};

export function useLegalDocument(kind: LegalKind, lang: Language, version: number | null) {
  return useQuery({
    queryKey: settingsKeys.publicLegal(kind, lang, version),
    queryFn: () => settingsApi.publicLegal(kind, lang, version),
    retry: false,
  });
}

export function useLegalVersions(kind: LegalKind) {
  return useQuery({
    queryKey: settingsKeys.legalVersions(kind),
    queryFn: () => settingsApi.legalVersions(kind),
    retry: false,
  });
}

export const PATH_KIND: Record<string, LegalKind> = { "/privacy": "Privacy", "/terms": "Terms", "/cookies": "Cookies" };
