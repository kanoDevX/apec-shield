import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { api } from "@/lib/api";
import { cn } from "@/lib/cn";
import { dismissCookieNotice, isCookieNoticeDismissed } from "@/lib/preferences";

/* The legal links, the college footer and the cookie notice (ТЗ 12 §1–2). Never rendered on the exam page. */

const LINKS = [
  ["/privacy", "privacy"],
  ["/terms", "terms"],
  ["/cookies", "cookies"],
  ["/about", "about"],
  ["/legal/third-party", "thirdParty"],
] as const;

export function LegalLinks({ className }: { className?: string }) {
  const { t } = useTranslation();
  return (
    <nav aria-label={t("legalLinks.label")} className={className}>
      <ul className="flex flex-wrap items-center justify-center gap-x-4 gap-y-1 text-xs">
        {LINKS.map(([to, key]) => (
          <li key={to}>
            <Link to={to} className="text-muted underline-offset-2 hover:text-fg hover:underline">
              {t(`legalLinks.${key}`)}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}

type About = {
  collegeName: string;
  legalName: string;
  address: string;
  bin: string;
  contactEmail: string;
  contactPhone: string;
};

/** Public college details, shared by the footer, the legal pages and the guardian page. */
export function useCollegeAbout() {
  return useQuery({
    queryKey: ["about"],
    queryFn: () => api<About>("/about"),
    staleTime: 5 * 60_000,
    retry: false,
  });
}

/** Footer of signed-in and public pages: college legal details (from Admin → Settings) and the legal links. */
export function SiteFooter({ className }: { className?: string }) {
  const { t } = useTranslation();
  const about = useCollegeAbout();
  const a = about.data;
  return (
    <footer className={cn("border-t border-line px-4 py-6 text-xs text-muted print:hidden sm:px-6", className)}>
      <div className="mx-auto flex max-w-[1400px] flex-col items-center gap-3 text-center">
        {a ? (
          <p className="flex flex-wrap justify-center gap-x-3 gap-y-1">
            <span className="font-medium text-fg">{a.legalName || a.collegeName}</span>
            {a.address ? <span>{a.address}</span> : null}
            {a.bin ? <span>{t("footer.bin", { bin: a.bin })}</span> : null}
            {a.contactEmail ? (
              <a href={`mailto:${a.contactEmail}`} className="hover:text-fg hover:underline">
                {a.contactEmail}
              </a>
            ) : null}
            {a.contactPhone ? <span>{a.contactPhone}</span> : null}
          </p>
        ) : null}
        <LegalLinks />
      </div>
    </footer>
  );
}

/**
 * One-time, non-blocking notice: only strictly necessary cookies are used, so there is nothing to accept or reject.
 * On large screens it sits in the bottom-left corner (over the brand panel on the sign-in page, never over the form);
 * on small screens it is part of the page flow at the bottom.
 */
export function CookieNotice() {
  const { t } = useTranslation();
  const [state, setState] = useState<"open" | "closing" | "closed">(() =>
    isCookieNoticeDismissed() ? "closed" : "open",
  );
  if (state === "closed") return null;
  const close = () => {
    dismissCookieNotice();
    setState("closing");
    // Matches --duration-exit (0 ms with reduced motion, when no transition runs at all).
    window.setTimeout(() => setState("closed"), 200);
  };
  return (
    <section
      aria-label={t("cookieNotice.label")}
      className={cn(
        "z-40 m-4 flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-4 text-sm text-fg shadow-high print:hidden",
        "lg:fixed lg:bottom-0 lg:left-0 lg:max-w-sm",
        "animate-[rise-in_var(--duration-medium-min)_var(--ease-entrance)]",
        "transition-[opacity,transform] duration-[var(--duration-exit)] ease-[var(--ease-exit)]",
        state === "closing" && "translate-y-2 opacity-0",
      )}
    >
      <p>{t("cookieNotice.text")}</p>
      <div className="flex items-center gap-3">
        <button
          type="button"
          onClick={close}
          className="inline-flex h-8 items-center rounded-[var(--radius-control)] bg-primary px-4 text-sm font-semibold text-on-primary hover:bg-primary-hover"
        >
          {t("cookieNotice.ok")}
        </button>
        <Link to="/cookies" className="text-sm font-medium text-primary hover:underline">
          {t("cookieNotice.details")}
        </Link>
      </div>
    </section>
  );
}

/** One-line purpose note with a privacy link, on every form that collects personal data (ТЗ 12 §3). */
export function PurposeNote({ text }: { text?: string }) {
  const { t } = useTranslation();
  return (
    <p className="text-xs text-muted">
      {text ?? t("purposeNote.text")}{" "}
      <Link to="/privacy" target="_blank" rel="noopener noreferrer" className="text-primary hover:underline">
        {t("purposeNote.link")}
      </Link>
    </p>
  );
}
