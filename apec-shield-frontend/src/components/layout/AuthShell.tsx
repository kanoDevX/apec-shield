import type { ReactNode } from "react";
import { useTranslation } from "react-i18next";

import { LanguageSwitcher, ThemeToggle } from "@/components/ui/Header";
import { AnimatedShieldMark } from "@/components/ui/AnimatedShieldMark";
import { Logo } from "@/components/ui/Logo";
import collegeLogoUrl from "@/assets/apec-college.svg";

import { CookieNotice, LegalLinks } from "./LegalFooter";

/**
 * Sign-in layout (R10, layout only): brand panel on the left, form on the right.
 * No gradients, no social sign-in. Below 1024 px the brand panel collapses to a header strip.
 * Prompt 02 adds the lazy Topography background to the brand panel.
 */
export function AuthShell({
  children,
  brandTitle,
  brandText,
  background,
}: {
  children: ReactNode;
  brandTitle?: ReactNode;
  brandText?: ReactNode;
  /** Decorative background for the brand panel (lazy fx component). */
  background?: ReactNode;
}) {
  const { t } = useTranslation();
  return (
    <div className="flex min-h-dvh flex-col bg-canvas lg:flex-row">
      <aside className="relative flex shrink-0 flex-col overflow-hidden bg-ink-900 text-white lg:w-[44%] lg:max-w-2xl">
        {background ? (
          <div className="pointer-events-none absolute inset-0" aria-hidden="true">
            {background}
          </div>
        ) : null}
        <div className="relative flex items-center justify-between px-6 py-5 lg:px-10 lg:py-8">
          <Logo tone="onDark" size="md" />
        </div>
        <div className="relative hidden flex-1 flex-col justify-end gap-5 px-10 pb-14 lg:flex">
          <AnimatedShieldMark size={88} tone="onDark" />
          {brandTitle ? (
            <h2 className="max-w-md text-3xl leading-tight font-bold tracking-tight">{brandTitle}</h2>
          ) : null}
          {brandText ? <p className="max-w-md text-base text-white/75">{brandText}</p> : null}
        </div>
      </aside>

      <div className="flex flex-1 flex-col">
        <div className="flex items-center justify-end gap-2 px-6 py-4">
          <LanguageSwitcher />
          <ThemeToggle />
        </div>
        <main id="main" className="flex flex-1 items-center justify-center px-6 py-8">
          <div className="w-full max-w-md">{children}</div>
        </main>
        <footer className="flex flex-col items-center justify-center gap-3 px-6 pb-6">
          <img src={collegeLogoUrl} alt={t("collegeName")} className="h-10 w-auto dark:brightness-[1.6]" />
          <LegalLinks />
        </footer>
        <CookieNotice />
      </div>
    </div>
  );
}
