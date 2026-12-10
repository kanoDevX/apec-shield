import "./locales";

import { useQueryClient } from "@tanstack/react-query";
import { Bell } from "lucide-react";
import { lazy, Suspense, useEffect, useId, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { useToast } from "@/components/ui/Toast";
import type { Role } from "@/features/auth/api";
import { cn } from "@/lib/cn";

import {
  type AppNotification,
  type NotificationPage,
  notificationKeys,
  URGENT_TYPES,
  useRecentNotifications,
} from "./api";

const NotificationDropdown = lazy(() =>
  import("./NotificationList").then((m) => ({ default: m.NotificationDropdown })),
);

/**
 * Top-bar bell (ТЗ 11 §5): unread badge kept live by `/hubs/notifications` (SignalR is loaded on demand, so it
 * never weighs on the first page), a dropdown with the latest items, toasts for urgent events.
 */
export function NotificationBell({ role }: { role: Role }) {
  const { t } = useTranslation("notifications");
  const recent = useRecentNotifications();
  const unread = recent.data?.unread ?? 0;
  const [open, setOpen] = useState(false);
  const panelId = useId();
  const rootRef = useRef<HTMLDivElement>(null);
  useNotificationHub();

  useEffect(() => {
    if (!open) return;
    const onDown = (e: PointerEvent) => {
      if (!rootRef.current?.contains(e.target as Node)) setOpen(false);
    };
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") setOpen(false);
    };
    document.addEventListener("pointerdown", onDown);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onDown);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  return (
    <div ref={rootRef} className="relative">
      <button
        type="button"
        className="relative inline-flex size-10 items-center justify-center rounded-[var(--radius-control)] text-muted transition-colors hover:bg-sunken hover:text-fg"
        aria-label={unread ? t("bellUnread", { count: unread }) : t("bell")}
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        onClick={() => setOpen((o) => !o)}
      >
        <Bell className="size-5" aria-hidden="true" />
        {unread > 0 ? (
          <span
            aria-hidden="true"
            className={cn(
              "absolute top-1 right-1 min-w-4 rounded-full bg-danger px-1 text-center text-[10px] leading-4 font-semibold text-white tabular-nums",
            )}
          >
            {unread > 99 ? "99+" : unread}
          </span>
        ) : null}
      </button>
      {open ? (
        <div
          id={panelId}
          className="absolute top-12 right-0 z-50 w-[min(24rem,calc(100vw-2rem))] rounded-[var(--radius-card)] border border-line bg-surface shadow-high animate-[fade-in_var(--duration-fast-max)_var(--ease-entrance)]"
        >
          <Suspense fallback={<div className="h-40" />}>
            <NotificationDropdown role={role} onNavigate={() => setOpen(false)} />
          </Suspense>
        </div>
      ) : null}
    </div>
  );
}

/** Live updates: a new notification bumps the list and count; urgent ones also toast. Reconnects on its own. */
function useNotificationHub() {
  const queryClient = useQueryClient();
  const toast = useToast();
  const { t } = useTranslation("notifications");
  const ref = useRef({ toast, t });
  useEffect(() => {
    ref.current = { toast, t };
  });

  useEffect(() => {
    let disposed = false;
    let stop: (() => Promise<void>) | null = null;
    void import("@microsoft/signalr")
      .then(({ HubConnectionBuilder, LogLevel }) => {
        if (disposed) return;
        const hub = new HubConnectionBuilder()
          .withUrl("/hubs/notifications", { withCredentials: true })
          .withAutomaticReconnect()
          .configureLogging(LogLevel.Warning)
          .build();
        hub.on("Notification", (n: AppNotification, unread: number) => {
          queryClient.setQueryData<NotificationPage>(notificationKeys.recent(), (old) =>
            old ? { ...old, unread, items: [n, ...old.items.filter((x) => x.id !== n.id)].slice(0, 10) } : old,
          );
          void queryClient.invalidateQueries({ queryKey: [...notificationKeys.all, "list"] });
          if (URGENT_TYPES.has(n.type)) {
            ref.current.toast.show({
              title: ref.current.t(`types.${n.type}.title` as "types.ViolationAlert.title"),
              tone: "warning",
            });
          }
        });
        hub.on("Unread", (unread: number) => {
          queryClient.setQueryData<NotificationPage>(notificationKeys.recent(), (old) =>
            old ? { ...old, unread } : old,
          );
        });
        stop = () => hub.stop();
        return hub.start();
      })
      .catch(() => undefined); // no realtime: the bell keeps polling
    return () => {
      disposed = true;
      void stop?.();
    };
  }, [queryClient]);
}
