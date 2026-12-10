import { useQuery } from "@tanstack/react-query";

import type { Role } from "@/features/auth/api";
import { api } from "@/lib/api";

/* Mirrors of ApecShield.Application/Features/Notifications and Common/Notifications/NotificationTypes. */

export type NotificationType =
  | "GradesPublished"
  | "AppealCreated"
  | "AppealResolved"
  | "AttemptTerminated"
  | "AccessRestored"
  | "TestOpened"
  | "AiJobCompleted"
  | "AccountCreated"
  | "DataRequestCompleted"
  | "ViolationAlert";
export const NOTIFICATION_TYPES: readonly NotificationType[] = [
  "GradesPublished",
  "AppealCreated",
  "AppealResolved",
  "AttemptTerminated",
  "AccessRestored",
  "TestOpened",
  "AiJobCompleted",
  "AccountCreated",
  "DataRequestCompleted",
  "ViolationAlert",
];

export type AppNotification = {
  id: string;
  type: string;
  payload: Record<string, string>;
  createdAt: string;
  readAt: string | null;
};
export type NotificationPage = {
  items: AppNotification[];
  page: number;
  pageSize: number;
  totalCount: number;
  unread: number;
};
export type NotificationPreference = { eventType: string; inApp: boolean; email: boolean };

export const notificationKeys = {
  all: ["notifications"] as const,
  list: (page: number, unreadOnly: boolean) => [...notificationKeys.all, "list", page, unreadOnly] as const,
  recent: () => [...notificationKeys.all, "recent"] as const,
  preferences: () => [...notificationKeys.all, "preferences"] as const,
};

export const notificationsApi = {
  list: (page: number, pageSize: number, unreadOnly: boolean) =>
    api<NotificationPage>("/me/notifications", { query: { page, pageSize, unreadOnly } }),
  read: (id: string) => api(`/me/notifications/${id}/read`, { method: "POST" }),
  readAll: () => api<{ marked: number }>("/me/notifications/read-all", { method: "POST" }),
  preferences: () => api<NotificationPreference[]>("/me/notification-preferences"),
  savePreferences: (preferences: NotificationPreference[]) =>
    api<NotificationPreference[]>("/me/notification-preferences", { method: "PUT", body: { preferences } }),
};

/** The latest notifications and the unread count (the bell; refreshed by the hub, polled as a fallback). */
export function useRecentNotifications() {
  return useQuery({
    queryKey: notificationKeys.recent(),
    queryFn: () => notificationsApi.list(1, 10, false),
    refetchInterval: 120_000,
    retry: false,
  });
}

const ROLE_BASE: Record<Role, string> = { Admin: "/admin", Teacher: "/teacher", Student: "/student" };

/** Where a notification leads, for the reader's role; null when there is no page for it. */
export function notificationLink(n: Pick<AppNotification, "type" | "payload">, role: Role): string | null {
  const p = n.payload;
  switch (n.type) {
    case "GradesPublished":
      return role === "Student" ? "/student/grades" : p.moduleId ? `/teacher/modules/${p.moduleId}/gradebook` : null;
    case "AppealCreated":
      return p.testId ? `/teacher/tests/${p.testId}/appeals` : null;
    case "AppealResolved":
    case "AttemptTerminated":
      if (!p.attemptId) return null;
      return role === "Student" ? `/student/attempts/${p.attemptId}/result` : `/teacher/attempts/${p.attemptId}`;
    case "AccessRestored":
    case "TestOpened":
      return p.testId && role === "Student" ? `/student/tests/${p.testId}` : null;
    case "ViolationAlert":
      return p.testId ? `/teacher/tests/${p.testId}/live` : null;
    case "DataRequestCompleted":
      return role === "Student" ? "/student/profile?tab=privacy" : null;
    default:
      return null;
  }
}

/** High-priority events also show a toast when they arrive (ТЗ 11 §5). */
export const URGENT_TYPES: ReadonlySet<string> = new Set(["ViolationAlert", "AttemptTerminated"]);

/** Base path of the notification pages for a role. */
export function notificationsPath(role: Role): string {
  return `${ROLE_BASE[role]}/notifications`;
}
