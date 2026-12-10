import "./locales";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import {
  AlertTriangle,
  Bell,
  BellOff,
  CheckCheck,
  ClipboardCheck,
  FileArchive,
  GraduationCap,
  MessageSquareWarning,
  RotateCcw,
  ShieldAlert,
  Sparkles,
  UserPlus,
} from "lucide-react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { Button } from "@/components/ui/Button";
import { Skeleton } from "@/components/ui/States";
import type { Role } from "@/features/auth/api";
import { cn } from "@/lib/cn";
import { currentLocaleTag } from "@/lib/i18n";

import {
  type AppNotification,
  notificationKeys,
  notificationLink,
  notificationsApi,
  notificationsPath,
  useRecentNotifications,
} from "./api";

const ICONS: Record<string, typeof Bell> = {
  GradesPublished: GraduationCap,
  AppealCreated: MessageSquareWarning,
  AppealResolved: MessageSquareWarning,
  AttemptTerminated: ShieldAlert,
  AccessRestored: RotateCcw,
  TestOpened: ClipboardCheck,
  AiJobCompleted: Sparkles,
  AccountCreated: UserPlus,
  DataRequestCompleted: FileArchive,
  ViolationAlert: AlertTriangle,
};

/** "5 min ago" in the current language (Intl.RelativeTimeFormat; no extra library). */
export function relativeTime(iso: string, now = Date.now()): string {
  const seconds = Math.round((Date.parse(iso) - now) / 1000);
  const rtf = new Intl.RelativeTimeFormat(currentLocaleTag(), { numeric: "auto" });
  const abs = Math.abs(seconds);
  if (abs < 60) return rtf.format(seconds, "second");
  if (abs < 3600) return rtf.format(Math.round(seconds / 60), "minute");
  if (abs < 86_400) return rtf.format(Math.round(seconds / 3600), "hour");
  if (abs < 30 * 86_400) return rtf.format(Math.round(seconds / 86_400), "day");
  return new Intl.DateTimeFormat(currentLocaleTag(), { dateStyle: "medium" }).format(new Date(iso));
}

export function useMarkRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => notificationsApi.read(id),
    onSettled: () => void queryClient.invalidateQueries({ queryKey: notificationKeys.all }),
  });
}

export function useMarkAllRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => notificationsApi.readAll(),
    onSettled: () => void queryClient.invalidateQueries({ queryKey: notificationKeys.all }),
  });
}

/** One notification row: icon, text, relative time; unread ones are marked and become read when opened. */
export function NotificationItem({
  n,
  role,
  index = 0,
  onNavigate,
}: {
  n: AppNotification;
  role: Role;
  index?: number;
  onNavigate?: () => void;
}) {
  const { t } = useTranslation("notifications");
  const markRead = useMarkRead();
  const Icon = ICONS[n.type] ?? Bell;
  const to = notificationLink(n, role);
  const known = t(`types.${n.type}.title` as "types.GradesPublished.title", { defaultValue: "" });
  const title = known || t("types.generic");
  const unread = !n.readAt;
  const body = (
    <>
      <span
        className={cn(
          "mt-0.5 flex size-8 shrink-0 items-center justify-center rounded-full",
          n.type === "ViolationAlert" || n.type === "AttemptTerminated"
            ? "bg-danger/10 text-danger"
            : "bg-primary/10 text-primary",
        )}
        aria-hidden="true"
      >
        <Icon className="size-4" />
      </span>
      <span className="min-w-0 flex-1">
        <span className={cn("block text-sm", unread ? "font-semibold text-fg" : "text-fg")}>{title}</span>
        {known ? (
          <span className="block text-xs text-muted">{t(`types.${n.type}.text` as "types.GradesPublished.text")}</span>
        ) : null}
        <time dateTime={n.createdAt} className="mt-0.5 block text-xs text-muted tabular-nums">
          {relativeTime(n.createdAt)}
        </time>
      </span>
      {unread ? (
        <span className="mt-2 size-2 shrink-0 rounded-full bg-primary" aria-label={t("unread")} role="img" />
      ) : null}
    </>
  );
  const className = cn(
    "flex w-full items-start gap-3 px-4 py-3 text-left transition-colors hover:bg-sunken",
    "animate-[rise-in_var(--duration-medium-min)_var(--ease-entrance)_both]",
  );
  const style = { animationDelay: `${Math.min(index, 8) * 40}ms` };
  const read = () => {
    if (unread) markRead.mutate(n.id);
    onNavigate?.();
  };
  return (
    <li>
      {to ? (
        <Link to={to} className={className} style={style} onClick={read}>
          {body}
        </Link>
      ) : (
        <button type="button" className={className} style={style} onClick={read}>
          {body}
        </button>
      )}
    </li>
  );
}

/** Bell dropdown: latest 10, "Mark all as read", link to the full page and the settings. */
export function NotificationDropdown({ role, onNavigate }: { role: Role; onNavigate: () => void }) {
  const { t } = useTranslation("notifications");
  const recent = useRecentNotifications();
  const markAll = useMarkAllRead();
  const items = recent.data?.items ?? [];
  return (
    <div className="flex max-h-[min(32rem,75vh)] flex-col">
      <div className="flex items-center justify-between gap-2 border-b border-line px-4 py-3">
        <h2 className="text-sm font-semibold text-fg">{t("title")}</h2>
        <Button
          variant="ghost"
          size="sm"
          leftIcon={<CheckCheck className="size-4" aria-hidden="true" />}
          disabled={!recent.data?.unread}
          loading={markAll.isPending}
          onClick={() => markAll.mutate()}
        >
          {t("markAll")}
        </Button>
      </div>
      {recent.isPending ? (
        <Skeleton className="m-4 h-24" />
      ) : items.length === 0 ? (
        <div className="flex flex-col items-center gap-2 px-6 py-10 text-center">
          <BellOff className="size-6 text-muted" aria-hidden="true" />
          <p className="text-sm text-muted">{t("empty")}</p>
        </div>
      ) : (
        <ul className="flex-1 divide-y divide-line overflow-y-auto" aria-label={t("title")}>
          {items.map((n, i) => (
            <NotificationItem key={n.id} n={n} role={role} index={i} onNavigate={onNavigate} />
          ))}
        </ul>
      )}
      <div className="flex justify-between gap-2 border-t border-line px-4 py-2.5 text-sm">
        <Link to={notificationsPath(role)} className="font-medium text-primary hover:underline" onClick={onNavigate}>
          {t("seeAll")}
        </Link>
        <Link to={`${notificationsPath(role)}/settings`} className="text-muted hover:text-fg" onClick={onNavigate}>
          {t("settings")}
        </Link>
      </div>
    </div>
  );
}
