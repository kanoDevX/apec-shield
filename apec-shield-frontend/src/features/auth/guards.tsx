import { useEffect, useRef } from "react";
import { Navigate, Outlet, useLocation, useOutletContext } from "react-router";

import { ErrorState, Skeleton } from "@/components/ui/States";
import { currentLanguage, setLanguage } from "@/lib/i18n";
import { loginPath } from "@/lib/safe-redirect";

import { useMe, type MeResponse, type Role } from "./api";
import { pathForScope } from "./routing";

/** Full-page placeholder while `/auth/me` loads (no layout shift into the shell). */
export function PageLoader() {
  return (
    <div className="flex min-h-dvh items-center justify-center bg-canvas p-6" aria-busy="true">
      <div className="flex w-full max-w-sm flex-col gap-3">
        <Skeleton className="h-6 w-1/2" />
        <Skeleton className="h-4 w-full" />
        <Skeleton className="h-4 w-5/6" />
      </div>
    </div>
  );
}

/**
 * Signed-in area. UX only: the server enforces every permission.
 * Applies the profile language once (source order: profile → stored → en).
 */
export function RequireAuth() {
  const location = useLocation();
  const me = useMe();
  const languageApplied = useRef(false);

  useEffect(() => {
    const lang = me.data?.user.preferredLanguage;
    if (lang && !languageApplied.current) {
      languageApplied.current = true;
      if (lang !== currentLanguage()) void setLanguage(lang);
    }
  }, [me.data?.user.preferredLanguage]);

  if (me.isPending) return <PageLoader />;
  if (me.isError) {
    return (
      <div className="flex min-h-dvh items-center justify-center bg-canvas p-6">
        <ErrorState onRetry={() => void me.refetch()} />
      </div>
    );
  }
  if (!me.data) return <Navigate to={loginPath(location.pathname + location.search)} replace />;

  const limited = pathForScope(me.data.scope);
  if (limited) return <Navigate to={limited} replace />;

  return <Outlet context={me.data} />;
}

export function useCurrentUser(): MeResponse {
  return useOutletContext<MeResponse>();
}

/** Role gate inside {@link RequireAuth}; other roles see 403. */
export function RequireRole({ roles }: { roles: readonly Role[] }) {
  const me = useCurrentUser();
  if (!roles.includes(me.user.role)) return <Navigate to="/403" replace />;
  return <Outlet context={me} />;
}

/**
 * Limited-scope pages (`/change-password`, `/mfa/enroll`): need some session; the MFA enrollment
 * page only makes sense for the MfaEnroll scope.
 */
export function RequireSession({ scope }: { scope?: MeResponse["scope"] }) {
  const location = useLocation();
  const me = useMe();
  if (me.isPending) return <PageLoader />;
  if (!me.data) return <Navigate to={loginPath(location.pathname)} replace />;
  if (scope && me.data.scope !== scope) {
    return <Navigate to={pathForScope(me.data.scope) ?? "/"} replace />;
  }
  return <Outlet context={me.data} />;
}
