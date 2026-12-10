import "@/features/legal/locales";

import { KeyRound } from "lucide-react";
import { useTranslation } from "react-i18next";
import { Link, useSearchParams } from "react-router";

import { PurposeNote } from "@/components/layout/LegalFooter";
import { buttonClasses } from "@/components/ui/Button";
import { LanguageSwitcher, PageHeader } from "@/components/ui/Header";
import { Tabs } from "@/components/ui/Tabs";
import { useCurrentUser } from "@/features/auth/guards";
import { PrivacyTab } from "@/features/legal/PrivacyTab";

type Tab = "general" | "privacy";

/** `/student/profile`: interface language, password, and the Privacy tab (ТЗ 12 §4; `?tab=privacy`). */
export function ProfilePage() {
  const { t } = useTranslation(["student", "legal"]);
  const me = useCurrentUser();
  const [params, setParams] = useSearchParams();
  const tab: Tab = params.get("tab") === "privacy" ? "privacy" : "general";
  return (
    <div className="flex max-w-2xl flex-col gap-6">
      <PageHeader title={t("student:profile.title")} description={`${me.user.fullName} · ${me.user.userName}`} />
      <Tabs<Tab>
        label={t("student:profile.title")}
        value={tab}
        onChange={(next) => setParams(next === "general" ? {} : { tab: next }, { replace: true })}
        items={[
          { value: "general", label: t("student:profile.general") },
          { value: "privacy", label: t("legal:privacyTab.tab") },
        ]}
      >
        {(value) =>
          value === "privacy" ? (
            <PrivacyTab />
          ) : (
            <div className="flex flex-col gap-6">
              <section className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-5">
                <h2 className="text-sm font-semibold text-fg">{t("student:profile.language")}</h2>
                <p className="text-sm text-muted">{t("student:profile.languageHint")}</p>
                <LanguageSwitcher className="self-start" />
              </section>
              <section className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-5">
                <h2 className="text-sm font-semibold text-fg">{t("student:profile.password")}</h2>
                <Link
                  to="/change-password?returnTo=/student/profile"
                  className={buttonClasses("secondary", "md", "self-start")}
                >
                  <KeyRound className="size-4" aria-hidden="true" />
                  {t("student:profile.changePassword")}
                </Link>
              </section>
              <PurposeNote />
            </div>
          )
        }
      </Tabs>
    </div>
  );
}
