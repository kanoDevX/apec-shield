import "./locales";

import { useQuery } from "@tanstack/react-query";
import { ArrowLeft, MailX, ShieldQuestion } from "lucide-react";
import { type ReactNode, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useLocation, useSearchParams } from "react-router";

import { RichText } from "@/components/editor/RichTextEditor";
import { CookieNotice, SiteFooter, useCollegeAbout } from "@/components/layout/LegalFooter";
import { Button } from "@/components/ui/Button";
import { LanguageSwitcher, ThemeToggle } from "@/components/ui/Header";
import { Logo } from "@/components/ui/Logo";
import { Skeleton } from "@/components/ui/States";
import type { LegalKind } from "@/features/settings/api";
import { currentLocaleTag } from "@/lib/i18n";
import { isLanguage, type Language } from "@/lib/preferences";

import { legalApi, legalKeys, PATH_KIND, useLegalDocument, useLegalVersions } from "./api";

/** Editorial layout for public pages: ~70ch measure, 1.5 line height, no decorative motion (ТЗ 12 design). */
export function LegalLayout({ children }: { children: ReactNode }) {
  const { t } = useTranslation(["legal", "common"]);
  return (
    <div className="flex min-h-dvh flex-col bg-canvas">
      <a
        href="#main"
        className="sr-only z-[70] rounded-lg bg-primary px-4 py-2 text-on-primary focus:not-sr-only focus:fixed focus:top-3 focus:left-3"
      >
        {t("common:nav.skipToContent")}
      </a>
      <header className="flex items-center justify-between gap-3 border-b border-line px-4 py-4 sm:px-6">
        <Link to="/" aria-label={t("legal:home")}>
          <Logo size="sm" />
        </Link>
        <div className="flex items-center gap-2">
          <LanguageSwitcher />
          <ThemeToggle />
        </div>
      </header>
      <main id="main" tabIndex={-1} className="flex-1 px-4 py-10 outline-none sm:px-6">
        <div className="mx-auto w-full max-w-[70ch] leading-normal">{children}</div>
      </main>
      <SiteFooter />
      <CookieNotice />
    </div>
  );
}

function useLang(): Language {
  const { i18n } = useTranslation();
  return isLanguage(i18n.language) ? i18n.language : "en";
}

const fmtDate = (iso: string) =>
  new Intl.DateTimeFormat(currentLocaleTag(), { dateStyle: "long" }).format(new Date(iso));

const prose =
  "text-base text-fg [&_a]:text-primary [&_a]:underline [&_h2]:mt-8 [&_h2]:mb-2 [&_h2]:text-xl [&_h2]:font-semibold " +
  "[&_h3]:mt-6 [&_h3]:mb-1 [&_h3]:font-semibold [&_li]:ml-5 [&_li]:list-disc [&_p]:my-3 [&_table]:my-4 [&_td]:border " +
  "[&_td]:border-line [&_td]:px-2 [&_td]:py-1 [&_th]:border [&_th]:border-line [&_th]:px-2 [&_th]:py-1 [&_th]:text-left";

/** `/privacy`, `/terms`, `/cookies`: the published text in the current language, its version and older versions. */
export function PublicLegalPage() {
  const { t } = useTranslation("legal");
  const { pathname } = useLocation();
  const kind: LegalKind = PATH_KIND[pathname] ?? "Privacy";
  const [params] = useSearchParams();
  const requested = Number(params.get("version")) || null;
  const lang = useLang();
  const doc = useLegalDocument(kind, lang, requested);
  const versions = useLegalVersions(kind);
  const older = (versions.data ?? []).filter((v) => !v.isCurrent && v.version !== requested);

  return (
    <LegalLayout>
      <article aria-labelledby="legal-title">
        {doc.isPending ? (
          <Skeleton className="h-96" />
        ) : doc.isError ? (
          <>
            <h1 id="legal-title" className="text-3xl font-bold tracking-tight text-fg">
              {t(`titles.${kind}`)}
            </h1>
            <p className="mt-4 text-muted">{t("notPublished")}</p>
          </>
        ) : (
          <>
            <h1 id="legal-title" className="text-3xl font-bold tracking-tight text-fg">
              {doc.data.title}
            </h1>
            <p className="mt-2 text-sm text-muted">
              {t("versionLine", {
                version: doc.data.version,
                date: doc.data.publishedAt ? fmtDate(doc.data.publishedAt) : "—",
              })}
              {!doc.data.isCurrent ? <strong className="ml-2 text-warning">{t("oldVersion")}</strong> : null}
            </p>
            {doc.data.language !== lang ? <p className="mt-2 text-sm text-muted">{t("otherLanguage")}</p> : null}
            <RichText variant="legal" html={doc.data.body} className={`mt-6 ${prose}`} />
          </>
        )}
      </article>
      {kind === "Cookies" ? <CookieRegistryTables /> : null}
      {older.length || requested ? (
        <nav aria-label={t("previous")} className="mt-10 border-t border-line pt-6">
          <h2 className="text-sm font-semibold text-fg">{t("previous")}</h2>
          <ul className="mt-2 flex flex-col gap-1 text-sm">
            {requested ? (
              <li>
                <Link to={pathname} className="text-primary hover:underline">
                  {t("currentVersion")}
                </Link>
              </li>
            ) : null}
            {older.map((v) => (
              <li key={v.version}>
                <Link to={`${pathname}?version=${v.version}`} className="text-primary hover:underline">
                  {t("versionLine", { version: v.version, date: fmtDate(v.publishedAt) })}
                </Link>
              </li>
            ))}
          </ul>
        </nav>
      ) : null}
    </LegalLayout>
  );
}

/** Live cookie registry and the browser-storage keys (ТЗ 12 §1: theme, lang, cookieNotice, examReading). */
function CookieRegistryTables() {
  const { t } = useTranslation("legal");
  const registry = useQuery({ queryKey: legalKeys.registry(), queryFn: legalApi.registry, retry: false });
  if (registry.isPending) return <Skeleton className="mt-8 h-40" />;
  if (registry.isError) return null;
  const th = "border-b border-line px-3 py-2 text-left text-xs font-semibold text-muted";
  const td = "border-b border-line px-3 py-2 align-top";
  return (
    <section aria-labelledby="registry-title" className="mt-10 flex flex-col gap-6">
      <h2 id="registry-title" className="text-xl font-semibold text-fg">
        {t("registry.title")}
      </h2>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <caption className="mb-2 text-left text-sm text-muted">{t("registry.cookies")}</caption>
          <thead>
            <tr>
              <th scope="col" className={th}>
                {t("registry.name")}
              </th>
              <th scope="col" className={th}>
                {t("registry.purpose")}
              </th>
              <th scope="col" className={th}>
                {t("registry.lifetime")}
              </th>
              <th scope="col" className={th}>
                {t("registry.category")}
              </th>
            </tr>
          </thead>
          <tbody>
            {registry.data.cookies.map((c) => (
              <tr key={c.name}>
                <td className={`${td} font-mono text-xs`}>{c.name}</td>
                <td className={td}>{c.purpose}</td>
                <td className={td}>{c.lifetime}</td>
                <td className={td}>{t(`registry.categories.${c.category}`)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <caption className="mb-2 text-left text-sm text-muted">{t("registry.storage")}</caption>
          <thead>
            <tr>
              <th scope="col" className={th}>
                {t("registry.key")}
              </th>
              <th scope="col" className={th}>
                {t("registry.purpose")}
              </th>
              <th scope="col" className={th}>
                {t("registry.lifetime")}
              </th>
            </tr>
          </thead>
          <tbody>
            {registry.data.browserStorage.map((s) => (
              <tr key={s.key}>
                <td className={`${td} font-mono text-xs`}>{s.key}</td>
                <td className={td}>{s.purpose}</td>
                <td className={td}>{s.lifetime}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className="text-sm text-muted">{t("registry.noOptional")}</p>
    </section>
  );
}

/** `/about`: the college's public details as the administrator entered them. */
export function AboutPage() {
  const { t } = useTranslation("legal");
  const about = useCollegeAbout();
  const a = about.data;
  const rows: [string, string | undefined][] = a
    ? [
        [t("about.legalName"), a.legalName || a.collegeName],
        [t("about.address"), a.address],
        [t("about.bin"), a.bin],
        [t("about.email"), a.contactEmail],
        [t("about.phone"), a.contactPhone],
      ]
    : [];
  return (
    <LegalLayout>
      <h1 className="text-3xl font-bold tracking-tight text-fg">{a?.collegeName || t("about.title")}</h1>
      <p className="mt-3 text-muted">{t("about.text")}</p>
      {about.isPending ? (
        <Skeleton className="mt-6 h-40" />
      ) : (
        <dl className="mt-6 divide-y divide-line border-y border-line">
          {rows.map(([label, value]) => (
            <div key={label} className="grid gap-1 py-3 sm:grid-cols-[12rem_1fr]">
              <dt className="text-sm text-muted">{label}</dt>
              <dd className="text-fg">{value || <span className="text-muted">{t("about.notSet")}</span>}</dd>
            </div>
          ))}
        </dl>
      )}
      <img src="/apec.svg" alt="" className="mt-10 h-12 w-auto opacity-80" />
    </LegalLayout>
  );
}

/** `/legal/third-party`: licences of the open-source packages (plain text from the API, shown as is). */
export function ThirdPartyPage() {
  const { t } = useTranslation("legal");
  const text = useQuery({ queryKey: legalKeys.thirdParty(), queryFn: legalApi.thirdParty, retry: false });
  return (
    <LegalLayout>
      <h1 className="text-3xl font-bold tracking-tight text-fg">{t("thirdParty.title")}</h1>
      <p className="mt-3 text-muted">{t("thirdParty.text")}</p>
      {text.isPending ? (
        <Skeleton className="mt-6 h-96" />
      ) : text.isError ? (
        <p className="mt-6 text-muted">{t("notPublished")}</p>
      ) : (
        <pre className="mt-6 overflow-x-auto rounded-[var(--radius-card)] border border-line bg-sunken p-4 font-mono text-xs leading-relaxed whitespace-pre-wrap text-fg">
          {text.data}
        </pre>
      )}
    </LegalLayout>
  );
}

/** `/guardian-consent`: the sign-in answer for a minor without a guardian consent on file (ТЗ 12 §3). */
export function GuardianConsentPage() {
  const { t } = useTranslation("legal");
  const about = useCollegeAbout();
  const a = about.data;
  return (
    <LegalLayout>
      <ShieldQuestion className="size-10 text-primary" aria-hidden="true" />
      <h1 className="mt-4 text-3xl font-bold tracking-tight text-fg">{t("guardian.title")}</h1>
      <p className="mt-4 text-fg">{t("guardian.text")}</p>
      <ol className="mt-4 ml-5 list-decimal space-y-2 text-fg">
        <li>{t("guardian.step1")}</li>
        <li>{t("guardian.step2")}</li>
        <li>{t("guardian.step3")}</li>
      </ol>
      {a ? (
        <div className="mt-6 rounded-[var(--radius-card)] border border-line bg-surface p-4 text-sm">
          <p className="font-semibold text-fg">{t("guardian.office")}</p>
          <p className="mt-1 text-fg">{a.legalName || a.collegeName}</p>
          {a.address ? <p className="text-muted">{a.address}</p> : null}
          {a.contactPhone ? <p className="text-muted">{a.contactPhone}</p> : null}
          {a.contactEmail ? (
            <a href={`mailto:${a.contactEmail}`} className="text-primary hover:underline">
              {a.contactEmail}
            </a>
          ) : null}
        </div>
      ) : null}
      <Link
        to="/login"
        className="mt-8 inline-flex items-center gap-2 text-sm font-medium text-primary hover:underline"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("backToLogin")}
      </Link>
    </LegalLayout>
  );
}

/** `/email/unsubscribe?t=…`: opening the link changes nothing; only the button sends the POST (ТЗ 12 §4). */
export function UnsubscribePage() {
  const { t } = useTranslation("legal");
  const [params] = useSearchParams();
  const token = params.get("t") ?? "";
  const [state, setState] = useState<"idle" | "sending" | "done" | "invalid">(token ? "idle" : "invalid");
  const confirm = async () => {
    setState("sending");
    try {
      const response = await legalApi.unsubscribe(token);
      setState(response.ok ? "done" : "invalid");
    } catch {
      setState("invalid");
    }
  };
  return (
    <LegalLayout>
      <MailX className="size-10 text-primary" aria-hidden="true" />
      <h1 className="mt-4 text-3xl font-bold tracking-tight text-fg">{t("unsubscribe.title")}</h1>
      <div aria-live="polite" className="mt-4 flex flex-col gap-4">
        {state === "done" ? (
          <p className="text-fg">{t("unsubscribe.done")}</p>
        ) : state === "invalid" ? (
          <p className="text-fg">{t("unsubscribe.invalid")}</p>
        ) : (
          <>
            <p className="text-fg">{t("unsubscribe.text")}</p>
            <Button className="self-start" loading={state === "sending"} onClick={() => void confirm()}>
              {t("unsubscribe.confirm")}
            </Button>
          </>
        )}
        <p className="text-sm text-muted">{t("unsubscribe.settingsHint")}</p>
      </div>
    </LegalLayout>
  );
}
