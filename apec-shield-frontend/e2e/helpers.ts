/// <reference lib="dom" />
import { expect, type Page } from "@playwright/test";

/**
 * Shared e2e helpers. Accounts and ids come from the environment only (seeded test data, never committed):
 *   E2E_TEACHER_USER / E2E_TEACHER_PASSWORD, E2E_STUDENT_USER / E2E_STUDENT_PASSWORD,
 *   E2E_ADMIN_USER / E2E_ADMIN_PASSWORD, E2E_TEST_ID (a published test of the teacher), E2E_MODULE_ID.
 * Accounts that use TOTP are not supported here: seed the e2e accounts without MFA in the test environment.
 */
export type Role = "teacher" | "student" | "admin";

export function account(role: Role): { user: string; password: string } | null {
  const user = process.env[`E2E_${role.toUpperCase()}_USER`];
  const password = process.env[`E2E_${role.toUpperCase()}_PASSWORD`];
  return user && password ? { user, password } : null;
}

export async function signIn(page: Page, role: Role): Promise<void> {
  const creds = account(role);
  if (!creds) throw new Error(`E2E_${role.toUpperCase()}_USER / _PASSWORD missing`);
  await page.goto("/login");
  await page.locator("input[autocomplete='username']").fill(creds.user);
  await page.locator("input[type='password']").first().fill(creds.password);
  await page.locator("form button[type='submit']").click();
  await expect(page).toHaveURL(new RegExp(`/${role}`), { timeout: 15_000 });
}

/** Main pages per role (prompt 08 §2: login, teacher home, builder, results, exam entry). */
export function pagesFor(role: Role): string[] {
  const testId = process.env.E2E_TEST_ID;
  const moduleId = process.env.E2E_MODULE_ID;
  if (role === "teacher") {
    return [
      "/teacher",
      ...(moduleId ? [`/teacher/modules/${moduleId}`, `/teacher/modules/${moduleId}/statistics`] : []),
      ...(testId
        ? [
            `/teacher/tests/${testId}/edit`,
            `/teacher/tests/${testId}/results`,
            `/teacher/tests/${testId}/statistics`,
            `/teacher/tests/${testId}/live`,
          ]
        : []),
    ];
  }
  if (role === "student") return ["/student", "/student/profile"];
  return ["/admin", "/admin/users", "/admin/audit"];
}

/** Waits until the SPA has rendered real content (not the skeleton). */
export async function settle(page: Page): Promise<void> {
  await page.waitForLoadState("networkidle");
  await expect(page.locator("main, [role='main'], form").first()).toBeVisible();
}

/** Theme and language are the only things the app keeps in web storage; set them before the first script runs. */
export async function usePreferences(page: Page, prefs: { theme?: "light" | "dark"; lang?: "en" | "ru" | "kk" }) {
  await page.addInitScript((p) => {
    if (p.theme) window.localStorage.setItem("theme", p.theme);
    if (p.lang) window.localStorage.setItem("lang", p.lang);
  }, prefs);
}
