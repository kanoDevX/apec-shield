import "./locales";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Navigate, useNavigate, useSearchParams } from "react-router";

import { RichText } from "@/components/editor/RichTextEditor";
import { Button } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { useLogout } from "@/features/auth/api";
import { AuthHeading } from "@/features/auth/components/AuthHeading";
import { AuthLayout } from "@/features/auth/components/AuthLayout";
import { useCurrentUser } from "@/features/auth/guards";
import { homeFor } from "@/features/auth/routing";
import { describeError } from "@/lib/errors";
import { currentLanguage } from "@/lib/i18n";

import { type ConsentDocumentStatus, type LegalKind, settingsApi, settingsKeys } from "./api";

/**
 * `/consent` (ТЗ 11 §8): a new Terms or Privacy version must be accepted. Each document has its own unticked box,
 * the text is readable right here, and "Sign out" has the same weight as "Accept" (no dark pattern).
 */
export function ConsentPage() {
  const { t } = useTranslation("settings");
  const me = useCurrentUser();
  const toast = useToast();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const logout = useLogout();
  const [params] = useSearchParams();
  const status = useQuery({ queryKey: settingsKeys.consent(), queryFn: settingsApi.consent });
  const [ticked, setTicked] = useState<Partial<Record<LegalKind, boolean>>>({});
  const [saving, setSaving] = useState(false);
  const pending = (status.data?.documents ?? []).filter((d) => d.required);
  const next = params.get("next");
  const home = homeFor(me.user.role, next && next.startsWith("/") && !next.startsWith("//") ? next : null);

  if (status.data && pending.length === 0) return <Navigate to={home} replace />;

  const accept = async () => {
    setSaving(true);
    try {
      for (const d of pending) await settingsApi.acceptConsent(d.kind, d.currentVersion, currentLanguage());
      await queryClient.invalidateQueries({ queryKey: settingsKeys.consent() });
      void navigate(home, { replace: true });
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setSaving(false);
    }
  };

  return (
    <AuthLayout>
      <div className="flex flex-col gap-5">
        <AuthHeading text={t("consent.title")} />
        <p className="text-sm text-muted">{t("consent.text")}</p>
        {status.isPending ? (
          <Skeleton className="h-48" />
        ) : (
          pending.map((d) => (
            <ConsentDocument
              key={d.kind}
              doc={d}
              checked={!!ticked[d.kind]}
              onChange={(v) => setTicked((x) => ({ ...x, [d.kind]: v }))}
            />
          ))
        )}
        <div className="grid grid-cols-2 gap-3">
          <Button
            variant="secondary"
            loading={logout.isPending}
            onClick={() => logout.mutate(undefined, { onSettled: () => void navigate("/login", { replace: true }) })}
          >
            {t("consent.signOut")}
          </Button>
          <Button
            loading={saving}
            disabled={!pending.length || pending.some((d) => !ticked[d.kind])}
            onClick={() => void accept()}
          >
            {t("consent.accept")}
          </Button>
        </div>
        <p className="text-xs text-muted">{t("consent.withdraw")}</p>
      </div>
    </AuthLayout>
  );
}

function ConsentDocument({
  doc,
  checked,
  onChange,
}: {
  doc: ConsentDocumentStatus;
  checked: boolean;
  onChange: (v: boolean) => void;
}) {
  const { t } = useTranslation("settings");
  const lang = currentLanguage();
  const text = useQuery({
    queryKey: settingsKeys.publicLegal(doc.kind, lang, doc.currentVersion),
    queryFn: () => settingsApi.publicLegal(doc.kind, lang, doc.currentVersion),
    retry: false,
  });
  const name = t(`privacy.kinds.${doc.kind}`);
  return (
    <section aria-label={name} className="flex flex-col gap-2">
      <h2 className="text-sm font-semibold text-fg">
        {name}{" "}
        <span className="font-normal text-muted">
          ·{" "}
          {doc.acceptedVersion
            ? t("consent.updated", { version: doc.currentVersion })
            : t("consent.version", { version: doc.currentVersion })}
        </span>
      </h2>
      {/* A scrollable region must be reachable by keyboard (axe: scrollable-region-focusable). */}
      <div
        // eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex
        tabIndex={0}
        role="document"
        aria-label={t("consent.textOf", { name })}
        className="prose-legal max-h-48 overflow-y-auto rounded-[var(--radius-control)] border border-line bg-sunken px-4 py-3 text-sm text-fg"
      >
        {text.isPending ? (
          <Skeleton className="h-24" />
        ) : text.isError ? (
          <p className="text-muted">{t("consent.textUnavailable")}</p>
        ) : (
          // Rendered from Markdown by the server; RichText sanitises it again.
          <RichText
            variant="legal"
            html={text.data.body}
            className="[&_h2]:font-semibold [&_h3]:font-semibold [&_p]:mt-1.5"
          />
        )}
      </div>
      <Checkbox checked={checked} onChange={(e) => onChange(e.target.checked)} label={t("consent.agree", { name })} />
    </section>
  );
}
