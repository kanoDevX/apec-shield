import { ChevronRight, Monitor, Moon, Sun } from "lucide-react";
import { createContext, useContext, type ReactNode } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { LANGUAGES, setLanguage } from "@/lib/i18n";
import type { Language, Theme } from "@/lib/preferences";
import { useTheme } from "@/lib/theme";
import { cn } from "@/lib/cn";

/** Initials only — no profile photos (privacy). Colour from the name, always paired with text nearby. */
export function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  const first = parts[0]?.[0] ?? "";
  const second = parts.length > 1 ? (parts[1]?.[0] ?? "") : (parts[0]?.[1] ?? "");
  return (first + second).toUpperCase();
}

export function Avatar({
  name,
  size = "md",
  className,
}: {
  name: string;
  size?: "sm" | "md" | "lg";
  className?: string;
}) {
  return (
    <span
      aria-hidden="true"
      className={cn(
        "inline-flex shrink-0 items-center justify-center rounded-full bg-primary-tint font-semibold text-primary",
        size === "sm" && "size-7 text-[11px]",
        size === "md" && "size-9 text-xs",
        size === "lg" && "size-12 text-base",
        className,
      )}
    >
      {initials(name)}
    </span>
  );
}

export type Crumb = { label: ReactNode; to?: string };

export function Breadcrumbs({ items }: { items: readonly Crumb[] }) {
  const { t } = useTranslation();
  return (
    <nav aria-label={t("nav.breadcrumbs")}>
      <ol className="flex flex-wrap items-center gap-1 text-sm text-muted">
        {items.map((item, i) => {
          const last = i === items.length - 1;
          return (
            <li key={i} className="flex items-center gap-1">
              {item.to && !last ? (
                <Link to={item.to} className="rounded hover:text-fg hover:underline">
                  {item.label}
                </Link>
              ) : (
                <span aria-current={last ? "page" : undefined} className={cn(last && "text-fg")}>
                  {item.label}
                </span>
              )}
              {!last ? <ChevronRight className="size-3.5" aria-hidden="true" /> : null}
            </li>
          );
        })}
      </ol>
    </nav>
  );
}

export function PageHeader({
  title,
  description,
  actions,
  breadcrumbs,
  meta,
}: {
  title: ReactNode;
  description?: ReactNode;
  actions?: ReactNode;
  breadcrumbs?: readonly Crumb[];
  meta?: ReactNode;
}) {
  return (
    <header className="flex flex-col gap-3 pb-6">
      {breadcrumbs ? <Breadcrumbs items={breadcrumbs} /> : null}
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex min-w-0 flex-col gap-1">
          <div className="flex flex-wrap items-center gap-3">
            <h1 className="text-2xl font-bold tracking-tight text-fg">{title}</h1>
            {meta}
          </div>
          {description ? <p className="max-w-3xl text-sm text-muted">{description}</p> : null}
        </div>
        {actions ? <div className="flex shrink-0 flex-wrap items-center gap-2">{actions}</div> : null}
      </div>
    </header>
  );
}

/**
 * Changes the interface language. The stored choice is a non-sensitive preference; prompt 02 adds
 * the PATCH to the user profile when signed in via `onChange`.
 */
/** Signed-in areas provide this to save the choice to the profile (PATCH /auth/me/preferences). */
export const LanguageSyncContext = createContext<((lang: Language) => void) | null>(null);

export function LanguageSwitcher({ onChange, className }: { onChange?: (lang: Language) => void; className?: string }) {
  const { t, i18n } = useTranslation();
  const current = (i18n.resolvedLanguage ?? "en") as Language;
  const sync = useContext(LanguageSyncContext);
  return (
    <div
      role="group"
      aria-label={t("language.label")}
      className={cn("inline-flex rounded-[var(--radius-control)] border border-line bg-surface p-0.5", className)}
    >
      {LANGUAGES.map((lang) => (
        <button
          key={lang}
          type="button"
          lang={lang}
          aria-pressed={current === lang}
          onClick={() => {
            if (lang === current) return;
            void setLanguage(lang);
            sync?.(lang);
            onChange?.(lang);
          }}
          className={cn(
            "rounded-[calc(var(--radius-control)-2px)] px-2.5 py-1 text-xs font-semibold uppercase transition-colors duration-[var(--duration-fast-min)]",
            current === lang ? "bg-primary-tint text-primary" : "text-muted hover:text-fg",
          )}
          title={t(`language.${lang}`)}
        >
          {lang === "kk" ? "ҚАЗ" : lang === "ru" ? "РУС" : "ENG"}
          <span className="sr-only"> — {t(`language.${lang}`)}</span>
        </button>
      ))}
    </div>
  );
}

const THEMES: { value: Theme; icon: typeof Sun }[] = [
  { value: "light", icon: Sun },
  { value: "dark", icon: Moon },
  { value: "system", icon: Monitor },
];

export function ThemeToggle({ className }: { className?: string }) {
  const { t } = useTranslation();
  const { theme, setTheme } = useTheme();
  return (
    <div
      role="group"
      aria-label={t("theme.label")}
      className={cn("inline-flex rounded-[var(--radius-control)] border border-line bg-surface p-0.5", className)}
    >
      {THEMES.map(({ value, icon: Icon }) => (
        <button
          key={value}
          type="button"
          aria-pressed={theme === value}
          aria-label={t(`theme.${value}`)}
          title={t(`theme.${value}`)}
          onClick={() => setTheme(value)}
          className={cn(
            "inline-flex size-7 items-center justify-center rounded-[calc(var(--radius-control)-2px)] transition-colors duration-[var(--duration-fast-min)]",
            theme === value ? "bg-primary-tint text-primary" : "text-muted hover:text-fg",
          )}
        >
          <Icon className="size-4" aria-hidden="true" />
        </button>
      ))}
    </div>
  );
}
