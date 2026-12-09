/// <reference lib="dom" />
import { expect, test, type Page } from "@playwright/test";

import { account, pagesFor, type Role, settle, signIn } from "./helpers";

/**
 * Prompt 08 §1 #14: after a full flow through every role's pages, web storage holds only the theme / language /
 * cookie-notice preferences, IndexedDB is empty and no token is readable from script. With E2E_EXPECT_CSP=1 (the
 * built SPA served by the API) the page must also run under the backend CSP without a single violation.
 */
const ALLOWED_KEYS = new Set(["theme", "lang", "cookieNotice"]);

async function inspectStorage(page: Page) {
  return page.evaluate(async () => {
    const local = Object.keys(window.localStorage).map((k) => [k, window.localStorage.getItem(k) ?? ""] as const);
    const session = Object.keys(window.sessionStorage);
    const dbs = "databases" in indexedDB ? await indexedDB.databases() : [];
    return { local, session, dbs: dbs.map((d) => d.name ?? ""), cookies: document.cookie };
  });
}

function watchCsp(page: Page): string[] {
  const violations: string[] = [];
  page.on("console", (msg) => {
    if (/Content[- ]Security[- ]Policy|CSP/i.test(msg.text())) violations.push(msg.text());
  });
  return violations;
}

for (const role of ["teacher", "student", "admin"] as const satisfies readonly Role[]) {
  test(`${role}: no tokens or personal data in browser storage`, async ({ page }) => {
    test.skip(!account(role), `Set E2E_${role.toUpperCase()}_USER / _PASSWORD.`);
    const violations = watchCsp(page);
    await signIn(page, role);
    for (const path of pagesFor(role)) {
      await page.goto(path);
      await settle(page);
    }

    const storage = await inspectStorage(page);
    for (const [key, value] of storage.local) {
      expect(ALLOWED_KEYS.has(key), `localStorage key ${key}`).toBe(true);
      expect(value).toMatch(/^(light|dark|system|en|ru|kk|1)$/);
    }
    expect(storage.session).toEqual([]);
    expect(storage.dbs).toEqual([]);
    // Session cookies (as_access, as_refresh, as_exam …) are HttpOnly: script may only see the CSRF request token.
    for (const cookie of storage.cookies
      .split(";")
      .map((c) => c.trim().split("=")[0])
      .filter(Boolean)) {
      expect(cookie).toBe("XSRF-TOKEN");
    }
    if (process.env.E2E_EXPECT_CSP === "1") expect(violations).toEqual([]);
  });
}

test("the SPA is served with a strict CSP and no inline script", async ({ page }) => {
  test.skip(process.env.E2E_EXPECT_CSP !== "1", "Set E2E_EXPECT_CSP=1 when the API serves the built SPA.");
  const response = await page.goto("/login");
  const csp = response?.headers()["content-security-policy"] ?? "";
  expect(csp).toContain("script-src 'self'");
  expect(csp).not.toContain("'unsafe-inline'");
  expect(csp).not.toContain("'unsafe-eval'");
  expect(response?.headers()["cache-control"]).toBe("no-cache");
  const inline = await page.evaluate(
    () => [...document.querySelectorAll("script")].filter((s) => !s.src && s.textContent?.trim()).length,
  );
  expect(inline).toBe(0);
});
