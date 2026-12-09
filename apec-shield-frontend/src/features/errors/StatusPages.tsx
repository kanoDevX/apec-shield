import { Compass, ShieldOff, type LucideIcon } from "lucide-react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

import { buttonClasses } from "@/components/ui/Button";
import { Logo } from "@/components/ui/Logo";
import { useMe } from "@/features/auth/api";
import { ROLE_HOME } from "@/features/auth/routing";

function StatusPage({ code, icon: Icon, kind }: { code: string; icon: LucideIcon; kind: "forbidden" | "notFound" }) {
  const { t } = useTranslation();
  const me = useMe();
  const home = me.data ? ROLE_HOME[me.data.user.role] : "/login";
  return (
    <div className="flex min-h-dvh flex-col bg-canvas">
      <header className="px-6 py-5">
        <Logo size="sm" />
      </header>
      <main id="main" className="flex flex-1 items-center justify-center px-6 pb-16">
        <div className="flex max-w-md flex-col items-center gap-4 text-center">
          <span className="flex size-14 items-center justify-center rounded-2xl bg-primary-tint text-primary">
            <Icon className="size-7" aria-hidden="true" />
          </span>
          <p className="font-mono text-sm text-muted">{code}</p>
          <h1 className="text-2xl font-bold tracking-tight text-fg">{t(`pages.${kind}.title`)}</h1>
          <p className="text-sm text-muted">{t(`pages.${kind}.text`)}</p>
          <Link to={home} className={buttonClasses("primary", "md")}>
            {t(`pages.${kind}.home`)}
          </Link>
        </div>
      </main>
    </div>
  );
}

export function ForbiddenPage() {
  return <StatusPage code="403" icon={ShieldOff} kind="forbidden" />;
}

export function NotFoundPage() {
  return <StatusPage code="404" icon={Compass} kind="notFound" />;
}
