import "./locales";

import { FileBadge2, FileText, FileWarning, QrCode } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { RadioGroup } from "@/components/ui/Choice";
import { Modal } from "@/components/ui/Dialog";
import { IconButton } from "@/components/ui/IconButton";
import { Select } from "@/components/ui/Input";
import { useToast } from "@/components/ui/Toast";
import { cn } from "@/lib/cn";
import { fileNameFrom, saveResponse } from "@/lib/download";
import { describeError } from "@/lib/errors";
import { currentLanguage, LANGUAGES } from "@/lib/i18n";
import type { Language } from "@/lib/preferences";

import { type DocumentKind, recordsApi } from "./api";

export type DocumentContext =
  | { kind: "test"; testId: string; attemptId?: string | null; terminated?: boolean }
  | { kind: "student"; moduleId: string; studentId: string; name: string; testId?: string };

const ICONS: Record<DocumentKind, typeof FileText> = {
  ExamRecordSheet: FileText,
  StudentResultSheet: FileBadge2,
  IncidentReport: FileWarning,
};

/** The documents a context can issue (ТЗ 11 §2): incident reports only for terminated attempts. */
export function documentsFor(context: DocumentContext): DocumentKind[] {
  if (context.kind === "student") return ["StudentResultSheet"];
  return context.attemptId && context.terminated ? ["ExamRecordSheet", "IncidentReport"] : ["ExamRecordSheet"];
}

/**
 * Opens a generated PDF in a new tab (same-origin blob URL). The tab is opened before the request so pop-up
 * blockers allow it; if it was blocked anyway the file is downloaded instead.
 */
export async function openPdf(request: () => Promise<Response>, fallbackName: string): Promise<string> {
  const tab = window.open("", "_blank");
  try {
    const response = await request();
    if (!tab) return await saveResponse(response, fallbackName);
    const name = fileNameFrom(response.headers.get("content-disposition"), fallbackName);
    const url = URL.createObjectURL(await response.blob());
    tab.location.href = url;
    window.setTimeout(() => URL.revokeObjectURL(url), 60_000);
    return name;
  } catch (error) {
    tab?.close();
    throw error;
  }
}

/** "Documents" button + dialog: pick the document and its language, generate, open. */
export function DocumentsButton({ context, compact = false }: { context: DocumentContext; compact?: boolean }) {
  const { t } = useTranslation("records");
  const [open, setOpen] = useState(false);
  return (
    <>
      {compact ? (
        <IconButton
          label={context.kind === "student" ? t("documents.forStudent", { name: context.name }) : t("documents.open")}
          icon={<FileText />}
          onClick={() => setOpen(true)}
        />
      ) : (
        <Button
          variant="secondary"
          size="sm"
          leftIcon={<FileText className="size-4" aria-hidden="true" />}
          onClick={() => setOpen(true)}
        >
          {t("documents.open")}
        </Button>
      )}
      {open ? <DocumentsDialog context={context} onClose={() => setOpen(false)} /> : null}
    </>
  );
}

function DocumentsDialog({ context, onClose }: { context: DocumentContext; onClose: () => void }) {
  const { t } = useTranslation(["records", "common"]);
  const toast = useToast();
  const kinds = documentsFor(context);
  const [kind, setKind] = useState<DocumentKind>(kinds[0]!);
  const [lang, setLang] = useState<Language>(currentLanguage());
  const [busy, setBusy] = useState(false);

  const generate = async () => {
    setBusy(true);
    try {
      const request = (): Promise<Response> => {
        if (context.kind === "student")
          return recordsApi.studentResult(context.moduleId, context.studentId, lang, context.testId);
        if (kind === "IncidentReport" && context.attemptId) return recordsApi.incidentReport(context.attemptId, lang);
        return recordsApi.examRecord(context.testId, lang);
      };
      const name = await openPdf(request, `${kind}.pdf`);
      toast.show({ title: t("records:documents.ready", { name }), tone: "success" });
      onClose();
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal
      open
      onClose={onClose}
      dismissible={!busy}
      title={
        context.kind === "student"
          ? t("records:documents.forStudent", { name: context.name })
          : t("records:documents.title")
      }
      description={t("records:documents.description")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button loading={busy} onClick={() => void generate()}>
            {t("records:documents.generate")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-5">
        {kinds.length > 1 ? (
          <RadioGroup<DocumentKind>
            legend={t("records:documents.which")}
            name="document-kind"
            value={kind}
            onChange={setKind}
            options={kinds.map((k) => ({
              value: k,
              label: t(`records:documents.kinds.${k}.name`),
              description: t(`records:documents.kinds.${k}.text`),
            }))}
          />
        ) : (
          <div className="glare-card flex items-start gap-3 rounded-[var(--radius-card)] border border-line p-4">
            {(() => {
              const Icon = ICONS[kind];
              return <Icon className="mt-0.5 size-5 shrink-0 text-primary" aria-hidden="true" />;
            })()}
            <div>
              <p className="font-medium text-fg">{t(`records:documents.kinds.${kind}.name`)}</p>
              <p className="text-sm text-muted">{t(`records:documents.kinds.${kind}.text`)}</p>
            </div>
          </div>
        )}
        <div className="max-w-xs">
          <Select
            label={t("records:documents.language")}
            value={lang}
            onChange={(e) => setLang(e.target.value as Language)}
            options={LANGUAGES.map((l) => ({ value: l, label: t(`records:languages.${l}`) }))}
          />
        </div>
        <p className={cn("flex items-start gap-2 rounded-[var(--radius-control)] bg-sunken p-3 text-sm text-muted")}>
          <QrCode className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
          {t("records:documents.qr", { origin: window.location.origin })}
        </p>
      </div>
    </Modal>
  );
}
