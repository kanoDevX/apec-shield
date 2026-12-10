import "./locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { BellOff, CheckCheck, MailX, Settings2 } from "lucide-react";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { Button, buttonClasses } from "@/components/ui/Button";
import { Switch } from "@/components/ui/Choice";
import { PageHeader } from "@/components/ui/Header";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { Tabs } from "@/components/ui/Tabs";
import { useToast } from "@/components/ui/Toast";
import { useCurrentUser } from "@/features/auth/guards";
import { useFeature } from "@/features/shared/features";
import { describeError } from "@/lib/errors";

import { type NotificationPreference, notificationKeys, notificationsApi, notificationsPath } from "./api";
import { NotificationItem, useMarkAllRead } from "./NotificationList";

type Filter = "all" | "unread";
const PAGE_SIZE = 20;

/** `/{role}/notifications` (ТЗ 11 §5): every notification, all or unread, paged. */
export function NotificationsPage() {
  const { t } = useTranslation("notifications");
  const me = useCurrentUser();
  const [filter, setFilter] = useState<Filter>("all");
  const [page, setPage] = useState(1);
  const list = useQuery({
    queryKey: notificationKeys.list(page, filter === "unread"),
    queryFn: () => notificationsApi.list(page, PAGE_SIZE, filter === "unread"),
  });
  const markAll = useMarkAllRead();

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t("title")}
        description={t("description")}
        actions={
          <div className="flex flex-wrap gap-2">
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<CheckCheck className="size-4" aria-hidden="true" />}
              disabled={!list.data?.unread}
              loading={markAll.isPending}
              onClick={() => markAll.mutate()}
            >
              {t("markAll")}
            </Button>
            <Link to={`${notificationsPath(me.user.role)}/settings`} className={buttonClasses("ghost", "sm")}>
              <Settings2 className="size-4" aria-hidden="true" />
              {t("settings")}
            </Link>
          </div>
        }
      />
      <Tabs<Filter>
        label={t("filter")}
        value={filter}
        onChange={(f) => {
          setFilter(f);
          setPage(1);
        }}
        items={[
          { value: "all", label: t("all") },
          { value: "unread", label: t("unreadTab"), ...(list.data ? { count: list.data.unread } : {}) },
        ]}
      >
        {() =>
          list.isError ? (
            <ErrorState message={describeError(list.error).message} onRetry={() => void list.refetch()} />
          ) : list.isPending ? (
            <Skeleton className="h-64 w-full" />
          ) : list.data.items.length === 0 ? (
            <EmptyState icon={BellOff} title={filter === "unread" ? t("noUnread") : t("empty")} />
          ) : (
            <div className="flex flex-col gap-4">
              <ul className="card divide-y divide-line overflow-hidden" aria-label={t("title")}>
                {list.data.items.map((n, i) => (
                  <NotificationItem key={n.id} n={n} role={me.user.role} index={i} />
                ))}
              </ul>
              <Pagination page={page} pageSize={PAGE_SIZE} total={list.data.totalCount} onPageChange={setPage} />
            </div>
          )
        }
      </Tabs>
    </div>
  );
}

/** `/{role}/notifications/settings`: event × channel switches; email only when the college turned email on. */
export function NotificationSettingsPage() {
  const { t } = useTranslation(["notifications", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const emailOn = useFeature("EmailNotifications");
  const prefs = useQuery({ queryKey: notificationKeys.preferences(), queryFn: notificationsApi.preferences });
  const [rows, setRows] = useState<NotificationPreference[]>([]);
  useEffect(() => {
    if (prefs.data) setRows(prefs.data);
  }, [prefs.data]);
  const save = useMutation({
    mutationFn: () => notificationsApi.savePreferences(rows),
    onSuccess: (saved) => {
      queryClient.setQueryData(notificationKeys.preferences(), saved);
      toast.show({ title: t("notifications:prefs.saved"), tone: "success" });
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  const set = (eventType: string, patch: Partial<NotificationPreference>) =>
    setRows((r) => r.map((p) => (p.eventType === eventType ? { ...p, ...patch } : p)));
  const dirty = JSON.stringify(rows) !== JSON.stringify(prefs.data ?? []);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t("notifications:prefs.title")} description={t("notifications:prefs.description")} />
      {prefs.isError ? (
        <ErrorState message={describeError(prefs.error).message} onRetry={() => void prefs.refetch()} />
      ) : prefs.isPending ? (
        <Skeleton className="h-64" />
      ) : (
        <>
          <table className="card w-full overflow-hidden text-sm">
            <caption className="sr-only">{t("notifications:prefs.title")}</caption>
            <thead className="bg-sunken text-left text-xs text-muted">
              <tr>
                <th scope="col" className="px-4 py-2.5 font-semibold">
                  {t("notifications:prefs.event")}
                </th>
                <th scope="col" className="px-4 py-2.5 text-center font-semibold">
                  {t("notifications:prefs.inApp")}
                </th>
                <th scope="col" className="px-4 py-2.5 text-center font-semibold">
                  {t("notifications:prefs.email")}
                </th>
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {rows.map((p) => {
                const name = t(
                  `notifications:types.${p.eventType}.title` as "notifications:types.GradesPublished.title",
                  {
                    defaultValue: p.eventType,
                  },
                );
                return (
                  <tr key={p.eventType}>
                    <th scope="row" className="px-4 py-3 text-left font-normal text-fg">
                      {name}
                    </th>
                    <td className="px-4 py-3">
                      <div className="flex justify-center">
                        <Switch
                          checked={p.inApp}
                          onChange={(v) => set(p.eventType, { inApp: v })}
                          label={<span className="sr-only">{t("notifications:prefs.inAppFor", { event: name })}</span>}
                        />
                      </div>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex justify-center">
                        <Switch
                          checked={p.email && emailOn}
                          disabled={!emailOn}
                          onChange={(v) => set(p.eventType, { email: v })}
                          label={<span className="sr-only">{t("notifications:prefs.emailFor", { event: name })}</span>}
                        />
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          <p className="flex items-start gap-2 text-sm text-muted">
            <MailX className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
            {emailOn ? t("notifications:prefs.unsubscribeNote") : t("notifications:prefs.emailOff")}
          </p>
          <Button className="self-start" disabled={!dirty} loading={save.isPending} onClick={() => save.mutate()}>
            {t("common:actions.save")}
          </Button>
        </>
      )}
    </div>
  );
}
