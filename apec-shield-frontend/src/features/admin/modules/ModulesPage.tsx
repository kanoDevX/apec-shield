import { useQueryClient } from "@tanstack/react-query";
import { ArrowRightLeft, BookOpen } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Switch } from "@/components/ui/Choice";
import { type ComboOption, Combobox } from "@/components/ui/Combobox";
import { Modal } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { Input, Textarea } from "@/components/ui/Input";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState } from "@/components/ui/States";
import { type Column, Table } from "@/components/ui/Table";
import { useToast } from "@/components/ui/Toast";
import { FormError } from "@/features/auth/components/FormError";
import { describeError, fieldErrorMessage } from "@/lib/errors";
import { isApiError } from "@/lib/api";

import { type AdminModule, adminApi, adminKeys, useAdminModules } from "../api";
import { useDebounced } from "../shared";

function TransferDialog({ module, onClose }: { module: AdminModule; onClose: () => void }) {
  const { t } = useTranslation(["admin", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [teacher, setTeacher] = useState<ComboOption | null>(null);
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const search = async (query: string, signal: AbortSignal): Promise<ComboOption[]> => {
    const page = await adminApi.users(
      { role: "Teacher", search: query, isActive: true, page: 1, pageSize: 20 },
      signal,
    );
    return page.items
      .filter((u) => u.id !== module.ownerTeacherId)
      .map((u) => ({ value: u.id, label: u.fullName, description: u.userName }));
  };

  const teacherError = isApiError(error) && error.fieldErrors.find((f) => f.field.toLowerCase() === "newteacherid");

  const submit = async () => {
    if (!teacher) return;
    setBusy(true);
    setError(null);
    try {
      await adminApi.transferModule(module.id, teacher.value, reason.trim());
      toast.show({ title: t("admin:modules.transferred"), tone: "success" });
      await queryClient.invalidateQueries({ queryKey: adminKeys.modulesAll() });
      onClose();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal
      open
      onClose={onClose}
      dismissible={!busy}
      title={t("admin:modules.transferTitle", { name: `${module.subjectName} (${module.code})` })}
      description={t("admin:modules.transferText")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button onClick={() => void submit()} loading={busy} disabled={!teacher || reason.trim().length < 5}>
            {t("admin:modules.transfer")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {teacherError ? null : <FormError error={error} />}
        <Combobox
          label={t("admin:modules.newTeacher")}
          required
          search={search}
          value={teacher}
          onChange={setTeacher}
          error={teacherError ? fieldErrorMessage(teacherError) : undefined}
        />
        <Textarea
          label={t("admin:modules.reason")}
          hint={t("admin:modules.reasonHint")}
          required
          rows={2}
          maxLength={500}
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
      </div>
    </Modal>
  );
}

/** `/admin/modules`: read-only list of all modules; the only action is ownership transfer. */
export function ModulesPage() {
  const { t } = useTranslation(["admin", "common"]);
  const [search, setSearch] = useState("");
  const debounced = useDebounced(search.trim());
  const [includeArchived, setIncludeArchived] = useState(false);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [transferring, setTransferring] = useState<AdminModule | null>(null);
  const modules = useAdminModules({ search: debounced || undefined, includeArchived, page, pageSize });

  const columns: Column<AdminModule>[] = [
    {
      key: "subject",
      header: t("admin:modules.columns.subject"),
      cell: (m) => <span className="font-medium">{m.subjectName}</span>,
    },
    {
      key: "code",
      header: t("admin:modules.columns.code"),
      cell: (m) => <span className="font-mono text-sm">{m.code}</span>,
    },
    {
      key: "owner",
      header: t("admin:modules.columns.owner"),
      cell: (m) => (
        <span className="flex flex-col">
          <span>{m.ownerFullName}</span>
          <span className="font-mono text-xs text-muted">{m.ownerUserName}</span>
        </span>
      ),
    },
    { key: "semester", header: t("admin:modules.columns.semester"), hideBelow: "md", cell: (m) => m.semesterName },
    {
      key: "status",
      header: t("admin:modules.columns.status"),
      hideBelow: "sm",
      cell: (m) =>
        m.isArchived ? (
          <Badge>{t("admin:modules.archived")}</Badge>
        ) : (
          <Badge tone="success" dot>
            {t("admin:modules.active")}
          </Badge>
        ),
    },
    {
      key: "actions",
      header: <span className="sr-only">{t("admin:users.columns.actions")}</span>,
      headerText: t("admin:users.columns.actions"),
      align: "right",
      cell: (m) => (
        <Button
          size="sm"
          variant="secondary"
          leftIcon={<ArrowRightLeft className="size-4" aria-hidden="true" />}
          onClick={() => setTransferring(m)}
        >
          {t("admin:modules.transfer")}
        </Button>
      ),
    },
  ];

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t("admin:modules.title")} description={t("admin:modules.description")} />
      {modules.isError ? (
        <ErrorState message={describeError(modules.error).message} onRetry={() => void modules.refetch()} />
      ) : (
        <Table
          caption={t("admin:modules.title")}
          columns={columns}
          rows={modules.data?.items ?? []}
          getRowId={(m) => m.id}
          loading={modules.isPending}
          toolbar={
            <>
              <Input
                label={t("admin:modules.search")}
                hideLabel
                type="search"
                placeholder={t("admin:modules.search")}
                value={search}
                onChange={(e) => {
                  setSearch(e.target.value);
                  setPage(1);
                }}
                containerClassName="w-full sm:w-80"
              />
              <Switch
                checked={includeArchived}
                onChange={(v) => {
                  setIncludeArchived(v);
                  setPage(1);
                }}
                label={t("admin:modules.includeArchived")}
              />
            </>
          }
          empty={
            <EmptyState icon={BookOpen} title={t("admin:modules.empty")} description={t("admin:modules.emptyText")} />
          }
          footer={
            modules.data && modules.data.totalCount > 0 ? (
              <Pagination
                page={modules.data.page}
                pageSize={modules.data.pageSize}
                total={modules.data.totalCount}
                onPageChange={setPage}
                onPageSizeChange={(size) => {
                  setPageSize(size);
                  setPage(1);
                }}
              />
            ) : null
          }
        />
      )}
      {transferring ? <TransferDialog module={transferring} onClose={() => setTransferring(null)} /> : null}
    </div>
  );
}
