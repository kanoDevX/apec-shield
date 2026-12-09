import { LayoutDashboard } from "lucide-react";
import { useTranslation } from "react-i18next";

import { PageHeader } from "@/components/ui/Header";
import { EmptyState } from "@/components/ui/States";
import { RoleLayout } from "@/features/auth/components/RoleLayout";

/** Teacher area shell (lazy chunk). Screens arrive in the following prompts. */
export function TeacherLayout() {
  const { t } = useTranslation("teacher");
  return (
    <RoleLayout
      nav={[
        {
          label: t("nav.group"),
          items: [{ to: "/teacher", label: t("nav.dashboard"), icon: LayoutDashboard, end: true }],
        },
      ]}
    />
  );
}

export function TeacherHome() {
  const { t } = useTranslation("teacher");
  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t("home.title")} />
      <EmptyState title={t("home.title")} description={t("home.text")} icon={LayoutDashboard} />
    </div>
  );
}
