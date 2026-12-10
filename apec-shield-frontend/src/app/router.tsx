import type { ComponentType } from "react";
import { Navigate, createBrowserRouter, type RouteObject } from "react-router";

import { PageLoader, RequireAuth, RequireRole, RequireSession } from "@/features/auth/guards";
import { useMe } from "@/features/auth/api";
import { ROLE_HOME } from "@/features/auth/routing";

/** `/` sends each role to its home, or to sign-in. */
function RootRedirect() {
  const me = useMe();
  if (me.isPending) return <PageLoader />;
  return <Navigate to={me.data ? ROLE_HOME[me.data.user.role] : "/login"} replace />;
}

const authPage = (load: () => Promise<{ Component: ComponentType }>): Pick<RouteObject, "lazy"> => ({
  lazy: load,
});

/** The same two notification pages in every role area (one copy keeps the shared entry chunk small). */
const notificationRoutes: RouteObject[] = [
  {
    path: "notifications",
    lazy: async () => {
      const m = await import("@/features/notifications/NotificationsPage");
      return { Component: m.NotificationsPage };
    },
  },
  {
    path: "notifications/settings",
    lazy: async () => {
      const m = await import("@/features/notifications/NotificationsPage");
      return { Component: m.NotificationSettingsPage };
    },
  },
];

export const routes: RouteObject[] = [
  { path: "/", element: <RootRedirect /> },

  // Public auth pages (one lazy chunk each).
  {
    path: "/login",
    ...authPage(async () => ({ Component: (await import("@/features/auth/pages/LoginPage")).LoginPage })),
  },
  { path: "/mfa", ...authPage(async () => ({ Component: (await import("@/features/auth/pages/MfaPage")).MfaPage })) },
  {
    path: "/setup",
    ...authPage(async () => ({ Component: (await import("@/features/auth/pages/SetupPage")).SetupPage })),
  },

  // Limited-scope sessions.
  {
    element: <RequireSession />,
    children: [
      {
        path: "/change-password",
        lazy: async () => ({
          Component: (await import("@/features/auth/pages/ChangePasswordPage")).ChangePasswordPage,
        }),
      },
    ],
  },
  {
    element: <RequireSession scope="MfaEnroll" />,
    children: [
      {
        path: "/mfa/enroll",
        lazy: async () => ({ Component: (await import("@/features/auth/pages/MfaEnrollPage")).MfaEnrollPage }),
      },
    ],
  },

  // Role areas: each is its own chunk, so students never download teacher/admin code.
  {
    element: <RequireAuth />,
    children: [
      {
        path: "/consent",
        lazy: async () => ({ Component: (await import("@/features/settings/ConsentPage")).ConsentPage }),
      },
      {
        element: <RequireRole roles={["Admin"]} />,
        children: [
          {
            path: "/admin",
            lazy: async () => ({ Component: (await import("@/features/admin/AdminArea")).AdminLayout }),
            children: [
              {
                index: true,
                lazy: async () => ({ Component: (await import("@/features/admin/DashboardPage")).DashboardPage }),
              },
              {
                path: "users",
                lazy: async () => ({ Component: (await import("@/features/admin/users/UsersPage")).UsersPage }),
              },
              {
                path: "users/import",
                lazy: async () => ({ Component: (await import("@/features/admin/import/ImportPage")).ImportPage }),
              },
              {
                path: "groups",
                lazy: async () => ({ Component: (await import("@/features/admin/groups/GroupsPage")).GroupsPage }),
              },
              {
                path: "modules",
                lazy: async () => ({ Component: (await import("@/features/admin/modules/ModulesPage")).ModulesPage }),
              },
              {
                path: "audit",
                lazy: async () => ({ Component: (await import("@/features/admin/audit/AuditPage")).AuditPage }),
              },
              {
                path: "settings",
                lazy: async () => ({ Component: (await import("@/features/settings/SettingsPage")).SettingsPage }),
              },
              {
                path: "privacy",
                lazy: async () => ({
                  Component: (await import("@/features/settings/PrivacyAdminPage")).PrivacyAdminPage,
                }),
              },
              { path: "legal", element: <Navigate to="/admin/privacy" replace /> },
              {
                path: "guardian-consents",
                lazy: async () => ({
                  Component: (await import("@/features/legal/GuardianConsentsPage")).GuardianConsentsPage,
                }),
              },
              ...notificationRoutes,
            ],
          },
        ],
      },
      {
        element: <RequireRole roles={["Teacher"]} />,
        children: [
          {
            // Full-screen projector view: outside the teacher layout, nothing but the code (ТЗ 10 §1).
            path: "/teacher/tests/:testId/sessions/:sessionId/projector",
            lazy: async () => ({ Component: (await import("@/features/sessions/ProjectorPage")).ProjectorPage }),
          },
          {
            path: "/teacher",
            lazy: async () => ({ Component: (await import("@/features/teacher/TeacherArea")).TeacherLayout }),
            children: [
              {
                index: true,
                lazy: async () => ({ Component: (await import("@/features/teacher/TeacherHome")).TeacherHome }),
              },
              {
                path: "modules/:moduleId/gradebook",
                lazy: async () => ({ Component: (await import("@/features/records/GradebookPage")).GradebookPage }),
              },
              {
                path: "tests/:testId/appeals",
                lazy: async () => ({ Component: (await import("@/features/records/AppealsPage")).AppealsPage }),
              },
              {
                path: "tests/:testId/essays",
                lazy: async () => ({ Component: (await import("@/features/records/EssayQueuePage")).EssayQueuePage }),
              },
              ...notificationRoutes,
              {
                path: "modules/:moduleId",
                lazy: async () => ({ Component: (await import("@/features/teacher/ModulePage")).ModulePage }),
              },
              {
                path: "tests/:testId/edit",
                lazy: async () => ({
                  Component: (await import("@/features/teacher/builder/TestBuilderPage")).TestBuilderPage,
                }),
              },
              {
                path: "tests/:testId/sessions/:sessionId",
                lazy: async () => ({ Component: (await import("@/features/sessions/LobbyPage")).LobbyPage }),
              },
              {
                path: "tests/:testId/overrides",
                lazy: async () => ({ Component: (await import("@/features/sessions/OverridesPage")).OverridesPage }),
              },
              {
                path: "tests/:testId/preview",
                lazy: async () => ({ Component: (await import("@/features/teacher/PreviewPage")).PreviewPage }),
              },
              {
                path: "tests/:testId/results",
                lazy: async () => ({ Component: (await import("@/features/results/ResultsPage")).ResultsPage }),
              },
              {
                path: "tests/:testId/live",
                lazy: async () => ({ Component: (await import("@/features/results/LiveMonitorPage")).LiveMonitorPage }),
              },
              {
                path: "tests/:testId/statistics",
                lazy: async () => ({ Component: (await import("@/features/results/StatisticsPage")).StatisticsPage }),
              },
              {
                path: "modules/:moduleId/statistics",
                lazy: async () => ({
                  Component: (await import("@/features/results/ModuleStatisticsPage")).ModuleStatisticsPage,
                }),
              },
              {
                path: "attempts/:attemptId",
                lazy: async () => ({
                  Component: (await import("@/features/results/AttemptDetailPage")).AttemptDetailPage,
                }),
              },
              {
                path: "bank",
                lazy: async () => ({ Component: (await import("@/features/bank/BankPage")).BankPage }),
              },
              // AI screens: teacher chunk only, never reachable from student routes (ТЗ 05).
              {
                path: "ai/generate",
                lazy: async () => ({ Component: (await import("@/features/ai/tools/GeneratePage")).GeneratePage }),
              },
              {
                path: "tests/:testId/translate",
                lazy: async () => ({ Component: (await import("@/features/ai/tools/TranslatePage")).TranslatePage }),
              },
              {
                path: "tests/:testId/quality",
                lazy: async () => ({ Component: (await import("@/features/ai/tools/QualityPage")).QualityPage }),
              },
              {
                path: "tests/:testId/import",
                lazy: async () => ({ Component: (await import("@/features/ai/import/ImportPage")).ImportPage }),
              },
              {
                path: "tests/:testId/integrity",
                lazy: async () => ({ Component: (await import("@/features/ai/integrity/CohortPage")).CohortPage }),
              },
              {
                path: "attempts/:attemptId/integrity",
                lazy: async () => ({
                  Component: (await import("@/features/ai/integrity/CohortPage")).AttemptIntegrityPage,
                }),
              },
            ],
          },
        ],
      },
      {
        element: <RequireRole roles={["Student"]} />,
        children: [
          {
            path: "/student",
            lazy: async () => ({ Component: (await import("@/features/student/StudentArea")).StudentLayout }),
            children: [
              {
                index: true,
                lazy: async () => ({ Component: (await import("@/features/student/StudentArea")).StudentHome }),
              },
              {
                path: "tests/:testId",
                lazy: async () => ({ Component: (await import("@/features/student/PreExamPage")).PreExamPage }),
              },
              {
                path: "join",
                lazy: async () => ({
                  Component: (await import("@/features/sessions/JoinSessionPage")).JoinSessionPage,
                }),
              },
              {
                path: "sessions/:sessionId",
                lazy: async () => ({
                  Component: (await import("@/features/sessions/WaitingRoomPage")).WaitingRoomPage,
                }),
              },
              {
                path: "attempts/:attemptId/result",
                lazy: async () => ({ Component: (await import("@/features/student/ResultPage")).ResultPage }),
              },
              {
                path: "profile",
                lazy: async () => ({ Component: (await import("@/features/student/ProfilePage")).ProfilePage }),
              },
              {
                path: "grades",
                lazy: async () => ({
                  Component: (await import("@/features/records/StudentGradesPage")).StudentGradesPage,
                }),
              },
              ...notificationRoutes,
            ],
          },
          {
            path: "/exam/:attemptId",
            lazy: async () => ({ Component: (await import("@/features/exam/ExamPage")).ExamPage }),
          },
        ],
      },
    ],
  },

  {
    path: "/privacy",
    lazy: async () => ({ Component: (await import("@/features/legal/PublicPages")).PublicLegalPage }),
  },
  {
    path: "/terms",
    lazy: async () => ({ Component: (await import("@/features/legal/PublicPages")).PublicLegalPage }),
  },
  {
    path: "/cookies",
    lazy: async () => ({ Component: (await import("@/features/legal/PublicPages")).PublicLegalPage }),
  },
  {
    path: "/about",
    lazy: async () => ({ Component: (await import("@/features/legal/PublicPages")).AboutPage }),
  },
  {
    path: "/legal/third-party",
    lazy: async () => ({ Component: (await import("@/features/legal/PublicPages")).ThirdPartyPage }),
  },
  {
    path: "/guardian-consent",
    lazy: async () => ({ Component: (await import("@/features/legal/PublicPages")).GuardianConsentPage }),
  },
  {
    path: "/email/unsubscribe",
    lazy: async () => ({ Component: (await import("@/features/legal/PublicPages")).UnsubscribePage }),
  },
  {
    // Public QR check for issued PDFs (ТЗ 11 §3): no sign-in, no personal data.
    path: "/verify/:docId",
    lazy: async () => ({ Component: (await import("@/features/records/VerifyPage")).VerifyPage }),
  },
  { path: "/403", lazy: async () => ({ Component: (await import("@/features/errors/StatusPages")).ForbiddenPage }) },

  // Design-system demo: development builds only.
  ...(import.meta.env.DEV
    ? [
        {
          path: "/demo",
          lazy: async () => ({ Component: (await import("@/features/demo/DemoPage")).DemoPage }),
        },
        {
          path: "/demo/auth",
          lazy: async () => ({ Component: (await import("@/features/demo/DemoAuthPage")).DemoAuthPage }),
        },
      ]
    : []),

  { path: "*", lazy: async () => ({ Component: (await import("@/features/errors/StatusPages")).NotFoundPage }) },
];

export const router = createBrowserRouter(routes);
