import {
  KeyRound,
  LockOpen,
  MoreHorizontal,
  Pencil,
  Plus,
  Power,
  PowerOff,
  ShieldOff,
  Users as UsersIcon,
} from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { useSearchParams } from "react-router";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState } from "@/components/ui/States";
import { type Column, type SortState, Table } from "@/components/ui/Table";
import { Tabs } from "@/components/ui/Tabs";
import { useToast } from "@/components/ui/Toast";
import { describeError } from "@/lib/errors";

import {
  adminApi,
  type AdminUser,
  type CreatedUserResponse,
  type StaffRole,
  useGroups,
  useInvalidateUsers,
  useResetPassword,
  useUsers,
} from "../api";
import { AccommodationCard } from "@/features/sessions/AccommodationCard";

import { useDebounced, useFormatDateTime } from "../shared";
import { type Credentials, CredentialsPanel } from "./CredentialsPanel";
import { UserFormDialog } from "./UserFormDialog";

type Status = "all" | "active" | "inactive" | "locked";
type Pending =
  | { kind: "resetPassword" | "unlock" | "resetMfa" | "deactivate" | "reactivate"; user: AdminUser }
  | { kind: "bulkDeactivate" | "bulkReactivate"; ids: string[] };

const SORT_KEYS: Record<string, string> = { fullName: "name", lastLogin: "lastLogin" };
const PAGE_SIZES = [25, 50, 100] as const;

function statusFilter(status: Status) {
  if (status === "active") return { isActive: true };
  if (status === "inactive") return { isActive: false };
  if (status === "locked") return { isLockedOut: true };
  return {};
}

/** `/admin/users`: teachers and students, create/edit, one-time passwords, unlock, MFA reset. */
export function UsersPage() {
  const { t } = useTranslation(["admin", "common"]);
  const toast = useToast();
  const format = useFormatDateTime();
  const invalidate = useInvalidateUsers();
  const resetPassword = useResetPassword();
  const groups = useGroups();
  const [params, setParams] = useSearchParams();

  const role: StaffRole = params.get("tab") === "Student" ? "Student" : "Teacher";
  const status = (
    ["active", "inactive", "locked"].includes(params.get("status") ?? "") ? params.get("status") : "all"
  ) as Status;
  const groupId = role === "Student" ? (params.get("group") ?? "") : "";
  const [search, setSearch] = useState("");
  const debouncedSearch = useDebounced(search.trim());
  const [sort, setSort] = useState<SortState>(null);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState<number>(25);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [expanded, setExpanded] = useState<Set<string>>(new Set());
  const [editing, setEditing] = useState<AdminUser | null>(null);
  const [pending, setPending] = useState<Pending | null>(null);
  const [reason, setReason] = useState("");
  // The one place a temporary password lives; cleared when the panel closes.
  const [credentials, setCredentials] = useState<(Credentials & { reset: boolean }) | null>(null);

  const creating = params.get("create");
  const createOpen = creating === "Teacher" || creating === "Student";

  const query = {
    role,
    search: debouncedSearch || undefined,
    groupId: groupId || undefined,
    sort: sort ? `${sort.direction === "desc" ? "-" : ""}${SORT_KEYS[sort.key] ?? "name"}` : undefined,
    page,
    pageSize,
    ...statusFilter(status),
  };
  const users = useUsers(query);

  const updateParams = (patch: Record<string, string | null>) => {
    const next = new URLSearchParams(params);
    for (const [key, value] of Object.entries(patch)) {
      if (value === null || value === "") next.delete(key);
      else next.set(key, value);
    }
    setParams(next, { replace: true });
    setPage(1);
    setSelected(new Set());
  };

  const filtered = !!(debouncedSearch || groupId || status !== "all");
  const run = async (action: () => Promise<unknown>, done: string) => {
    try {
      await action();
      toast.show({ title: done, tone: "success" });
    } catch (error) {
      const view = describeError(error);
      toast.show({ title: view.message, tone: "danger", description: view.traceId });
    } finally {
      await invalidate();
    }
  };

  const confirm = async () => {
    if (!pending) return;
    if ("ids" in pending) {
      const call = pending.kind === "bulkDeactivate" ? adminApi.deactivate : adminApi.reactivate;
      const results = await Promise.allSettled(pending.ids.map((id) => call(id)));
      const failed = results.filter((r) => r.status === "rejected").length;
      const ok = results.length - failed;
      toast.show(
        failed
          ? { title: t("admin:users.bulk.partial", { ok, failed }), tone: "warning" }
          : { title: t("admin:users.bulk.done", { count: ok }), tone: "success" },
      );
      setSelected(new Set());
      await invalidate();
    } else {
      const { user } = pending;
      switch (pending.kind) {
        case "resetPassword": {
          try {
            const result = await resetPassword.mutateAsync(user.id);
            setCredentials({
              fullName: user.fullName,
              userName: user.userName,
              temporaryPassword: result.temporaryPassword,
              reset: true,
            });
            resetPassword.reset(); // drop the password from the mutation state at once
          } catch (error) {
            const view = describeError(error);
            toast.show({ title: view.message, tone: "danger", description: view.traceId });
          }
          break;
        }
        case "unlock":
          await run(() => adminApi.unlock(user.id), t("admin:users.done.unlocked"));
          break;
        case "resetMfa":
          await run(() => adminApi.resetMfa(user.id, reason.trim()), t("admin:users.done.mfaReset"));
          break;
        case "deactivate":
          await run(() => adminApi.deactivate(user.id), t("admin:users.done.deactivated"));
          break;
        case "reactivate":
          await run(() => adminApi.reactivate(user.id), t("admin:users.done.reactivated"));
          break;
      }
    }
    setPending(null);
    setReason("");
  };

  const columns = useMemo<Column<AdminUser>[]>(
    () => [
      {
        key: "fullName",
        header: t("admin:users.columns.fullName"),
        sortable: true,
        cell: (u) => <span className="font-medium">{u.fullName}</span>,
      },
      {
        key: "userName",
        header: t("admin:users.columns.userName"),
        cell: (u) => <span className="font-mono text-sm">{u.userName}</span>,
      },
      ...(role === "Student"
        ? [
            {
              key: "group",
              header: t("admin:users.columns.group"),
              hideBelow: "md" as const,
              cell: (u: AdminUser) => u.groupName ?? <span className="text-muted">{t("admin:users.noGroup")}</span>,
            },
          ]
        : [
            {
              key: "mfa",
              header: t("admin:users.columns.mfa"),
              hideBelow: "md" as const,
              cell: (u: AdminUser) =>
                u.mfaEnabled ? (
                  <Badge tone="success">{t("admin:users.mfaOn")}</Badge>
                ) : (
                  <Badge tone="warning">{t("admin:users.mfaOff")}</Badge>
                ),
            },
          ]),
      {
        key: "language",
        header: t("admin:users.columns.language"),
        hideBelow: "lg",
        cell: (u) => t(`admin:language.${u.preferredLanguage}`),
      },
      {
        key: "status",
        header: t("admin:users.columns.status"),
        cell: (u) => (
          <div className="flex flex-wrap gap-1">
            {!u.isActive ? (
              <Badge tone="neutral">{t("admin:users.state.inactive")}</Badge>
            ) : u.isLockedOut ? (
              <Badge tone="danger">{t("admin:users.state.locked")}</Badge>
            ) : (
              <Badge tone="success" dot>
                {t("admin:users.state.active")}
              </Badge>
            )}
            {u.mustChangePassword ? <Badge tone="info">{t("admin:users.state.mustChange")}</Badge> : null}
          </div>
        ),
      },
      {
        key: "lastLogin",
        header: t("admin:users.columns.lastLogin"),
        sortable: true,
        hideBelow: "sm",
        cell: (u) =>
          u.lastLoginAt ? (
            <span className="tabular-nums">{format.dateTime(u.lastLoginAt)}</span>
          ) : (
            <span className="text-muted">{t("admin:users.never")}</span>
          ),
      },
      {
        key: "actions",
        header: <span className="sr-only">{t("admin:users.columns.actions")}</span>,
        headerText: t("admin:users.columns.actions"),
        align: "right",
        cell: (u) => (
          <IconButton
            label={t("admin:users.actions.menu", { name: u.fullName })}
            icon={<MoreHorizontal className="size-4" aria-hidden="true" />}
            aria-expanded={expanded.has(u.id)}
            onClick={() => toggleExpanded(u.id)}
          />
        ),
      },
    ],
    // eslint-disable-next-line react-hooks/exhaustive-deps -- columns depend on these values only
    [t, role, expanded, format.timeZone],
  );

  function toggleExpanded(id: string) {
    setExpanded((current) => {
      const next = new Set(current);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

  const renderDetails = (u: AdminUser) => (
    <div className="flex flex-col gap-3 pt-2">
      <dl className="grid gap-x-6 gap-y-1 text-sm sm:grid-cols-[max-content_1fr]">
        <dt className="text-muted">{t("admin:users.details.created")}</dt>
        <dd>{format.dateTime(u.createdAt)}</dd>
        {u.role === "Student" ? (
          <>
            <dt className="text-muted">{t("admin:users.details.minor")}</dt>
            <dd>{u.isMinor ? t("admin:users.details.yes") : t("admin:users.details.no")}</dd>
            {u.isMinor ? (
              <>
                <dt className="text-muted">{t("admin:users.details.consent")}</dt>
                <dd className={u.guardianConsentOnFile ? undefined : "text-danger"}>
                  {u.guardianConsentOnFile
                    ? t("admin:users.details.consentOnFile")
                    : t("admin:users.details.consentMissing")}
                </dd>
              </>
            ) : null}
          </>
        ) : null}
        {u.mustChangePassword ? (
          <dd className="sm:col-span-2 text-muted">{t("admin:users.details.mustChange")}</dd>
        ) : null}
      </dl>
      {u.role === "Student" ? <AccommodationCard studentId={u.id} studentName={u.fullName} /> : null}
      <div className="flex flex-wrap gap-2">
        <Button
          size="sm"
          variant="secondary"
          leftIcon={<Pencil className="size-4" aria-hidden="true" />}
          onClick={() => setEditing(u)}
        >
          {t("admin:users.actions.edit")}
        </Button>
        <Button
          size="sm"
          variant="secondary"
          leftIcon={<KeyRound className="size-4" aria-hidden="true" />}
          onClick={() => setPending({ kind: "resetPassword", user: u })}
        >
          {t("admin:users.actions.resetPassword")}
        </Button>
        {u.isLockedOut ? (
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<LockOpen className="size-4" aria-hidden="true" />}
            onClick={() => setPending({ kind: "unlock", user: u })}
          >
            {t("admin:users.actions.unlock")}
          </Button>
        ) : null}
        {u.role === "Teacher" && u.mfaEnabled ? (
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<ShieldOff className="size-4" aria-hidden="true" />}
            onClick={() => setPending({ kind: "resetMfa", user: u })}
          >
            {t("admin:users.actions.resetMfa")}
          </Button>
        ) : null}
        {u.isActive ? (
          <Button
            size="sm"
            variant="ghost"
            className="text-danger"
            leftIcon={<PowerOff className="size-4" aria-hidden="true" />}
            onClick={() => setPending({ kind: "deactivate", user: u })}
          >
            {t("admin:users.actions.deactivate")}
          </Button>
        ) : (
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<Power className="size-4" aria-hidden="true" />}
            onClick={() => setPending({ kind: "reactivate", user: u })}
          >
            {t("admin:users.actions.reactivate")}
          </Button>
        )}
      </div>
    </div>
  );

  const confirmText = (() => {
    if (!pending) return { title: "", message: "", label: "" };
    if (pending.kind === "bulkDeactivate")
      return {
        title: t("admin:users.bulk.confirmTitle", { count: pending.ids.length }),
        message: t("admin:users.confirm.deactivateText"),
        label: t("admin:users.bulk.deactivate"),
      };
    if ("ids" in pending)
      return {
        title: t("admin:users.bulk.reactivate"),
        message: t("admin:users.confirm.reactivateText"),
        label: t("admin:users.bulk.reactivate"),
      };
    const name = pending.user.fullName;
    const label = t(`admin:users.actions.${pending.kind}`);
    return {
      title: t(`admin:users.confirm.${pending.kind}Title`, { name }),
      message: t(`admin:users.confirm.${pending.kind}Text`),
      label,
    };
  })();
  const destructive = pending?.kind === "deactivate" || pending?.kind === "bulkDeactivate";

  const tabContent = () => (
    <Table
      caption={role === "Teacher" ? t("admin:users.tabs.teachers") : t("admin:users.tabs.students")}
      columns={columns}
      rows={users.data?.items ?? []}
      getRowId={(u) => u.id}
      loading={users.isPending}
      sort={sort}
      onSortChange={(next) => {
        setSort(next);
        setPage(1);
      }}
      selection={{
        selected,
        onChange: setSelected,
        actions: (
          <>
            <Button
              size="sm"
              variant="ghost"
              onClick={() => setPending({ kind: "bulkReactivate", ids: [...selected] })}
            >
              {t("admin:users.bulk.reactivate")}
            </Button>
            <Button
              size="sm"
              variant="danger"
              onClick={() => setPending({ kind: "bulkDeactivate", ids: [...selected] })}
            >
              {t("admin:users.bulk.deactivate")}
            </Button>
          </>
        ),
      }}
      expanded={{ ids: expanded, onToggle: toggleExpanded, render: renderDetails }}
      toolbar={
        <>
          <Input
            label={t("admin:users.search")}
            hideLabel
            type="search"
            placeholder={t("admin:users.search")}
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
            containerClassName="w-full sm:w-72"
          />
          {role === "Student" ? (
            <Select
              label={t("admin:users.filters.group")}
              hideLabel
              value={groupId}
              onChange={(e) => updateParams({ group: e.target.value })}
              options={[
                { value: "", label: t("admin:users.filters.allGroups") },
                ...(groups.data ?? []).map((g) => ({ value: g.id, label: g.name })),
              ]}
              containerClassName="w-full sm:w-48"
            />
          ) : null}
          <Select
            label={t("admin:users.filters.status")}
            hideLabel
            value={status}
            onChange={(e) => updateParams({ status: e.target.value === "all" ? null : e.target.value })}
            options={[
              { value: "all", label: t("admin:users.filters.all") },
              { value: "active", label: t("admin:users.filters.active") },
              { value: "inactive", label: t("admin:users.filters.inactive") },
              { value: "locked", label: t("admin:users.filters.locked") },
            ]}
            containerClassName="w-full sm:w-48"
          />
        </>
      }
      empty={
        filtered ? (
          <EmptyState
            title={t("admin:users.empty.filtered")}
            description={t("admin:users.empty.filteredText")}
            action={
              <Button
                variant="secondary"
                onClick={() => {
                  setSearch("");
                  updateParams({ status: null, group: null });
                }}
              >
                {t("admin:users.empty.clear")}
              </Button>
            }
          />
        ) : (
          <EmptyState
            icon={UsersIcon}
            title={role === "Teacher" ? t("admin:users.empty.teachers") : t("admin:users.empty.students")}
            description={t("admin:users.empty.text")}
            action={
              <Button
                leftIcon={<Plus className="size-4" aria-hidden="true" />}
                onClick={() => updateParams({ create: role })}
              >
                {role === "Teacher" ? t("admin:users.createTeacher") : t("admin:users.createStudent")}
              </Button>
            }
          />
        )
      }
      footer={
        users.data && users.data.totalCount > 0 ? (
          <Pagination
            page={users.data.page}
            pageSize={users.data.pageSize}
            total={users.data.totalCount}
            onPageChange={setPage}
            onPageSizeChange={(size) => {
              setPageSize(size);
              setPage(1);
            }}
            pageSizeOptions={PAGE_SIZES}
          />
        ) : null
      }
    />
  );

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t("admin:users.title")}
        description={t("admin:users.description")}
        actions={
          <Button
            leftIcon={<Plus className="size-4" aria-hidden="true" />}
            onClick={() => updateParams({ create: role })}
          >
            {role === "Teacher" ? t("admin:users.createTeacher") : t("admin:users.createStudent")}
          </Button>
        }
      />

      <Tabs<StaffRole>
        label={t("admin:users.tabs.label")}
        items={[
          { value: "Teacher", label: t("admin:users.tabs.teachers") },
          { value: "Student", label: t("admin:users.tabs.students") },
        ]}
        value={role}
        onChange={(value) => {
          setSort(null);
          setExpanded(new Set());
          updateParams({ tab: value === "Teacher" ? null : value, group: null });
        }}
      >
        {() =>
          users.isError ? (
            <ErrorState
              message={describeError(users.error).message}
              traceId={describeError(users.error).traceId}
              onRetry={() => void users.refetch()}
            />
          ) : (
            tabContent()
          )
        }
      </Tabs>

      <UserFormDialog
        open={createOpen || !!editing}
        defaultRole={creating === "Student" ? "Student" : "Teacher"}
        user={editing}
        onClose={() => {
          setEditing(null);
          if (createOpen) updateParams({ create: null });
        }}
        onCreated={(result: CreatedUserResponse) => {
          updateParams({ create: null, tab: result.user.role === "Student" ? "Student" : null });
          setCredentials({
            fullName: result.user.fullName,
            userName: result.user.userName,
            temporaryPassword: result.temporaryPassword,
            reset: false,
          });
          toast.show({ title: t("admin:users.done.created"), tone: "success" });
          void invalidate();
        }}
        onSaved={() => {
          setEditing(null);
          toast.show({ title: t("admin:users.done.saved"), tone: "success" });
          void invalidate();
        }}
      />

      <ConfirmDialog
        open={!!pending}
        onClose={() => {
          setPending(null);
          setReason("");
        }}
        onConfirm={confirm}
        title={confirmText.title}
        message={confirmText.message}
        confirmLabel={confirmText.label}
        tone={destructive || pending?.kind === "resetMfa" ? "danger" : "primary"}
        {...(destructive ? { requireWord: t("admin:users.confirm.typeWord") } : {})}
        confirmDisabled={pending?.kind === "resetMfa" && reason.trim().length < 5}
      >
        {pending?.kind === "resetMfa" ? (
          <Textarea
            label={t("admin:users.confirm.reason")}
            hint={t("admin:users.confirm.reasonHint")}
            required
            rows={2}
            maxLength={500}
            value={reason}
            onChange={(e) => setReason(e.target.value)}
          />
        ) : null}
      </ConfirmDialog>

      <CredentialsPanel
        credentials={credentials}
        title={credentials?.reset ? t("admin:credentials.resetTitle") : t("admin:credentials.title")}
        onClose={() => setCredentials(null)}
      />
    </div>
  );
}
