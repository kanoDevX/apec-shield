import { ClipboardList } from "lucide-react";
import { useTranslation } from "react-i18next";

import { PageHeader } from "@/components/ui/Header";
import { EmptyState } from "@/components/ui/States";
import { RoleLayout } from "@/features/auth/components/RoleLayout";

/** Student area shell (lazy chunk). Screens arrive in the following prompts. */
export function StudentLayout() {
  const { t } = useTranslation("student");
  return (
    <RoleLayout
      nav={[
        {
          label: t("nav.group"),
          items: [{ to: "/student", label: t("nav.dashboard"), icon: ClipboardList, end: true }],
        },
      ]}
    />
  );
}

export function StudentHome() {
  const { t } = useTranslation("student");
  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t("home.title")} />
      <EmptyState title={t("home.title")} description={t("home.text")} icon={ClipboardList} />
    </div>
  );
}
