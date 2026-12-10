import { AlertCircle, CheckCircle2, Download, FileDown, RotateCcw } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { PurposeNote } from "@/components/layout/LegalFooter";

import { Button, buttonClasses } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { FileDropzone } from "@/components/ui/FileDropzone";
import { PageHeader } from "@/components/ui/Header";
import { Select } from "@/components/ui/Input";
import { Stepper } from "@/components/ui/Progress";
import { Card } from "@/components/ui/States";
import { type Column, Table } from "@/components/ui/Table";
import { useToast } from "@/components/ui/Toast";
import { FormError } from "@/features/auth/components/FormError";
import { currentLanguage } from "@/lib/i18n";
import type { Language } from "@/lib/preferences";

import { adminApi, type ImportPreview, type ImportResult, type ImportRow, useInvalidateUsers } from "../api";
import { useFormatDateTime } from "../shared";

const MAX_BYTES = 2 * 1024 * 1024;
const ACCEPT = [".csv", ".xlsx"] as const;

/**
 * Template headers keep the English column name (the server checks that the first header contains
 * "name") and add the localised one in brackets. Semicolons for ru/kk so Excel opens it in columns.
 */
export function templateCsv(
  lang: Language,
  labels: { fullName: string; group: string; language: string; minor: string },
) {
  const headers =
    lang === "en"
      ? ["FullName", "Group", "PreferredLanguage", "IsMinor"]
      : [
          `FullName (${labels.fullName})`,
          `Group (${labels.group})`,
          `PreferredLanguage (${labels.language})`,
          `IsMinor (${labels.minor})`,
        ];
  const delimiter = lang === "en" ? "," : ";";
  const bom = String.fromCharCode(0xfeff); // Excel reads UTF-8 only with a byte order mark
  return `${bom}${headers.join(delimiter)}\r\n`;
}

function downloadText(text: string, fileName: string, type: string) {
  const url = URL.createObjectURL(new Blob([text], { type }));
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 0);
}

/** `/admin/users/import`: template → upload → dry run → confirm → one-time credential slips. */
export function ImportPage() {
  const { t } = useTranslation(["admin", "errors", "common"]);
  const toast = useToast();
  const format = useFormatDateTime();
  const invalidate = useInvalidateUsers();
  const [step, setStep] = useState(0);
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<ImportPreview | null>(null);
  const [result, setResult] = useState<ImportResult | null>(null);
  const [slipsTaken, setSlipsTaken] = useState(false);
  const [onlyErrors, setOnlyErrors] = useState(false);
  const [slipLanguage, setSlipLanguage] = useState<Language>(currentLanguage());
  const [attested, setAttested] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const invalid = preview ? preview.rows.filter((r) => r.errors.length > 0) : [];

  const check = async () => {
    if (!file) return;
    setBusy(true);
    setError(null);
    try {
      const next = await adminApi.previewImport(file);
      setPreview(next);
      setOnlyErrors(next.rows.some((r) => r.errors.length > 0));
      setStep(2);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const create = async () => {
    if (!preview) return;
    setBusy(true);
    setError(null);
    try {
      setResult(await adminApi.confirmImport(preview.importId, slipLanguage));
      setStep(4);
      toast.show({ title: t("admin:import.resultTitle", { count: preview.validRows }), tone: "success" });
      void invalidate();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const restart = () => {
    setStep(1);
    setFile(null);
    setPreview(null);
    setResult(null);
    setSlipsTaken(false);
    setError(null);
  };

  const columns: Column<ImportRow>[] = [
    {
      key: "row",
      header: t("admin:import.columns.row"),
      align: "right",
      cell: (r) => <span className="tabular-nums">{r.rowNumber}</span>,
    },
    { key: "fullName", header: t("admin:import.columns.fullName"), cell: (r) => r.fullName || "—" },
    { key: "group", header: t("admin:import.columns.group"), hideBelow: "md", cell: (r) => r.groupName ?? "—" },
    { key: "language", header: t("admin:import.columns.language"), hideBelow: "lg", cell: (r) => r.preferredLanguage },
    {
      key: "minor",
      header: t("admin:import.columns.minor"),
      hideBelow: "lg",
      cell: (r) => (r.isMinor ? t("admin:users.details.yes") : t("admin:users.details.no")),
    },
    {
      key: "login",
      header: t("admin:import.columns.login"),
      hideBelow: "sm",
      cell: (r) => <span className="font-mono text-sm">{r.suggestedUserName}</span>,
    },
    {
      key: "result",
      header: t("admin:import.columns.result"),
      cell: (r) =>
        r.errors.length ? (
          <ul className="flex flex-col gap-0.5 text-sm text-danger">
            {r.errors.map((code) => (
              <li key={code} className="flex items-start gap-1.5">
                <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
                {t(`errors:codes.${code}`, { defaultValue: code })}
              </li>
            ))}
          </ul>
        ) : (
          <span className="inline-flex items-center gap-1.5 text-sm text-success">
            <CheckCircle2 className="size-4" aria-hidden="true" />
            {t("admin:import.rowOk")}
          </span>
        ),
    },
  ];

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t("admin:import.title")} description={t("admin:import.description")} />
      <Stepper
        current={step}
        steps={[
          { label: t("admin:import.steps.template") },
          { label: t("admin:import.steps.upload") },
          { label: t("admin:import.steps.review") },
          { label: t("admin:import.steps.confirm") },
          { label: t("admin:import.steps.result") },
        ]}
      />
      <FormError error={error} />

      {step === 0 ? (
        <Card title={t("admin:import.templateTitle")}>
          <div className="flex flex-col gap-4">
            <p className="max-w-prose text-sm text-muted">{t("admin:import.templateText")}</p>
            <div className="flex flex-wrap gap-2">
              <Button
                variant="secondary"
                leftIcon={<Download className="size-4" aria-hidden="true" />}
                onClick={() =>
                  downloadText(
                    templateCsv(currentLanguage(), {
                      fullName: t("admin:import.columns.fullName"),
                      group: t("admin:import.columns.group"),
                      language: t("admin:import.columns.language"),
                      minor: t("admin:import.columns.minor"),
                    }),
                    "students-template.csv",
                    "text/csv;charset=utf-8",
                  )
                }
              >
                {t("admin:import.downloadCsv")}
              </Button>
              <Button onClick={() => setStep(1)}>{t("admin:import.templateNext")}</Button>
            </div>
          </div>
        </Card>
      ) : null}

      {step === 1 ? (
        <Card title={t("admin:import.uploadTitle")}>
          <div className="flex flex-col gap-4">
            <FileDropzone
              label={t("admin:import.file")}
              hint={t("admin:import.fileHint")}
              accept={ACCEPT}
              maxBytes={MAX_BYTES}
              file={file}
              onFile={setFile}
              disabled={busy}
            />
            <div className="flex gap-2">
              <Button variant="secondary" onClick={() => setStep(0)} disabled={busy}>
                {t("common:actions.back")}
              </Button>
              <Button onClick={() => void check()} disabled={!file} loading={busy}>
                {t("admin:import.check")}
              </Button>
            </div>
          </div>
        </Card>
      ) : null}

      {(step === 2 || step === 3) && preview ? (
        <div className="flex flex-col gap-4">
          <Card title={t("admin:import.reviewTitle")}>
            <div className="flex flex-col gap-2 text-sm">
              <p className="font-medium">
                {t("admin:import.summary", { valid: preview.validRows, total: preview.totalRows })}
              </p>
              {invalid.length ? (
                <p className="flex items-start gap-1.5 text-danger">
                  <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
                  {t("admin:import.invalidSummary", { count: invalid.length })}
                </p>
              ) : (
                <p className="flex items-center gap-1.5 text-success">
                  <CheckCircle2 className="size-4" aria-hidden="true" />
                  {t("admin:import.allValid")}
                </p>
              )}
              {preview.newGroups.length ? (
                <p className="text-muted">{t("admin:import.newGroups", { groups: preview.newGroups.join(", ") })}</p>
              ) : null}
            </div>
          </Card>
          <Table
            caption={t("admin:import.reviewTitle")}
            columns={columns}
            rows={onlyErrors ? invalid : preview.rows}
            getRowId={(r) => String(r.rowNumber)}
            dense
            toolbar={
              invalid.length ? (
                <Checkbox
                  label={t("admin:import.onlyErrors")}
                  checked={onlyErrors}
                  onChange={(e) => setOnlyErrors(e.target.checked)}
                />
              ) : null
            }
          />
          {invalid.length ? (
            <div>
              <Button
                variant="secondary"
                leftIcon={<RotateCcw className="size-4" aria-hidden="true" />}
                onClick={restart}
              >
                {t("admin:import.reupload")}
              </Button>
            </div>
          ) : (
            <Card title={t("admin:import.confirmTitle")}>
              <div className="flex flex-col gap-4">
                <p className="max-w-prose text-sm text-muted">{t("admin:import.confirmText")}</p>
                <PurposeNote />
                <Checkbox
                  label={t("admin:import.attest")}
                  checked={attested}
                  onChange={(e) => setAttested(e.target.checked)}
                />
                <Select
                  label={t("admin:import.slipLanguage")}
                  value={slipLanguage}
                  onChange={(e) => setSlipLanguage(e.target.value as Language)}
                  onFocus={() => setStep(3)}
                  options={[
                    { value: "kk", label: t("common:language.kk") },
                    { value: "ru", label: t("common:language.ru") },
                    { value: "en", label: t("common:language.en") },
                  ]}
                  containerClassName="max-w-xs"
                />
                <div className="flex flex-wrap gap-2">
                  <Button variant="secondary" onClick={restart} disabled={busy}>
                    {t("admin:import.reupload")}
                  </Button>
                  <Button onClick={() => void create()} loading={busy} disabled={preview.validRows === 0 || !attested}>
                    {t("admin:import.create", { count: preview.validRows })}
                  </Button>
                </div>
              </div>
            </Card>
          )}
        </div>
      ) : null}

      {step === 4 && result ? (
        <Card title={t("admin:import.resultTitle", { count: result.created })}>
          <div className="flex flex-col gap-4">
            {slipsTaken ? (
              <p className="text-sm text-muted">{t("admin:import.slipsTaken")}</p>
            ) : (
              <>
                <p
                  role="note"
                  className="flex max-w-prose items-start gap-2 rounded-[var(--radius-control)] bg-warning-tint px-3 py-2 text-sm text-warning"
                >
                  <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
                  {t("admin:import.slipsNotice", { time: format.time(result.slipExpiresAt) })}
                </p>
                <a
                  href={adminApi.slipUrl(result.slipToken)}
                  target="_blank"
                  rel="noopener noreferrer"
                  className={buttonClasses("primary", "md", "self-start")}
                  onClick={() => window.setTimeout(() => setSlipsTaken(true), 0)}
                >
                  <FileDown className="size-4" aria-hidden="true" />
                  {t("admin:import.slips")}
                </a>
              </>
            )}
            <Button variant="secondary" className="self-start" onClick={restart}>
              {t("admin:import.again")}
            </Button>
          </div>
        </Card>
      ) : null}
    </div>
  );
}
