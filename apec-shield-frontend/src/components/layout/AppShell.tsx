import { LogOut, Menu, PanelLeftClose, PanelLeftOpen, X, type LucideIcon } from "lucide-react";
import { type ReactNode, useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { NavLink, useLocation } from "react-router";

import { Avatar, LanguageSwitcher, ThemeToggle } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { Logo, ShieldMark } from "@/components/ui/Logo";
import { cn } from "@/lib/cn";
import type { Language } from "@/lib/preferences";

import { CookieNotice, SiteFooter } from "./LegalFooter";

export type NavItem = { to: string; label: string; icon: LucideIcon; count?: number; end?: boolean };
export type NavGroup = { label?: string; items: readonly NavItem[] };

type Props = {
  nav: readonly NavGroup[];
  user: { name: string; roleLabel: string };
  onSignOut: () => void;
  onLanguageChange?: (lang: Language) => void;
  /** Extra controls in the top bar (notifications bell, prompt 11). */
  topBarExtra?: ReactNode;
  children: ReactNode;
};

/**
 * Work-screen layout (R1 grouped sidebar, collapsing to an icon rail like R6/R9).
 * The collapsed state is kept in memory only (web storage is reserved for theme and language).
 */
export function AppShell({ nav, user, onSignOut, onLanguageChange, topBarExtra, children }: Props) {
  const { t } = useTranslation();
  const [collapsed, setCollapsed] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);
  const location = useLocation();
  const mainRef = useRef<HTMLElement>(null);

  useEffect(() => setMobileOpen(false), [location.pathname]);

  const sidebar = (rail: boolean) => (
    <nav aria-label={t("nav.mainNav")} className="flex flex-1 flex-col gap-5 overflow-y-auto px-3 py-4">
      {nav.map((group, gi) => (
        <div key={gi} className="flex flex-col gap-0.5">
          {group.label && !rail ? (
            <p className="px-3 pb-1.5 text-[11px] font-semibold tracking-wide text-muted uppercase">{group.label}</p>
          ) : null}
          {group.label && rail && gi > 0 ? <span className="mx-3 mb-2 h-px bg-line" aria-hidden="true" /> : null}
          <ul className="flex flex-col gap-0.5">
            {group.items.map((item) => (
              <li key={item.to}>
                <NavLink
                  to={item.to}
                  end={item.end ?? false}
                  title={rail ? item.label : undefined}
                  className={({ isActive }) =>
                    cn(
                      "relative flex items-center gap-3 rounded-[var(--radius-control)] px-3 py-2 text-sm transition-colors duration-[var(--duration-fast-min)]",
                      rail && "justify-center px-0",
                      isActive
                        ? "bg-primary-tint font-semibold text-primary before:absolute before:top-1.5 before:bottom-1.5 before:-left-3 before:w-1 before:rounded-r before:bg-primary"
                        : "text-fg hover:bg-sunken",
                    )
                  }
                >
                  <item.icon className="size-[18px] shrink-0" aria-hidden="true" />
                  <span className={cn("flex-1 truncate", rail && "sr-only")}>{item.label}</span>
                  {item.count !== undefined && !rail ? (
                    <span className="rounded-full bg-sunken px-2 text-xs text-muted tabular-nums">{item.count}</span>
                  ) : null}
                </NavLink>
              </li>
            ))}
          </ul>
        </div>
      ))}
    </nav>
  );

  return (
    <div className="flex min-h-dvh bg-canvas">
      <a
        href="#main"
        onClick={(e) => {
          e.preventDefault();
          mainRef.current?.focus();
        }}
        className="sr-only z-[70] rounded-lg bg-primary px-4 py-2 text-on-primary focus:not-sr-only focus:fixed focus:top-3 focus:left-3"
      >
        {t("nav.skipToContent")}
      </a>

      {/* Desktop sidebar */}
      <aside
        className={cn(
          "sticky top-0 hidden h-dvh shrink-0 flex-col border-r border-line bg-surface transition-[width] print:hidden duration-[var(--duration-medium-min)] ease-standard lg:flex",
          collapsed ? "w-[72px]" : "w-64",
        )}
      >
        <div className={cn("flex h-16 items-center border-b border-line px-4", collapsed && "justify-center px-0")}>
          {collapsed ? <ShieldMark size={30} title="APEC Shield" /> : <Logo size="sm" />}
        </div>
        {sidebar(collapsed)}
        <div className={cn("border-t border-line p-3", collapsed && "flex justify-center")}>
          <IconButton
            label={t("nav.toggleSidebar")}
            icon={collapsed ? <PanelLeftOpen /> : <PanelLeftClose />}
            onClick={() => setCollapsed((c) => !c)}
            aria-expanded={!collapsed}
          />
        </div>
      </aside>

      {/* Mobile sidebar */}
      {mobileOpen ? (
        <div className="fixed inset-0 z-50 lg:hidden">
          <button
            type="button"
            className="absolute inset-0 bg-ink-900/45"
            aria-label={t("actions.close")}
            onClick={() => setMobileOpen(false)}
          />
          <aside className="relative flex h-full w-72 max-w-[85vw] flex-col bg-surface shadow-high animate-[drawer-in_var(--duration-medium-min)_var(--ease-entrance)]">
            <div className="flex h-16 items-center justify-between border-b border-line px-4">
              <Logo size="sm" />
              <IconButton label={t("actions.close")} icon={<X />} onClick={() => setMobileOpen(false)} />
            </div>
            {sidebar(false)}
          </aside>
        </div>
      ) : null}

      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-30 flex h-16 print:hidden items-center gap-3 border-b border-line bg-surface/90 px-4 backdrop-blur supports-[backdrop-filter]:bg-surface/75 sm:px-6">
          <IconButton
            className="lg:hidden"
            label={t("nav.openMenu")}
            icon={<Menu />}
            onClick={() => setMobileOpen(true)}
          />
          <div className="flex-1" />
          {topBarExtra}
          <LanguageSwitcher
            className="hidden sm:inline-flex"
            {...(onLanguageChange ? { onChange: onLanguageChange } : {})}
          />
          <ThemeToggle className="hidden sm:inline-flex" />
          <UserMenu user={user} onSignOut={onSignOut} />
        </header>

        <main
          id="main"
          ref={mainRef}
          tabIndex={-1}
          className="mx-auto w-full max-w-[1400px] flex-1 px-4 py-6 outline-none sm:px-6 lg:px-8"
        >
          {children}
        </main>
        <SiteFooter />
        <CookieNotice />
      </div>
    </div>
  );
}

function UserMenu({ user, onSignOut }: { user: Props["user"]; onSignOut: () => void }) {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    const onDown = (e: PointerEvent) => {
      if (!ref.current?.contains(e.target as Node)) setOpen(false);
    };
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && setOpen(false);
    document.addEventListener("pointerdown", onDown);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onDown);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  return (
    <div ref={ref} className="relative">
      <button
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label={t("nav.userMenu")}
        onClick={() => setOpen((o) => !o)}
        className="flex items-center gap-2.5 rounded-[var(--radius-control)] py-1 pr-2 pl-1 hover:bg-sunken"
      >
        <Avatar name={user.name} size="sm" />
        <span className="hidden flex-col text-left leading-tight md:flex">
          <span className="text-sm font-semibold text-fg">{user.name}</span>
          <span className="text-xs text-muted">{user.roleLabel}</span>
        </span>
      </button>
      {open ? (
        <div
          role="menu"
          className="absolute right-0 z-40 mt-2 w-60 rounded-[var(--radius-card)] border border-line bg-raised p-1.5 shadow-med animate-[toast-in_var(--duration-fast)_var(--ease-entrance)]"
        >
          <div className="flex flex-col gap-2 px-3 py-2 sm:hidden">
            <LanguageSwitcher />
            <ThemeToggle />
          </div>
          <button
            type="button"
            role="menuitem"
            onClick={() => {
              setOpen(false);
              onSignOut();
            }}
            className="flex w-full items-center gap-2.5 rounded-lg px-3 py-2 text-sm text-fg hover:bg-sunken"
          >
            <LogOut className="size-4 text-muted" aria-hidden="true" />
            {t("nav.signOut")}
          </button>
        </div>
      ) : null}
    </div>
  );
}
