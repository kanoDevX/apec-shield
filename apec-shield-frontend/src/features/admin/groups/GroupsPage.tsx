import { zodResolver } from "@hookform/resolvers/zod";
import { useQueryClient } from "@tanstack/react-query";
import { Archive, Pencil, Plus, UserMinus, UsersRound } from "lucide-react";
import { useMemo, useState } from "react";
import { useForm } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { useSearchParams } from "react-router";
import { z } from "zod";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Switch } from "@/components/ui/Choice";
import { type ComboOption, Combobox } from "@/components/ui/Combobox";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { Input } from "@/components/ui/Input";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { type Column, type SortState, Table } from "@/components/ui/Table";
import { useToast } from "@/components/ui/Toast";
import { FormError } from "@/features/auth/components/FormError";
import { applyFieldErrors, describeError } from "@/lib/errors";

import { adminApi, adminKeys, type Group, type GroupMember, useGroup, useGroups } from "../api";

const schema = z.object({
  name: z.string().trim().min(1, "REQUIRED").max(50, "TOO_LONG"),
  admissionYear: z.coerce.number().int().min(2000, "OUT_OF_RANGE").max(2100, "OUT_OF_RANGE"),
});
type Values = z.input<typeof schema>;
type Parsed = z.output<typeof schema>;

function GroupDialog({
  group,
  onClose,
  onSaved,
}: {
  group: Group | null;
  onClose: () => void;
  onSaved: (g: Group) => void;
}) {
  const { t } = useTranslation(["admin", "errors", "common"]);
  const [formError, setFormError] = useState<unknown>(null);
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<Values, unknown, Parsed>({
    resolver: zodResolver(schema),
    defaultValues: { name: group?.name ?? "", admissionYear: group?.admissionYear ?? new Date().getFullYear() },
  });
  /** Schema codes → texts; server field errors arrive already translated. */
  const message = (code: string | undefined) => {
    switch (code) {
      case undefined:
        return undefined;
      case "REQUIRED":
        return t("errors:field.REQUIRED");
      case "TOO_LONG":
        return t("errors:field.TOO_LONG", { max: 50 });
      case "OUT_OF_RANGE":
        return t("errors:field.OUT_OF_RANGE");
      default:
        return code;
    }
  };

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null);
    try {
      const body = { name: values.name.trim(), admissionYear: values.admissionYear };
      onSaved(group ? await adminApi.updateGroup(group.id, body) : await adminApi.createGroup(body));
    } catch (error) {
      if (!applyFieldErrors(error, setError, ["name", "admissionYear"])) setFormError(error);
    }
  });

  return (
    <Modal
      open
      onClose={onClose}
      dismissible={!isSubmitting}
      title={group ? t("admin:groups.editTitle") : t("admin:groups.createTitle")}
      size="sm"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            {t("common:actions.cancel")}
          </Button>
          <Button type="submit" form="group-form" loading={isSubmitting}>
            {t("admin:groups.save")}
          </Button>
        </>
      }
    >
      <form id="group-form" className="flex flex-col gap-4" noValidate onSubmit={(e) => void onSubmit(e)}>
        <FormError error={formError} />
        <Input
          label={t("admin:groups.name")}
          hint={t("admin:groups.nameHint")}
          required
          autoComplete="off"
          error={message(errors.name?.message)}
          {...register("name")}
        />
        <Input
          label={t("admin:groups.year")}
          type="number"
          inputMode="numeric"
          required
          className="tabular-nums"
          error={message(errors.admissionYear?.message)}
          {...register("admissionYear")}
        />
      </form>
    </Modal>
  );
}

/** Members of one group (expanded row): list, remove, add students with a search combobox. */
function GroupMembers({ group }: { group: Group }) {
  const { t } = useTranslation(["admin", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const details = useGroup(group.id);
  const [adding, setAdding] = useState<ComboOption[]>([]);
  const [busy, setBusy] = useState(false);
  const [removing, setRemoving] = useState<GroupMember | null>(null);

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: adminKeys.group(group.id) }),
      queryClient.invalidateQueries({ queryKey: adminKeys.groupsAll() }),
      queryClient.invalidateQueries({ queryKey: adminKeys.usersAll() }),
    ]);

  const fail = (error: unknown) => {
    const view = describeError(error);
    toast.show({ title: view.message, description: view.traceId, tone: "danger" });
  };

  const add = async () => {
    setBusy(true);
    try {
      await adminApi.addMembers(
        group.id,
        adding.map((o) => o.value),
      );
      toast.show({ title: t("admin:groups.done.added", { count: adding.length }), tone: "success" });
      setAdding([]);
      await refresh();
    } catch (error) {
      fail(error);
    } finally {
      setBusy(false);
    }
  };

  const memberIds = new Set(details.data?.members.map((m) => m.studentId));
  const search = async (query: string, signal: AbortSignal): Promise<ComboOption[]> => {
    const page = await adminApi.users(
      { role: "Student", search: query, isActive: true, page: 1, pageSize: 20 },
      signal,
    );
    return page.items
      .filter((u) => !memberIds.has(u.id))
      .map((u) => ({
        value: u.id,
        label: u.fullName,
        description: `${u.userName}${u.groupName ? ` · ${u.groupName}` : ""}`,
      }));
  };

  if (details.isPending) return <Skeleton className="h-16 w-full" />;
  if (details.isError)
    return <ErrorState message={describeError(details.error).message} onRetry={() => void details.refetch()} />;

  return (
    <div className="flex flex-col gap-4 pt-2">
      <h3 className="text-sm font-semibold">{t("admin:groups.members", { name: group.name })}</h3>
      {details.data.members.length === 0 ? (
        <p className="text-sm text-muted">{t("admin:groups.membersEmpty")}</p>
      ) : (
        <ul className="grid gap-1 sm:grid-cols-2 xl:grid-cols-3">
          {details.data.members.map((m) => (
            <li
              key={m.studentId}
              className="flex items-center justify-between gap-2 rounded-[var(--radius-control)] bg-surface px-3 py-1.5"
            >
              <span className="min-w-0">
                <span className="block truncate text-sm font-medium">{m.fullName}</span>
                <span className="block truncate font-mono text-xs text-muted">{m.userName}</span>
              </span>
              {group.isArchived ? null : (
                <IconButton
                  size="sm"
                  label={t("admin:groups.remove")}
                  icon={<UserMinus className="size-4" aria-hidden="true" />}
                  onClick={() => setRemoving(m)}
                />
              )}
            </li>
          ))}
        </ul>
      )}
      {group.isArchived ? null : (
        <div className="flex flex-col gap-2 sm:flex-row sm:items-end">
          <div className="sm:w-96">
            <Combobox
              multiple
              label={t("admin:groups.addLabel")}
              hint={t("admin:groups.addHint")}
              search={search}
              value={adding}
              onChange={setAdding}
            />
          </div>
          <Button onClick={() => void add()} disabled={adding.length === 0} loading={busy}>
            {t("admin:groups.add")}
          </Button>
        </div>
      )}
      <ConfirmDialog
        open={!!removing}
        onClose={() => setRemoving(null)}
        onConfirm={async () => {
          if (!removing) return;
          try {
            await adminApi.removeMembers(group.id, [removing.studentId]);
            toast.show({ title: t("admin:groups.done.removed"), tone: "success" });
            await refresh();
          } catch (error) {
            fail(error);
          }
          setRemoving(null);
        }}
        title={t("admin:groups.removeTitle", { name: removing?.fullName ?? "" })}
        message={t("admin:groups.removeText")}
        confirmLabel={t("admin:groups.remove")}
      />
    </div>
  );
}

/** `/admin/groups`: list, create/edit/archive; expanded row shows members (add/remove). */
export function GroupsPage() {
  const { t } = useTranslation(["admin", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [params, setParams] = useSearchParams();
  const [showArchived, setShowArchived] = useState(false);
  const groups = useGroups(showArchived);
  const [expanded, setExpanded] = useState<Set<string>>(new Set());
  const [editing, setEditing] = useState<Group | null>(null);
  const [archiving, setArchiving] = useState<Group | null>(null);
  const [sort, setSort] = useState<SortState>({ key: "name", direction: "asc" });
  const createOpen = params.get("create") === "1";

  const closeCreate = () => {
    const next = new URLSearchParams(params);
    next.delete("create");
    setParams(next, { replace: true });
  };
  const toggle = (id: string) =>
    setExpanded((current) => {
      const next = new Set(current);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  const refresh = () => queryClient.invalidateQueries({ queryKey: adminKeys.all });

  const rows = useMemo(() => {
    const list = [...(groups.data ?? [])];
    if (!sort) return list;
    const dir = sort.direction === "asc" ? 1 : -1;
    return list.sort((a, b) => {
      if (sort.key === "year") return (a.admissionYear - b.admissionYear) * dir;
      if (sort.key === "members") return (a.memberCount - b.memberCount) * dir;
      return a.name.localeCompare(b.name) * dir;
    });
  }, [groups.data, sort]);

  const columns: Column<Group>[] = [
    {
      key: "name",
      header: t("admin:groups.columns.name"),
      sortable: true,
      cell: (g) => <span className="font-medium">{g.name}</span>,
    },
    {
      key: "year",
      header: t("admin:groups.columns.year"),
      sortable: true,
      align: "right",
      cell: (g) => <span className="tabular-nums">{g.admissionYear}</span>,
    },
    {
      key: "members",
      header: t("admin:groups.columns.members"),
      sortable: true,
      align: "right",
      cell: (g) => <span className="tabular-nums">{g.memberCount}</span>,
    },
    {
      key: "status",
      header: t("admin:groups.columns.status"),
      hideBelow: "sm",
      cell: (g) =>
        g.isArchived ? (
          <Badge>{t("admin:groups.archived")}</Badge>
        ) : (
          <Badge tone="success" dot>
            {t("admin:groups.active")}
          </Badge>
        ),
    },
    {
      key: "actions",
      header: <span className="sr-only">{t("admin:users.columns.actions")}</span>,
      headerText: t("admin:users.columns.actions"),
      align: "right",
      cell: (g) =>
        g.isArchived ? null : (
          <div className="flex justify-end gap-1">
            <IconButton
              label={t("common:actions.edit")}
              icon={<Pencil className="size-4" aria-hidden="true" />}
              onClick={() => setEditing(g)}
            />
            <IconButton
              label={t("admin:groups.archive")}
              icon={<Archive className="size-4" aria-hidden="true" />}
              onClick={() => setArchiving(g)}
            />
          </div>
        ),
    },
  ];

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t("admin:groups.title")}
        description={t("admin:groups.description")}
        actions={
          <Button
            leftIcon={<Plus className="size-4" aria-hidden="true" />}
            onClick={() => setParams({ create: "1" }, { replace: true })}
          >
            {t("admin:groups.create")}
          </Button>
        }
      />
      {groups.isError ? (
        <ErrorState message={describeError(groups.error).message} onRetry={() => void groups.refetch()} />
      ) : (
        <Table
          caption={t("admin:groups.title")}
          columns={columns}
          rows={rows}
          getRowId={(g) => g.id}
          loading={groups.isPending}
          sort={sort}
          onSortChange={setSort}
          expanded={{ ids: expanded, onToggle: toggle, render: (g) => <GroupMembers group={g} /> }}
          toolbar={<Switch checked={showArchived} onChange={setShowArchived} label={t("admin:groups.showArchived")} />}
          empty={
            <EmptyState
              icon={UsersRound}
              title={t("admin:groups.empty")}
              description={t("admin:groups.emptyText")}
              action={
                <Button
                  leftIcon={<Plus className="size-4" aria-hidden="true" />}
                  onClick={() => setParams({ create: "1" }, { replace: true })}
                >
                  {t("admin:groups.create")}
                </Button>
              }
            />
          }
        />
      )}

      {createOpen || editing ? (
        <GroupDialog
          group={editing}
          onClose={() => {
            setEditing(null);
            closeCreate();
          }}
          onSaved={(g) => {
            toast.show({
              title: editing ? t("admin:groups.done.saved") : t("admin:groups.done.created"),
              tone: "success",
            });
            setEditing(null);
            closeCreate();
            setExpanded(new Set([g.id]));
            void refresh();
          }}
        />
      ) : null}

      <ConfirmDialog
        open={!!archiving}
        onClose={() => setArchiving(null)}
        onConfirm={async () => {
          if (!archiving) return;
          try {
            await adminApi.archiveGroup(archiving.id);
            toast.show({ title: t("admin:groups.done.archived"), tone: "success" });
            await refresh();
          } catch (error) {
            const view = describeError(error);
            toast.show({ title: view.message, description: view.traceId, tone: "danger" });
          }
          setArchiving(null);
        }}
        title={t("admin:groups.archiveTitle", { name: archiving?.name ?? "" })}
        message={t("admin:groups.archiveText")}
        confirmLabel={t("admin:groups.archive")}
      />
    </div>
  );
}
