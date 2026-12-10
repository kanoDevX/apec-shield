import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useEffect } from "react";
import { RouterProvider } from "react-router";

import { ToastProvider, useToast } from "@/components/ui/Toast";
import { authKeys } from "@/features/auth/api";
import { markSessionRenewed } from "@/features/auth/session";
import { configureApi, ensureCsrf, isApiError } from "@/lib/api";
import { i18n } from "@/lib/i18n";
import { loginPath } from "@/lib/safe-redirect";

import { router } from "./router";

/** No retries on 4xx: the answer will not change. One retry on network/5xx. */
function shouldRetry(failureCount: number, error: unknown): boolean {
  if (isApiError(error) && error.status < 500) return false;
  return failureCount < 1;
}

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: { staleTime: 30_000, refetchOnWindowFocus: false, retry: shouldRetry },
    mutations: { retry: false },
  },
});

const PUBLIC_PATHS = [
  "/login",
  "/mfa",
  "/setup",
  "/403",
  "/verify",
  "/privacy",
  "/terms",
  "/cookies",
  "/about",
  "/legal",
  "/guardian-consent",
  "/email",
];

/** Connects the API client to the router, query cache and toasts. */
function ApiBridge() {
  const toast = useToast();
  useEffect(() => {
    void ensureCsrf();
    configureApi({
      onRefreshed: () => markSessionRenewed(),
      onSessionExpired: () => {
        // A visitor who was never signed in is not "expired": the guards send them to /login quietly.
        const wasSignedIn = !!queryClient.getQueryData(authKeys.me());
        queryClient.clear();
        if (!wasSignedIn) return;
        const { pathname, search } = window.location;
        if (PUBLIC_PATHS.some((p) => pathname === p || pathname.startsWith(`${p}/`))) return;
        void router.navigate(loginPath(pathname + search), { replace: true });
        toast.show({ title: i18n.t("auth:session.expired"), tone: "warning" });
      },
      onRateLimited: (error) => {
        // Sign-in pages show their own countdown.
        if (error.code === "LOGIN_RATE_LIMITED" || PUBLIC_PATHS.includes(window.location.pathname)) return;
        toast.show({
          title: i18n.t("errors:codes.RATE_LIMITED", { seconds: error.retryAfter ?? 60 }),
          tone: "warning",
          duration: Math.min((error.retryAfter ?? 5) * 1000, 15_000),
        });
      },
      onConsentRequired: () => {
        // A new Terms / Privacy version must be accepted before anything else (ТЗ 11 §8).
        const { pathname, search } = window.location;
        if (pathname === "/consent") return;
        void queryClient.invalidateQueries({ queryKey: ["consent"] });
        void router.navigate(`/consent?next=${encodeURIComponent(pathname + search)}`, { replace: true });
      },
    });
  }, [toast]);
  return null;
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <ToastProvider>
        <ApiBridge />
        <RouterProvider router={router} />
      </ToastProvider>
    </QueryClientProvider>
  );
}
