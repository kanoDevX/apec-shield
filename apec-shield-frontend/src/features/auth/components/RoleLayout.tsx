import { useCallback } from "react";
import { useTranslation } from "react-i18next";
import { Outlet, useNavigate } from "react-router";

import { AppShell, type NavGroup } from "@/components/layout/AppShell";
import { LanguageSyncContext } from "@/components/ui/Header";
import { useToast } from "@/components/ui/Toast";
import { NotificationBell } from "@/features/notifications/NotificationBell";
import type { Language } from "@/lib/preferences";

import { useLogout, useUpdatePreferences } from "../api";
import { useCurrentUser } from "../guards";
import { SessionExpiryWatcher } from "./SessionExpiryWatcher";

/** AppShell for a signed-in role: sign-out, language saved to the profile, staff session warning. */
export function RoleLayout({ nav }: { nav: readonly NavGroup[] }) {
  const { t } = useTranslation(["auth", "errors"]);
  const me = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();
  const logout = useLogout();
  const preferences = useUpdatePreferences();

  const signOut = useCallback(() => {
    logout.mutate(undefined, {
      onSettled: () => {
        navigate("/login", { replace: true });
        toast.show({ title: t("auth:signedOut"), tone: "info" });
      },
    });
  }, [logout, navigate, toast, t]);

  const expired = useCallback(() => {
    logout.mutate(undefined, {
      onSettled: () => {
        navigate("/login", { replace: true });
        toast.show({ title: t("auth:session.expired"), tone: "warning" });
      },
    });
  }, [logout, navigate, toast, t]);

  const saveLanguage = useCallback(
    (lang: Language) => {
      preferences.mutate(
        { preferredLanguage: lang },
        { onError: () => toast.show({ title: t("errors:generic"), tone: "danger" }) },
      );
    },
    [preferences, toast, t],
  );

  return (
    <LanguageSyncContext value={saveLanguage}>
      <AppShell
        nav={nav}
        user={{ name: me.user.fullName, roleLabel: t(`auth:roles.${me.user.role}`) }}
        onSignOut={signOut}
        topBarExtra={<NotificationBell role={me.user.role} />}
      >
        <Outlet context={me} />
      </AppShell>
      {me.user.role !== "Student" ? <SessionExpiryWatcher onExpired={expired} onSignOut={signOut} /> : null}
    </LanguageSyncContext>
  );
}
