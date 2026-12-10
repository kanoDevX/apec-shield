import "@/features/teacher/locales";
import "@/features/bank/locales";
import { Library, LayoutDashboard } from "lucide-react";
import { useTranslation } from "react-i18next";

import { RoleLayout } from "@/features/auth/components/RoleLayout";

/** Teacher area shell (lazy chunk). */
export function TeacherLayout() {
  const { t } = useTranslation(["teacher", "bank"]);
  return (
    <RoleLayout
      nav={[
        {
          label: t("teacher:nav.group"),
          items: [
            { to: "/teacher", label: t("teacher:nav.dashboard"), icon: LayoutDashboard, end: true },
            { to: "/teacher/bank", label: t("bank:nav"), icon: Library },
          ],
        },
      ]}
    />
  );
}
