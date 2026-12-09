import "@/features/teacher/locales";
import { LayoutDashboard } from "lucide-react";
import { useTranslation } from "react-i18next";

import { RoleLayout } from "@/features/auth/components/RoleLayout";

/** Teacher area shell (lazy chunk). */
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
