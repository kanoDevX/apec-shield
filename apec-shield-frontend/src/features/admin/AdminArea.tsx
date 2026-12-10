import "@/features/admin/locales";
import {
  BookOpen,
  FileSpreadsheet,
  LayoutDashboard,
  ScrollText,
  Settings,
  ShieldCheck,
  Users,
  UserCheck,
  UsersRound,
} from "lucide-react";
import { useTranslation } from "react-i18next";

import { RoleLayout } from "@/features/auth/components/RoleLayout";

/** Admin area shell (lazy chunk). Screens are lazy routes under it (see app/router.tsx). */
export function AdminLayout() {
  const { t } = useTranslation("admin");
  return (
    <RoleLayout
      nav={[
        {
          label: t("nav.group"),
          items: [{ to: "/admin", label: t("nav.dashboard"), icon: LayoutDashboard, end: true }],
        },
        {
          label: t("nav.people"),
          items: [
            { to: "/admin/users", label: t("nav.users"), icon: Users, end: true },
            { to: "/admin/users/import", label: t("nav.import"), icon: FileSpreadsheet },
            { to: "/admin/groups", label: t("nav.groups"), icon: UsersRound },
          ],
        },
        {
          label: t("nav.content"),
          items: [
            { to: "/admin/modules", label: t("nav.modules"), icon: BookOpen },
            { to: "/admin/audit", label: t("nav.audit"), icon: ScrollText },
          ],
        },
        {
          label: t("nav.system"),
          items: [
            { to: "/admin/settings", label: t("nav.settings"), icon: Settings },
            { to: "/admin/privacy", label: t("nav.privacy"), icon: ShieldCheck },
            { to: "/admin/guardian-consents", label: t("nav.guardians"), icon: UserCheck },
          ],
        },
      ]}
    />
  );
}
