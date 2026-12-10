import "./locales";

import { useQuery } from "@tanstack/react-query";
import { ShieldCheck, ShieldX } from "lucide-react";
import { useTranslation } from "react-i18next";
import { useParams } from "react-router";

import { LanguageSwitcher } from "@/components/ui/Header";
import { Logo } from "@/components/ui/Logo";
import { Skeleton } from "@/components/ui/States";
import { describeError } from "@/lib/errors";
import { currentLocaleTag } from "@/lib/i18n";

import { recordKeys, recordsApi } from "./api";

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/**
 * `/verify/:docId` (ТЗ 11 §2): anonymous check of a PDF's QR code. Shows only valid / not valid, the type and the
 * issue date — never personal data (the API returns none).
 */
export function VerifyPage() {
  const { docId = "" } = useParams();
  const { t } = useTranslation("records");
  const wellFormed = GUID.test(docId);
  const check = useQuery({
    queryKey: recordKeys.verify(docId),
    queryFn: () => recordsApi.verify(docId),
    enabled: wellFormed,
    retry: false,
  });
  const valid = wellFormed && check.data?.valid === true;
  const date = check.data?.issuedAt
    ? new Intl.DateTimeFormat(currentLocaleTag(), { dateStyle: "long" }).format(new Date(check.data.issuedAt))
    : null;

  return (
    <div className="flex min-h-dvh flex-col bg-canvas">
      <header className="flex items-center justify-between px-6 py-5">
        <Logo size="sm" />
        <LanguageSwitcher />
      </header>
      <main id="main" className="flex flex-1 items-start justify-center px-4 pt-10 sm:pt-20">
        <section
          aria-labelledby="verify-title"
          className="flex w-full max-w-md flex-col items-center gap-4 rounded-[var(--radius-card)] border border-line bg-surface px-8 py-10 text-center"
        >
          <h1 id="verify-title" className="text-sm font-semibold tracking-wide text-muted uppercase">
            {t("verify.title")}
          </h1>
          {wellFormed && check.isPending ? (
            <Skeleton className="h-24 w-full" />
          ) : check.isError ? (
            <p role="alert" className="text-sm text-danger">
              {describeError(check.error).message}
            </p>
          ) : valid ? (
            <>
              <ShieldCheck className="size-14 text-success" aria-hidden="true" />
              <p className="text-xl font-semibold text-fg" role="status">
                {t("verify.valid")}
              </p>
              <dl className="grid w-full grid-cols-[auto_1fr] gap-x-4 gap-y-2 text-left text-sm">
                {check.data?.kind ? (
                  <>
                    <dt className="text-muted">{t("verify.type")}</dt>
                    <dd className="text-fg">{t(`documents.kinds.${check.data.kind}.name`)}</dd>
                  </>
                ) : null}
                {date ? (
                  <>
                    <dt className="text-muted">{t("verify.issued")}</dt>
                    <dd className="text-fg tabular-nums">{date}</dd>
                  </>
                ) : null}
              </dl>
            </>
          ) : (
            <>
              <ShieldX className="size-14 text-danger" aria-hidden="true" />
              <p className="text-xl font-semibold text-fg" role="status">
                {t("verify.invalid")}
              </p>
              <p className="text-sm text-muted">{t("verify.invalidText")}</p>
            </>
          )}
          <p className="mt-2 text-xs text-muted">{t("verify.privacy")}</p>
        </section>
      </main>
    </div>
  );
}
