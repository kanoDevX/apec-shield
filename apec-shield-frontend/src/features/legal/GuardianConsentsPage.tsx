import "./locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { FileSpreadsheet, ShieldCheck, ShieldOff } from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Modal } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { describeError } from "@/lib/errors";
import { currentLocaleTag } from "@/lib/i18n";

import { type GuardianConsent, type GuardianImportResult, legalApi, legalKeys } from "./api";

const fmt = (iso: string | null) =>
  iso ? new Intl.DateTimeFormat(currentLocaleTag(), { dateStyle: "medium" }).format(new Date(iso)) : "—";

/**
 * `/admin/guardian-consents` (ТЗ 12 §5): minors who cannot sign in until a parent's or guardian's consent is on file.
 * The API lists only the students still missing one; recording takes them off the list.
 */
export function GuardianConsentsPage() {
  const { t } = useTranslation("legal");
  const list = useQuery({ queryKey: legalKeys.guardians(), queryFn: legalApi.guardiansMissing });
  const [search, setSearch] = useState("");
  const [group, setGroup] = useState("");
  const [dialog, setDialog] = useState<{ mode: "record" | "revoke"; row: GuardianConsent } | null>(null);
  const [importing, setImporting] = useState(false);
  const groups = useMemo(
    () => [...new Set((list.data ?? []).map((r) => r.groupName).filter((g): g is string => !!g))].sort(),
    [list.data],
  );
  const rows = (list.data ?? []).filter(
    (r) =>
      (!group || r.groupName === group) &&
      (!search.trim() || `${r.fullName} ${r.userName}`.toLowerCase().includes(search.trim().toLowerCase())),
  );

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t("guardians.title")}
        description={t("guardians.description")}
        actions={
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<FileSpreadsheet className="size-4" aria-hidden="true" />}
            onClick={() => setImporting(true)}
          >
            {t("guardians.import")}
          </Button>
        }
      />
      <div className="flex flex-wrap items-end gap-3">
        <div className="w-64">
          <Input
            label={t("guardians.search")}
            type="search"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>
        <div className="w-48">
          <Select
            label={t("guardians.group")}
            value={group}
            onChange={(e) => setGroup(e.target.value)}
            options={[{ value: "", label: t("guardians.allGroups") }, ...groups.map((g) => ({ value: g, label: g }))]}
          />
        </div>
        {list.data ? (
          <p className="ml-auto text-sm text-muted" aria-live="polite">
            {t("guardians.count", { count: rows.length })}
          </p>
        ) : null}
      </div>
      {list.isError ? (
        <ErrorState message={describeError(list.error).message} onRetry={() => void list.refetch()} />
      ) : list.isPending ? (
        <Skeleton className="h-48" />
      ) : rows.length === 0 ? (
        <EmptyState icon={ShieldCheck} title={t("guardians.none")} description={t("guardians.noneText")} />
      ) : (
        <ul className="card divide-y divide-line px-5" aria-label={t("guardians.title")}>
          {rows.map((r) => (
            <li key={r.studentId} className="flex flex-wrap items-center gap-3 py-3 text-sm">
              <span className="mr-auto min-w-0">
                <span className="font-medium text-fg">{r.fullName}</span>{" "}
                <span className="text-muted">
                  · {r.userName}
                  {r.groupName ? ` · ${r.groupName}` : ""}
                </span>
                {r.revokedAt ? (
                  <span className="block text-xs text-muted">
                    {t("guardians.revokedOn", { date: fmt(r.revokedAt), reason: r.revokeReason ?? "" })}
                  </span>
                ) : null}
              </span>
              {r.consentOnFile ? (
                <Badge tone="success" icon={ShieldCheck}>
                  {t("guardians.onFile")}
                </Badge>
              ) : (
                <Badge tone="warning" icon={ShieldOff}>
                  {t("guardians.missing")}
                </Badge>
              )}
              {r.consentOnFile ? (
                <Button size="sm" variant="ghost" onClick={() => setDialog({ mode: "revoke", row: r })}>
                  {t("guardians.revoke")}
                </Button>
              ) : (
                <Button size="sm" onClick={() => setDialog({ mode: "record", row: r })}>
                  {t("guardians.record")}
                </Button>
              )}
            </li>
          ))}
        </ul>
      )}
      {dialog ? <ConsentDialog {...dialog} onClose={() => setDialog(null)} /> : null}
      {importing ? <ImportDialog onClose={() => setImporting(false)} /> : null}
    </div>
  );
}

function ConsentDialog({
  mode,
  row,
  onClose,
}: {
  mode: "record" | "revoke";
  row: GuardianConsent;
  onClose: () => void;
}) {
  const { t } = useTranslation(["legal", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [value, setValue] = useState("");
  const save = useMutation({
    mutationFn: () =>
      mode === "record"
        ? legalApi.recordGuardian(row.studentId, value.trim())
        : legalApi.revokeGuardian(row.studentId, value.trim()),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: legalKeys.guardians() });
      toast.show({
        title: mode === "record" ? t("legal:guardians.recorded") : t("legal:guardians.revoked"),
        tone: "success",
      });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  const min = mode === "record" ? 2 : 10;
  return (
    <Modal
      open
      onClose={onClose}
      title={
        mode === "record"
          ? t("legal:guardians.recordTitle", { name: row.fullName })
          : t("legal:guardians.revokeTitle", { name: row.fullName })
      }
      description={mode === "record" ? t("legal:guardians.recordText") : t("legal:guardians.revokeText")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            variant={mode === "revoke" ? "danger" : "primary"}
            loading={save.isPending}
            disabled={value.trim().length < min}
            onClick={() => save.mutate()}
          >
            {mode === "record" ? t("legal:guardians.record") : t("legal:guardians.revoke")}
          </Button>
        </>
      }
    >
      {mode === "record" ? (
        <Input
          label={t("legal:guardians.documentRef")}
          hint={t("legal:guardians.documentRefHint")}
          maxLength={100}
          value={value}
          onChange={(e) => setValue(e.target.value)}
        />
      ) : (
        <Textarea
          label={t("legal:guardians.reason")}
          hint={t("legal:guardians.reasonHint")}
          rows={3}
          maxLength={500}
          value={value}
          onChange={(e) => setValue(e.target.value)}
        />
      )}
    </Modal>
  );
}

function ImportDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation(["legal", "common", "errors"]);
  const queryClient = useQueryClient();
  const [file, setFile] = useState<File | null>(null);
  const [result, setResult] = useState<GuardianImportResult | null>(null);
  const upload = useMutation({
    mutationFn: () => legalApi.importGuardians(file!),
    onSuccess: (r) => {
      setResult(r);
      void queryClient.invalidateQueries({ queryKey: legalKeys.guardians() });
    },
  });
  return (
    <Modal
      open
      onClose={onClose}
      title={t("legal:guardians.importTitle")}
      description={t("legal:guardians.importText")}
      footer={
        result ? (
          <Button onClick={onClose}>{t("legal:guardians.close")}</Button>
        ) : (
          <>
            <Button variant="secondary" onClick={onClose}>
              {t("common:actions.cancel")}
            </Button>
            <Button loading={upload.isPending} disabled={!file} onClick={() => upload.mutate()}>
              {t("legal:guardians.upload")}
            </Button>
          </>
        )
      }
    >
      {result ? (
        <div className="flex flex-col gap-2 text-sm" aria-live="polite">
          <p className="font-medium text-fg">{t("legal:guardians.importDone", { count: result.recorded })}</p>
          {result.errors.length ? (
            <ul className="max-h-48 overflow-y-auto rounded-[var(--radius-control)] bg-danger/5 px-4 py-2 text-danger">
              {result.errors.map((e) => (
                <li key={`${e.rowNumber}-${e.code}`}>
                  {t("legal:guardians.importRow", {
                    row: e.rowNumber,
                    problem: t(`errors:codes.${e.code}` as "errors:codes.GUARDIAN_CONSENT_REQUIRED", {
                      defaultValue: e.code,
                    }),
                  })}
                </li>
              ))}
            </ul>
          ) : null}
        </div>
      ) : (
        <div className="flex flex-col gap-2">
          <label htmlFor="guardian-csv" className="text-sm font-medium text-fg">
            {t("legal:guardians.file")}
          </label>
          <input
            id="guardian-csv"
            type="file"
            accept=".csv,text/csv"
            onChange={(e) => setFile(e.target.files?.[0] ?? null)}
            className="text-sm"
            aria-describedby="guardian-csv-hint"
          />
          <p id="guardian-csv-hint" className="text-xs text-muted">
            {t("legal:guardians.fileHint")}
          </p>
          {upload.isError ? (
            <p role="alert" className="text-sm text-danger">
              {describeError(upload.error).message}
            </p>
          ) : null}
        </div>
      )}
    </Modal>
  );
}
