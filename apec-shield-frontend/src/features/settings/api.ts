import { useQuery } from "@tanstack/react-query";

import type { GradeBand, GradingScale } from "@/features/records/api";
import type { FeatureName } from "@/features/shared/features";
import { api } from "@/lib/api";
import type { Language } from "@/lib/preferences";

/* Mirrors of ApecShield.Application/Features/{Settings,Academic,Networks,Compliance}. */

export type SettingKind = "Text" | "Number" | "Boolean" | "Id" | "TimeZone" | "Email" | "Bin";
export type Setting = {
  key: string;
  kind: SettingKind;
  value: string;
  default: string;
  isDefault: boolean;
  isPublic: boolean;
  updatedAt: string | null;
};
export type FeatureFlag = { name: FeatureName; enabled: boolean; default: boolean; updatedAt: string | null };

export type SemesterTerm = "Autumn" | "Spring";
export type Semester = {
  id: string;
  academicYearId: string;
  academicYearName: string;
  term: SemesterTerm;
  name: string;
  startsOn: string;
  endsOn: string;
  isArchived: boolean;
  archivedAt: string | null;
  isCurrent: boolean;
  moduleCount: number;
};
export type AcademicYear = { id: string; name: string; startsOn: string; endsOn: string; semesters: Semester[] };

export type Network = { id: string; name: string; cidrs: string[]; testCount: number };

export type LegalKind = "Privacy" | "Terms" | "Cookies";
export const LEGAL_KINDS: readonly LegalKind[] = ["Privacy", "Terms", "Cookies"];
export type LegalDocument = {
  kind: LegalKind;
  version: number;
  language: Language;
  title: string;
  body: string;
  updatedAt: string;
  publishedAt: string | null;
  isCurrent: boolean;
  bodyMarkdown: string | null;
  needsLegalReview: boolean;
  reviewNotice: string | null;
};
export type LegalVersion = { version: number; publishedAt: string; languages: Language[]; isCurrent: boolean };

export type ConsentDocumentStatus = {
  kind: LegalKind;
  currentVersion: number;
  acceptedVersion: number | null;
  acceptedAt: string | null;
  required: boolean;
};
export type ConsentStatus = {
  currentVersion: number;
  acceptedVersion: number | null;
  acceptedAt: string | null;
  required: boolean;
  documents: ConsentDocumentStatus[];
};

export type DataRequestKind = "Export" | "Erase";
export type DataRequestStatus = "Pending" | "Completed" | "Restricted" | "Rejected";
export type DataRequest = {
  id: string;
  userId: string;
  kind: DataRequestKind;
  status: DataRequestStatus;
  requestedAt: string;
  processedAt: string | null;
  note: string | null;
  downloadAvailable: boolean;
  downloadExpiresAt: string | null;
  dueAt: string;
  requestNote?: string | null;
  explanation?: string | null;
};
export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number };

export type PublicInfo = {
  collegeName: string;
  legalName: string;
  address: string;
  bin: string;
  contactEmail: string;
  contactPhone: string;
  dataProtectionContact: string;
  logoFileId: string | null;
  timeZone: string;
  privacyPolicyVersion: number;
  shortName: string;
  dpoName: string;
  dpoEmail: string;
  supportEmail: string;
  termsVersion: number;
};

export const SETTING_KEYS = {
  college: [
    "College.Name",
    "College.ShortName",
    "College.LegalName",
    "College.Address",
    "College.Bin",
    "College.ContactEmail",
    "College.ContactPhone",
    "College.SupportEmail",
    "College.DataProtectionContact",
    "College.DpoName",
    "College.DpoEmail",
    "College.TimeZone",
  ],
  /** Shown on every legal page and in the footer: a warning badge until they are filled. */
  collegeRequired: ["College.Name", "College.LegalName", "College.Address", "College.Bin", "College.ContactEmail"],
  retention: ["Retention.ExamEvidenceYears", "Retention.NotificationDays", "Retention.DeactivatedAccountYears"],
  exam: ["Exam.DefaultHeartbeatTimeout", "Privacy.DataRequestDueWorkingDays"],
  ai: ["Ai.Enabled", "Ai.DailyQuotaPerTeacher"],
  email: ["Email.Enabled"],
} as const;

export const settingsKeys = {
  all: ["settings"] as const,
  settings: () => [...settingsKeys.all, "list"] as const,
  features: () => [...settingsKeys.all, "features"] as const,
  years: () => [...settingsKeys.all, "years"] as const,
  scales: () => [...settingsKeys.all, "scales"] as const,
  networks: () => [...settingsKeys.all, "networks"] as const,
  myIp: () => [...settingsKeys.all, "myIp"] as const,
  legal: (kind: LegalKind) => [...settingsKeys.all, "legal", kind] as const,
  dataRequests: (page: number, status: DataRequestStatus | "") =>
    [...settingsKeys.all, "dataRequests", page, status] as const,
  consent: () => ["consent"] as const,
  publicLegal: (kind: LegalKind, lang: Language, version: number | null) => ["legal", kind, lang, version] as const,
  legalVersions: (kind: LegalKind) => ["legal", kind, "versions"] as const,
  about: () => ["about"] as const,
};

export type EmailTestResult = { sentTo: string; sentAt: string };

export const settingsApi = {
  settings: () => api<Setting[]>("/admin/settings"),
  sendTestEmail: () => api<EmailTestResult>("/admin/settings/email/test", { method: "POST" }),
  saveSetting: (key: string, value: string | null) =>
    api<Setting>(`/admin/settings/${encodeURIComponent(key)}`, { method: "PUT", body: { value } }),
  features: () => api<FeatureFlag[]>("/admin/features"),
  saveFeature: (name: string, enabled: boolean) =>
    api<FeatureFlag>(`/admin/features/${name}`, { method: "PUT", body: { enabled } }),

  years: () => api<AcademicYear[]>("/admin/academic-years"),
  saveYear: (id: string | null, body: { name: string; startsOn: string; endsOn: string }) =>
    id
      ? api<AcademicYear>(`/admin/academic-years/${id}`, { method: "PUT", body })
      : api<AcademicYear>("/admin/academic-years", { method: "POST", body }),
  deleteYear: (id: string) => api(`/admin/academic-years/${id}`, { method: "DELETE" }),
  saveSemester: (
    id: string | null,
    body: { academicYearId: string; term: SemesterTerm; name: string; startsOn: string; endsOn: string },
  ) =>
    id
      ? api<Semester>(`/admin/semesters/${id}`, { method: "PUT", body })
      : api<Semester>("/admin/semesters", { method: "POST", body }),
  deleteSemester: (id: string) => api(`/admin/semesters/${id}`, { method: "DELETE" }),
  archiveSemester: (id: string) =>
    api<{ semesterId: string; archivedModules: number }>(`/admin/semesters/${id}/archive`, { method: "POST" }),

  scales: () => api<GradingScale[]>("/admin/grading-scales"),
  saveScale: (id: string | null, body: { name: string; bands: GradeBand[]; isDefault: boolean }) =>
    id
      ? api<GradingScale>(`/admin/grading-scales/${id}`, { method: "PUT", body })
      : api<GradingScale>("/admin/grading-scales", { method: "POST", body }),
  deleteScale: (id: string) => api(`/admin/grading-scales/${id}`, { method: "DELETE" }),

  networks: () => api<Network[]>("/admin/networks"),
  saveNetwork: (id: string | null, body: { name: string; cidrs: string[] }) =>
    id
      ? api<Network>(`/admin/networks/${id}`, { method: "PUT", body })
      : api<Network>("/admin/networks", { method: "POST", body }),
  deleteNetwork: (id: string) => api(`/admin/networks/${id}`, { method: "DELETE" }),
  myIp: () => api<{ ip: string | null }>("/admin/networks/my-ip"),

  legal: (kind: LegalKind) => api<LegalDocument[]>(`/admin/legal/${kind.toLowerCase()}`),
  saveLegal: (kind: LegalKind, version: number, language: Language, body: { title: string; body: string }) =>
    api<LegalDocument>(`/admin/legal/${kind.toLowerCase()}/${version}/${language}`, { method: "PUT", body }),
  publishLegal: (kind: LegalKind, version: number) =>
    api<LegalVersion>(`/admin/legal/${kind.toLowerCase()}/${version}/publish`, { method: "POST" }),

  dataRequests: (page: number, status: DataRequestStatus | "") =>
    api<Paged<DataRequest>>("/admin/data-requests", {
      query: { page, pageSize: 20, ...(status ? { status } : {}) },
    }),
  processRequest: (id: string) =>
    api<{ request: DataRequest; downloadToken: string | null }>(`/admin/data-requests/${id}/process`, {
      method: "POST",
    }),
  rejectRequest: (id: string, reason: string) =>
    api<DataRequest>(`/admin/data-requests/${id}/reject`, { method: "POST", body: { reason } }),

  consent: () => api<ConsentStatus>("/me/consent"),
  acceptConsent: (kind: LegalKind, version: number, language: Language) =>
    api<unknown>("/me/consent", { method: "POST", body: { kind, version, language } }),
  publicLegal: (kind: LegalKind, lang: Language, version: number | null) =>
    api<LegalDocument>(`/legal/${kind.toLowerCase()}`, { query: { lang, ...(version ? { version } : {}) } }),
  legalVersions: (kind: LegalKind) => api<LegalVersion[]>(`/legal/${kind.toLowerCase()}/versions`),
  about: () => api<PublicInfo>("/about"),
};

export function useSettingsList() {
  return useQuery({ queryKey: settingsKeys.settings(), queryFn: settingsApi.settings });
}

export function useAbout() {
  return useQuery({ queryKey: settingsKeys.about(), queryFn: settingsApi.about, staleTime: 5 * 60_000, retry: false });
}

/* ---------------- validation helpers (unit-tested) ---------------- */

/** Kazakhstan BIN: exactly 12 digits. */
export function isBin(value: string): boolean {
  return /^\d{12}$/.test(value.trim());
}

const IPV4 = /^(25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)(\.(25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)){3}$/;

/** IPv4 or IPv6 CIDR ("10.0.0.0/24", "2001:db8::/32"); a bare address counts as /32 or /128. */
export function isCidr(value: string): boolean {
  const [address = "", prefix, extra] = value.trim().split("/");
  if (extra !== undefined || !address) return false;
  if (IPV4.test(address)) return prefix === undefined || (/^\d{1,2}$/.test(prefix) && Number(prefix) <= 32);
  const v6 = address.includes(":") && /^[0-9a-f:.]+$/i.test(address) && (address.match(/::/g)?.length ?? 0) <= 1;
  if (!v6) return false;
  return prefix === undefined || (/^\d{1,3}$/.test(prefix) && Number(prefix) <= 128);
}

/** Splits a textarea of CIDRs (lines, commas, spaces) and reports the invalid entries. */
export function parseCidrs(text: string): { cidrs: string[]; invalid: string[] } {
  const parts = text
    .split(/[\s,;]+/)
    .map((p) => p.trim())
    .filter(Boolean);
  const unique = [...new Set(parts)];
  return { cidrs: unique.filter(isCidr), invalid: unique.filter((p) => !isCidr(p)) };
}

/** The college details still missing for the footer and legal pages. */
export function missingCollegeDetails(settings: readonly Setting[]): string[] {
  const byKey = new Map(settings.map((s) => [s.key, s.value.trim()]));
  return SETTING_KEYS.collegeRequired.filter((key) => !byKey.get(key));
}
