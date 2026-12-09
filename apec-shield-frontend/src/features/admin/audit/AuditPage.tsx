import { Download, FileJson, ScrollText } from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { useSearchParams } from "react-router";

import { buttonClasses } from "@/components/ui/Button";
import { type ComboOption, Combobox } from "@/components/ui/Combobox";
import { Drawer } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select } from "@/components/ui/Input";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState } from "@/components/ui/States";
import { type Column, Table } from "@/components/ui/Table";
import { describeError } from "@/lib/errors";
import { zonedInputToUtcIso } from "@/lib/time";
import auditActions from "@/locales/backend-audit-actions.json";

import { adminApi, type AuditEntry, useAudit } from "../api";
import { useFormatDateTime } from "../shared";

/** Pretty-prints the stored JSON; falls back to the raw text if it is not valid JSON. */
export function prettyJson(raw: string | null): string | null {
  if (!raw) return null;
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

/** Start of the next day (exclusive upper bound) for a `yyyy-mm-dd` date. */
function nextDay(date: string): string {
  const d = new Date(`${date}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + 1);
  return d.toISOString().slice(0, 10);
}

/** `/admin/audit`: read-only, filtered audit log with a JSON details drawer and server-side CSV export. */
export function AuditPage() {
  const { t } = useTranslation(["admin", "common"]);
  const format = useFormatDateTime();
  const [params] = useSearchParams();
  const [actor, setActor] = useState<ComboOption | null>(null);
  const [action, setAction] = useState(params.get("action") ?? "");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(50);
  const [open, setOpen] = useState<AuditEntry | null>(null);

  const label = (code: string) => t(`admin:audit.actions.${code}`, { defaultValue: code });
  const filters = {
    actorId: actor?.value,
    action: action || undefined,
    from: from ? (zonedInputToUtcIso(`${from}T00:00`, format.timeZone) ?? undefined) : undefined,
    to: to ? (zonedInputToUtcIso(`${nextDay(to)}T00:00`, format.timeZone) ?? undefined) : undefined,
  };
  const audit = useAudit({ ...filters, page, pageSize });

  const actionOptions = useMemo(
    () => [
      { value: "", label: t("admin:audit.allActions") },
      ...(auditActions as string[])
        .map((code) => ({ value: code, label: label(code) }))
        .sort((a, b) => a.label.localeCompare(b.label)),
    ],
    // eslint-disable-next-line react-hooks/exhaustive-deps -- label depends on t only
    [t],
  );

  const searchActors = async (query: string, signal: AbortSignal): Promise<ComboOption[]> => {
    const result = await adminApi.users({ search: query, page: 1, pageSize: 20 }, signal);
    return result.items.map((u) => ({ value: u.id, label: u.fullName, description: u.userName }));
  };

  const columns: Column<AuditEntry>[] = [
    {
      key: "time",
      header: t("admin:audit.columns.time"),
      cell: (e) => <span className="whitespace-nowrap tabular-nums">{format.dateTime(e.at)}</span>,
    },
    {
      key: "actor",
      header: t("admin:audit.columns.actor"),
      cell: (e) =>
        e.actorUserName ? (
          <span className="font-mono text-sm">{e.actorUserName}</span>
        ) : (
          <span className="text-muted">{t("admin:audit.system")}</span>
        ),
    },
    { key: "action", header: t("admin:audit.columns.action"), cell: (e) => label(e.action) },
    {
      key: "entity",
      header: t("admin:audit.columns.entity"),
      hideBelow: "md",
      cell: (e) => (
        <span className="text-sm">
          {e.entityType}
          {e.entityId ? <span className="ml-1 font-mono text-xs text-muted">{e.entityId.slice(0, 8)}</span> : null}
        </span>
      ),
    },
    {
      key: "details",
      header: <span className="sr-only">{t("admin:audit.columns.details")}</span>,
      headerText: t("admin:audit.columns.details"),
      align: "right",
      cell: (e) => (
        <IconButton
          label={t("admin:audit.show")}
          icon={<FileJson className="size-4" aria-hidden="true" />}
          onClick={() => setOpen(e)}
        />
      ),
    },
  ];

  const resetPage = () => setPage(1);
  const details = prettyJson(open?.detailsJson ?? null);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t("admin:audit.title")}
        description={t("admin:audit.description")}
        actions={
          <a
            href={adminApi.auditExportUrl(filters)}
            className={buttonClasses("secondary")}
            download
            title={t("admin:audit.exportHint")}
          >
            <Download className="size-4" aria-hidden="true" />
            {t("admin:audit.export")}
          </a>
        }
      />
      {audit.isError ? (
        <ErrorState
          message={describeError(audit.error).message}
          traceId={describeError(audit.error).traceId}
          onRetry={() => void audit.refetch()}
        />
      ) : (
        <Table
          caption={t("admin:audit.title")}
          columns={columns}
          rows={audit.data?.items ?? []}
          getRowId={(e) => String(e.id)}
          loading={audit.isPending}
          dense
          toolbar={
            <div className="grid w-full gap-3 sm:grid-cols-2 xl:grid-cols-4">
              <Combobox
                label={t("admin:audit.actor")}
                hint={t("admin:audit.actorHint")}
                search={searchActors}
                value={actor}
                onChange={(v) => {
                  setActor(v);
                  resetPage();
                }}
              />
              <Select
                label={t("admin:audit.action")}
                value={action}
                options={actionOptions}
                onChange={(e) => {
                  setAction(e.target.value);
                  resetPage();
                }}
              />
              <Input
                label={t("admin:audit.from")}
                type="date"
                value={from}
                max={to || undefined}
                onChange={(e) => {
                  setFrom(e.target.value);
                  resetPage();
                }}
              />
              <Input
                label={t("admin:audit.to")}
                type="date"
                value={to}
                min={from || undefined}
                onChange={(e) => {
                  setTo(e.target.value);
                  resetPage();
                }}
              />
            </div>
          }
          empty={<EmptyState icon={ScrollText} title={t("admin:audit.empty")} />}
          footer={
            audit.data && audit.data.totalCount > 0 ? (
              <Pagination
                page={audit.data.page}
                pageSize={audit.data.pageSize}
                total={audit.data.totalCount}
                onPageChange={setPage}
                onPageSizeChange={(size) => {
                  setPageSize(size);
                  resetPage();
                }}
                pageSizeOptions={[25, 50, 100]}
              />
            ) : null
          }
        />
      )}

      <Drawer
        open={!!open}
        onClose={() => setOpen(null)}
        title={open ? t("admin:audit.detailsTitle", { id: open.id }) : ""}
        description={open ? `${label(open.action)} · ${format.dateTime(open.at)}` : undefined}
      >
        {open ? (
          <div className="flex flex-col gap-4">
            <dl className="grid grid-cols-[max-content_1fr] gap-x-4 gap-y-1 text-sm">
              <dt className="text-muted">{t("admin:audit.columns.actor")}</dt>
              <dd className="font-mono">{open.actorUserName ?? t("admin:audit.system")}</dd>
              <dt className="text-muted">{t("admin:audit.columns.entity")}</dt>
              <dd className="break-all">
                {open.entityType}
                {open.entityId ? <span className="ml-1 font-mono text-muted">{open.entityId}</span> : null}
              </dd>
            </dl>
            {details ? (
              <pre className="overflow-x-auto rounded-[var(--radius-control)] bg-sunken p-3 font-mono text-xs leading-relaxed whitespace-pre-wrap break-all">
                {details}
              </pre>
            ) : (
              <p className="text-sm text-muted">{t("admin:audit.noDetails")}</p>
            )}
          </div>
        ) : null}
      </Drawer>
    </div>
  );
}
