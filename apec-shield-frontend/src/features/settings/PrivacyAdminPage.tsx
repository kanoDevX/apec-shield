import "./locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { FileText, Inbox, Send } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { RichText } from "@/components/editor/RichTextEditor";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { Tabs } from "@/components/ui/Tabs";
import { useToast } from "@/components/ui/Toast";
import { describeError } from "@/lib/errors";
import { currentLocaleTag, LANGUAGES } from "@/lib/i18n";
import type { Language } from "@/lib/preferences";

import {
  type DataRequest,
  type DataRequestStatus,
  LEGAL_KINDS,
  type LegalDocument,
  type LegalKind,
  settingsApi,
  settingsKeys,
} from "./api";

type View = "legal" | "requests";

/** `/admin/privacy` (ТЗ 11 §7, ТЗ 12 §6): legal texts by version and language, and data-subject requests. */
export function PrivacyAdminPage() {
  const { t } = useTranslation("settings");
  const [view, setView] = useState<View>("legal");
  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t("privacy.title")} description={t("privacy.description")} />
      <Tabs<View>
        label={t("privacy.title")}
        value={view}
        onChange={setView}
        items={[
          { value: "legal", label: t("privacy.legal") },
          { value: "requests", label: t("privacy.requests") },
        ]}
      >
        {(v) => (v === "legal" ? <LegalEditor /> : <DataRequests />)}
      </Tabs>
    </div>
  );
}

const fmt = (iso: string | null) =>
  iso ? new Intl.DateTimeFormat(currentLocaleTag(), { dateStyle: "medium" }).format(new Date(iso)) : "—";

function LegalEditor() {
  const { t } = useTranslation("settings");
  const toast = useToast();
  const queryClient = useQueryClient();
  const [kind, setKind] = useState<LegalKind>("Privacy");
  const docs = useQuery({ queryKey: settingsKeys.legal(kind), queryFn: () => settingsApi.legal(kind) });
  const [editing, setEditing] = useState<{ version: number; language: Language; doc: LegalDocument | null } | null>(
    null,
  );
  const [publishing, setPublishing] = useState<number | null>(null);
  const versions = [...new Set((docs.data ?? []).map((d) => d.version))].sort((a, b) => b - a);
  const nextVersion = (versions[0] ?? 0) + 1;

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-end gap-3">
        <div className="w-56">
          <Select
            label={t("privacy.kind")}
            value={kind}
            onChange={(e) => setKind(e.target.value as LegalKind)}
            options={LEGAL_KINDS.map((k) => ({ value: k, label: t(`privacy.kinds.${k}`) }))}
          />
        </div>
        <Button
          variant="secondary"
          leftIcon={<FileText className="size-4" aria-hidden="true" />}
          onClick={() => setEditing({ version: nextVersion, language: "ru", doc: null })}
        >
          {t("privacy.newVersion", { version: nextVersion })}
        </Button>
      </div>
      {docs.isError ? (
        <ErrorState message={describeError(docs.error).message} onRetry={() => void docs.refetch()} />
      ) : docs.isPending ? (
        <Skeleton className="h-40" />
      ) : versions.length === 0 ? (
        <EmptyState icon={FileText} title={t("privacy.noVersions")} />
      ) : (
        versions.map((v) => {
          const rows = docs.data.filter((d) => d.version === v);
          const published = rows.some((d) => d.publishedAt);
          const current = rows.some((d) => d.isCurrent);
          return (
            <div key={v} className="card px-5 py-4">
              <div className="flex flex-wrap items-center gap-3">
                <p className="mr-auto font-semibold text-fg">{t("privacy.version", { version: v })}</p>
                {current ? (
                  <Badge tone="success" dot>
                    {t("privacy.current")}
                  </Badge>
                ) : null}
                {published ? (
                  <Badge>
                    {t("privacy.publishedOn", { date: fmt(rows.find((d) => d.publishedAt)?.publishedAt ?? null) })}
                  </Badge>
                ) : (
                  <>
                    <Badge tone="warning">{t("privacy.draft")}</Badge>
                    <Button
                      size="sm"
                      leftIcon={<Send className="size-4" aria-hidden="true" />}
                      onClick={() => setPublishing(v)}
                    >
                      {t("privacy.publish")}
                    </Button>
                  </>
                )}
              </div>
              <ul className="mt-2 divide-y divide-line">
                {LANGUAGES.map((lang) => {
                  const doc = rows.find((d) => d.language === lang) ?? null;
                  return (
                    <li key={lang} className="flex flex-wrap items-center gap-3 py-2.5 text-sm">
                      <span className="w-10 font-mono text-xs uppercase text-muted">{lang}</span>
                      <span className="mr-auto text-fg">
                        {doc ? doc.title : <span className="text-muted">{t("privacy.missingLang")}</span>}
                      </span>
                      {doc?.needsLegalReview ? <Badge tone="warning">{t("privacy.template")}</Badge> : null}
                      <Button
                        variant="ghost"
                        size="sm"
                        disabled={published}
                        onClick={() => setEditing({ version: v, language: lang, doc })}
                      >
                        {doc ? t("edit") : t("privacy.write")}
                      </Button>
                    </li>
                  );
                })}
              </ul>
              {published ? <p className="mt-2 text-xs text-muted">{t("privacy.frozen")}</p> : null}
            </div>
          );
        })
      )}
      {editing ? (
        <LegalDialog
          kind={kind}
          {...editing}
          onClose={() => setEditing(null)}
          onSaved={() => void queryClient.invalidateQueries({ queryKey: settingsKeys.legal(kind) })}
        />
      ) : null}
      <ConfirmDialog
        open={publishing !== null}
        onClose={() => setPublishing(null)}
        tone="primary"
        title={t("privacy.publishTitle", { version: publishing ?? 0 })}
        message={t("privacy.publishText")}
        confirmLabel={t("privacy.publish")}
        onConfirm={async () => {
          if (publishing === null) return;
          try {
            await settingsApi.publishLegal(kind, publishing);
            void queryClient.invalidateQueries({ queryKey: settingsKeys.legal(kind) });
            void queryClient.invalidateQueries({ queryKey: ["legal"] });
            toast.show({ title: t("privacy.published"), tone: "success" });
          } catch (e) {
            toast.show({ title: describeError(e).message, tone: "danger" });
          }
          setPublishing(null);
        }}
      />
    </div>
  );
}

function LegalDialog({
  kind,
  version,
  language: initialLanguage,
  doc,
  onClose,
  onSaved,
}: {
  kind: LegalKind;
  version: number;
  language: Language;
  doc: LegalDocument | null;
  onClose: () => void;
  onSaved: () => void;
}) {
  const { t } = useTranslation(["settings", "common"]);
  const toast = useToast();
  const [language, setLanguage] = useState<Language>(initialLanguage);
  const [title, setTitle] = useState(doc?.title ?? "");
  const [body, setBody] = useState(doc?.bodyMarkdown ?? "");
  const save = useMutation({
    mutationFn: () => settingsApi.saveLegal(kind, version, language, { title: title.trim(), body }),
    onSuccess: () => {
      onSaved();
      toast.show({ title: t("settings:saved"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });
  return (
    <Modal
      open
      size="xl"
      onClose={onClose}
      title={t("settings:privacy.editTitle", { kind: t(`settings:privacy.kinds.${kind}`), version })}
      description={t("settings:privacy.markdownHint")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button loading={save.isPending} disabled={!title.trim() || !body.trim()} onClick={() => save.mutate()}>
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {doc?.reviewNotice ? (
          <p className="rounded-[var(--radius-control)] bg-warning/10 px-4 py-3 text-sm text-fg">{doc.reviewNotice}</p>
        ) : null}
        {!doc ? (
          <Select
            label={t("settings:privacy.language")}
            value={language}
            onChange={(e) => setLanguage(e.target.value as Language)}
            options={LANGUAGES.map((l) => ({ value: l, label: l.toUpperCase() }))}
          />
        ) : null}
        <Input
          label={t("settings:privacy.docTitle")}
          value={title}
          maxLength={200}
          onChange={(e) => setTitle(e.target.value)}
        />
        <Textarea
          label={t("settings:privacy.body")}
          rows={16}
          className="font-mono text-xs"
          value={body}
          onChange={(e) => setBody(e.target.value)}
        />
        {doc?.body ? (
          <details className="rounded-[var(--radius-control)] border border-line">
            <summary className="cursor-pointer px-4 py-2 text-sm font-medium text-fg">
              {t("settings:privacy.preview")}
            </summary>
            <RichText
              variant="legal"
              html={doc.body}
              className="max-h-80 overflow-y-auto border-t border-line px-4 py-3 text-sm [&_a]:text-primary [&_a]:underline [&_h2]:mt-4 [&_h2]:font-semibold [&_h3]:mt-3 [&_h3]:font-semibold [&_li]:ml-5 [&_li]:list-disc [&_p]:my-2"
            />
          </details>
        ) : null}
      </div>
    </Modal>
  );
}

const STATUS_TONE: Record<DataRequestStatus, "warning" | "success" | "danger" | "neutral"> = {
  Pending: "warning",
  Completed: "success",
  Restricted: "neutral",
  Rejected: "danger",
};

function DataRequests() {
  const { t } = useTranslation("settings");
  const toast = useToast();
  const queryClient = useQueryClient();
  const [status, setStatus] = useState<DataRequestStatus | "">("Pending");
  const [page, setPage] = useState(1);
  const list = useQuery({
    queryKey: settingsKeys.dataRequests(page, status),
    queryFn: () => settingsApi.dataRequests(page, status),
  });
  const [processing, setProcessing] = useState<DataRequest | null>(null);
  const [rejecting, setRejecting] = useState<DataRequest | null>(null);
  const [reason, setReason] = useState("");
  const refresh = () => void queryClient.invalidateQueries({ queryKey: [...settingsKeys.all, "dataRequests"] });
  const reject = useMutation({
    mutationFn: () => settingsApi.rejectRequest(rejecting?.id ?? "", reason.trim()),
    onSuccess: () => {
      refresh();
      toast.show({ title: t("privacy.rejected"), tone: "success" });
      setRejecting(null);
      setReason("");
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });

  return (
    <div className="flex flex-col gap-4">
      <div className="w-56">
        <Select
          label={t("privacy.status")}
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as DataRequestStatus | "");
            setPage(1);
          }}
          options={[
            { value: "", label: t("privacy.allStatuses") },
            ...(["Pending", "Completed", "Restricted", "Rejected"] as const).map((s) => ({
              value: s,
              label: t(`privacy.statuses.${s}`),
            })),
          ]}
        />
      </div>
      {list.isError ? (
        <ErrorState message={describeError(list.error).message} onRetry={() => void list.refetch()} />
      ) : list.isPending ? (
        <Skeleton className="h-40" />
      ) : list.data.items.length === 0 ? (
        <EmptyState icon={Inbox} title={t("privacy.noRequests")} />
      ) : (
        <>
          <ul className="card divide-y divide-line px-5">
            {list.data.items.map((r) => {
              const overdue = r.status === "Pending" && Date.parse(r.dueAt) < Date.now();
              return (
                <li key={r.id} className="flex flex-wrap items-center gap-3 py-3 text-sm">
                  <span className="mr-auto min-w-0">
                    <span className="font-medium text-fg">{t(`privacy.requestKinds.${r.kind}`)}</span>{" "}
                    <span className="text-muted tabular-nums">
                      · {t("privacy.requested", { date: fmt(r.requestedAt) })} ·{" "}
                      {t("privacy.due", { date: fmt(r.dueAt) })}
                    </span>
                    {r.requestNote ? <span className="block text-xs text-muted">{r.requestNote}</span> : null}
                  </span>
                  {overdue ? <Badge tone="danger">{t("privacy.overdue")}</Badge> : null}
                  <Badge tone={STATUS_TONE[r.status]}>{t(`privacy.statuses.${r.status}`)}</Badge>
                  {r.status === "Pending" ? (
                    <>
                      <Button size="sm" onClick={() => setProcessing(r)}>
                        {t("privacy.process")}
                      </Button>
                      <Button size="sm" variant="ghost" onClick={() => setRejecting(r)}>
                        {t("privacy.reject")}
                      </Button>
                    </>
                  ) : null}
                </li>
              );
            })}
          </ul>
          <Pagination page={page} pageSize={20} total={list.data.totalCount} onPageChange={setPage} />
        </>
      )}
      <ConfirmDialog
        open={!!processing}
        onClose={() => setProcessing(null)}
        tone={processing?.kind === "Erase" ? "danger" : "primary"}
        title={t("privacy.processTitle")}
        message={processing?.kind === "Erase" ? t("privacy.processErase") : t("privacy.processExport")}
        confirmLabel={t("privacy.process")}
        onConfirm={async () => {
          if (!processing) return;
          try {
            await settingsApi.processRequest(processing.id);
            refresh();
            toast.show({ title: t("privacy.processed"), tone: "success" });
          } catch (e) {
            toast.show({ title: describeError(e).message, tone: "danger" });
          }
          setProcessing(null);
        }}
      />
      <Modal
        open={!!rejecting}
        onClose={() => setRejecting(null)}
        title={t("privacy.rejectTitle")}
        footer={
          <>
            <Button variant="secondary" onClick={() => setRejecting(null)}>
              {t("privacy.cancel")}
            </Button>
            <Button
              variant="danger"
              loading={reject.isPending}
              disabled={reason.trim().length < 10}
              onClick={() => reject.mutate()}
            >
              {t("privacy.reject")}
            </Button>
          </>
        }
      >
        <Textarea
          label={t("privacy.reason")}
          hint={t("privacy.reasonHint")}
          rows={4}
          maxLength={1000}
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
      </Modal>
    </div>
  );
}
