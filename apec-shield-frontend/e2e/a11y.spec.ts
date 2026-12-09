/// <reference lib="dom" />
import AxeBuilder from "@axe-core/playwright";
import { expect, test, type Page } from "@playwright/test";

import { account, pagesFor, type Role, settle, signIn, usePreferences } from "./helpers";

/** Prompt 08 §2: axe on the main pages, light and dark — no serious or critical violations. */
async function audit(page: Page, label: string) {
  const result = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"]).analyze();
  const blocking = result.violations.filter((v) => v.impact === "serious" || v.impact === "critical");
  expect(
    blocking.map((v) => `${label}: ${v.id} (${v.impact}) — ${v.nodes.map((n) => n.target.join(" ")).join(", ")}`),
  ).toEqual([]);
}

for (const theme of ["light", "dark"] as const) {
  test(`login page (${theme})`, async ({ page }) => {
    await usePreferences(page, { theme });
    await page.goto("/login");
    await settle(page);
    await audit(page, `/login ${theme}`);
  });

  for (const role of ["teacher", "student", "admin"] as const satisfies readonly Role[]) {
    test(`${role} pages (${theme})`, async ({ page }) => {
      test.skip(!account(role), `Set E2E_${role.toUpperCase()}_USER / _PASSWORD.`);
      await usePreferences(page, { theme });
      await signIn(page, role);
      for (const path of pagesFor(role)) {
        await page.goto(path);
        await settle(page);
        await audit(page, `${path} ${theme}`);
      }
    });
  }
}
