import { lazy, Suspense, useState, type ReactNode } from "react";
import { useTranslation } from "react-i18next";

import { shouldShowFx } from "@/components/fx/Topography";
import { AuthShell } from "@/components/layout/AuthShell";

const Topography = lazy(() => import("@/components/fx/Topography"));

/** AuthShell with the brand copy and the lazy Topography background. */
export function AuthLayout({ children }: { children: ReactNode }) {
  const { t } = useTranslation("auth");
  const [fx] = useState(shouldShowFx);
  return (
    <AuthShell
      brandTitle={t("brand.title")}
      brandText={t("brand.text")}
      background={
        fx ? (
          <Suspense fallback={null}>
            <Topography />
          </Suspense>
        ) : undefined
      }
    >
      {children}
    </AuthShell>
  );
}
