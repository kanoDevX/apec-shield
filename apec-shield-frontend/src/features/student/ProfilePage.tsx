import { KeyRound } from "lucide-react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { buttonClasses } from "@/components/ui/Button";
import { LanguageSwitcher, PageHeader } from "@/components/ui/Header";
import { useCurrentUser } from "@/features/auth/guards";

/** `/student/profile`: interface language and password change. */
export function ProfilePage() {
  const { t } = useTranslation("student");
  const me = useCurrentUser();
  return (
    <div className="flex max-w-xl flex-col gap-6">
      <PageHeader title={t("profile.title")} description={`${me.user.fullName} · ${me.user.userName}`} />
      <section className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-5">
        <h2 className="text-sm font-semibold text-fg">{t("profile.language")}</h2>
        <p className="text-sm text-muted">{t("profile.languageHint")}</p>
        <LanguageSwitcher className="self-start" />
      </section>
      <section className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-5">
        <h2 className="text-sm font-semibold text-fg">{t("profile.password")}</h2>
        <Link
          to="/change-password?returnTo=/student/profile"
          className={buttonClasses("secondary", "md", "self-start")}
        >
          <KeyRound className="size-4" aria-hidden="true" />
          {t("profile.changePassword")}
        </Link>
      </section>
    </div>
  );
}
