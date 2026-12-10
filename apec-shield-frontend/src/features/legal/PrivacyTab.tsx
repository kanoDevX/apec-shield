import "./locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Download, Trash2 } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/Dialog";
import { Textarea } from "@/components/ui/Input";
import { Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { settingsApi, settingsKeys } from "@/features/settings/api";
import { describeError } from "@/lib/errors";
import { currentLocaleTag } from "@/lib/i18n";

import { legalApi, legalKeys, type MyDataRequest } from "./api";

const fmt = (iso: string | null) =>
  iso ? new Intl.DateTimeFormat(currentLocaleTag(), { dateStyle: "medium" }).format(new Date(iso)) : "—";

const STATUS_TONE: Record<MyDataRequest["status"], "warning" | "success" | "neutral" | "danger"> = {
  Pending: "warning",
  Completed: "success",
  Restricted: "neutral",
  Rejected: "danger",
};

/** Profile → Privacy (ТЗ 12 §4): what is stored, accepted documents, copy / deletion requests. */
export function PrivacyTab() {
  const { t } = useTranslation("legal");
  const toast = useToast();
  const queryClient = useQueryClient();
  const consent = useQuery({ queryKey: settingsKeys.consent(), queryFn: settingsApi.consent });
  const requests = useQuery({ queryKey: legalKeys.myRequests(), queryFn: legalApi.myRequests });
  const [asking, setAsking] = useState<"Export" | "Erase" | null>(null);
  const [note, setNote] = useState("");
  const pending = (requests.data ?? []).some((r) => r.status === "Pending");
  const create = useMutation({
    mutationFn: (kind: "Export" | "Erase") => legalApi.createRequest(kind, note.trim() || null),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: legalKeys.myRequests() });
      toast.show({ title: t("privacyTab.sent"), tone: "success" });
      setAsking(null);
      setNote("");
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });

  const card = "flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-5";
  return (
    <div className="flex flex-col gap-6">
      <section className={card} aria-labelledby="stored-title">
        <h2 id="stored-title" className="text-sm font-semibold text-fg">
          {t("privacyTab.storedTitle")}
        </h2>
        <ul className="ml-5 list-disc space-y-1 text-sm text-fg">
          {(["account", "attempts", "integrity", "grades", "logs"] as const).map((k) => (
            <li key={k}>{t(`privacyTab.stored.${k}`)}</li>
          ))}
        </ul>
        <Link to="/privacy" className="self-start text-sm font-medium text-primary hover:underline">
          {t("privacyTab.readPolicy")}
        </Link>
      </section>

      <section className={card} aria-labelledby="consents-title">
        <h2 id="consents-title" className="text-sm font-semibold text-fg">
          {t("privacyTab.consentsTitle")}
        </h2>
        {consent.isPending ? (
          <Skeleton className="h-16" />
        ) : (
          <table className="w-full text-sm">
            <caption className="sr-only">{t("privacyTab.consentsTitle")}</caption>
            <thead className="text-left text-xs text-muted">
              <tr>
                <th scope="col" className="pb-2 font-medium">
                  {t("privacyTab.document")}
                </th>
                <th scope="col" className="pb-2 font-medium">
                  {t("privacyTab.version")}
                </th>
                <th scope="col" className="pb-2 font-medium">
                  {t("privacyTab.accepted")}
                </th>
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {(consent.data?.documents ?? []).map((d) => (
                <tr key={d.kind}>
                  <td className="py-2 text-fg">{t(`kinds.${d.kind}`)}</td>
                  <td className="py-2 tabular-nums">{d.acceptedVersion ?? "—"}</td>
                  <td className="py-2 tabular-nums">{fmt(d.acceptedAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <section className={card} aria-labelledby="requests-title">
        <h2 id="requests-title" className="text-sm font-semibold text-fg">
          {t("privacyTab.requestsTitle")}
        </h2>
        <p className="text-sm text-muted">{t("privacyTab.requestsText")}</p>
        <div className="flex flex-wrap gap-2">
          <Button
            variant="secondary"
            leftIcon={<Download className="size-4" aria-hidden="true" />}
            disabled={pending}
            onClick={() => setAsking("Export")}
          >
            {t("privacyTab.download")}
          </Button>
          <Button
            variant="secondary"
            leftIcon={<Trash2 className="size-4" aria-hidden="true" />}
            disabled={pending}
            onClick={() => setAsking("Erase")}
          >
            {t("privacyTab.erase")}
          </Button>
        </div>
        {pending ? <p className="text-sm text-muted">{t("privacyTab.onePending")}</p> : null}
        {requests.isPending ? (
          <Skeleton className="h-16" />
        ) : requests.data?.length ? (
          <ul className="divide-y divide-line text-sm" aria-label={t("privacyTab.requestsTitle")}>
            {requests.data.map((r) => (
              <li key={r.id} className="flex flex-wrap items-center gap-3 py-2.5">
                <span className="mr-auto">
                  <span className="font-medium text-fg">{t(`privacyTab.kinds.${r.kind}`)}</span>{" "}
                  <span className="text-muted tabular-nums">
                    · {t("privacyTab.sentOn", { date: fmt(r.requestedAt) })}
                    {r.status === "Pending" ? ` · ${t("privacyTab.dueBy", { date: fmt(r.dueAt) })}` : ""}
                  </span>
                  {r.note ? <span className="block text-xs text-muted">{r.note}</span> : null}
                </span>
                <Badge tone={STATUS_TONE[r.status]}>{t(`privacyTab.statuses.${r.status}`)}</Badge>
              </li>
            ))}
          </ul>
        ) : null}
      </section>

      <ConfirmDialog
        open={!!asking}
        onClose={() => setAsking(null)}
        tone={asking === "Erase" ? "danger" : "primary"}
        title={asking === "Erase" ? t("privacyTab.eraseTitle") : t("privacyTab.downloadTitle")}
        message={asking === "Erase" ? t("privacyTab.eraseText") : t("privacyTab.downloadText")}
        confirmLabel={t("privacyTab.send")}
        onConfirm={() => {
          if (asking) create.mutate(asking);
        }}
      >
        <Textarea
          label={t("privacyTab.note")}
          hint={t("privacyTab.noteHint")}
          rows={3}
          maxLength={1000}
          value={note}
          onChange={(e) => setNote(e.target.value)}
        />
      </ConfirmDialog>
    </div>
  );
}
