/// <reference lib="dom" />
import { expect, test, type Page } from "@playwright/test";

import { account, pagesFor, settle, signIn, usePreferences } from "./helpers";

/**
 * Prompt 08 design inputs:
 *  - reduced motion: no running transform animations and no decorative canvas background;
 *  - visual sanity: light/dark × en/ru/kk screenshots (attached to the report for review), with the logo visible
 *    and no horizontal overflow from long Kazakh/Russian strings.
 */
async function runningTransformAnimations(page: Page): Promise<string[]> {
  return page.evaluate(() =>
    document
      .getAnimations()
      .filter((a) => a.playState === "running")
      .filter((a) => {
        const effect = a.effect as KeyframeEffect | null;
        return effect
          ?.getKeyframes()
          .some((k) => "transform" in k || "translate" in k || "scale" in k || "rotate" in k);
      })
      .map((a) => (a as CSSAnimation).animationName ?? a.id ?? "animation"),
  );
}

async function checkReducedMotion(page: Page, label: string) {
  await settle(page);
  await page.waitForTimeout(600);
  expect(await runningTransformAnimations(page), label).toEqual([]);
  expect(await page.locator("canvas").count(), `${label}: decorative background mounted`).toBe(0);
}

test.describe("reduced motion", () => {
  test.use({ reducedMotion: "reduce" });

  test("login", async ({ page }) => {
    await page.goto("/login");
    await checkReducedMotion(page, "/login");
  });

  test("teacher pages", async ({ page }) => {
    test.skip(!account("teacher"), "Set E2E_TEACHER_USER / _PASSWORD.");
    await signIn(page, "teacher");
    for (const path of pagesFor("teacher")) {
      await page.goto(path);
      await checkReducedMotion(page, path);
    }
  });

  test("student pages", async ({ page }) => {
    test.skip(!account("student"), "Set E2E_STUDENT_USER / _PASSWORD.");
    await signIn(page, "student");
    for (const path of pagesFor("student")) {
      await page.goto(path);
      await checkReducedMotion(page, path);
    }
  });
});

test.describe("visual sanity", () => {
  for (const theme of ["light", "dark"] as const) {
    for (const lang of ["en", "ru", "kk"] as const) {
      test(`login ${theme} ${lang}`, async ({ page }, info) => {
        await usePreferences(page, { theme, lang });
        await page.goto("/login");
        await settle(page);
        await expect(page.locator("html")).toHaveAttribute("lang", lang);
        await expect(page.getByText("APEC").first()).toBeVisible();
        const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
        expect(overflow).toBeLessThanOrEqual(1);
        await info.attach(`login-${theme}-${lang}.png`, {
          body: await page.screenshot({ fullPage: true }),
          contentType: "image/png",
        });
      });

      test(`teacher pages ${theme} ${lang}`, async ({ page }, info) => {
        test.skip(!account("teacher"), "Set E2E_TEACHER_USER / _PASSWORD.");
        await usePreferences(page, { theme, lang });
        await signIn(page, "teacher");
        for (const path of pagesFor("teacher")) {
          await page.goto(path);
          await settle(page);
          const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
          expect(overflow, path).toBeLessThanOrEqual(1);
          await info.attach(`${path.replaceAll("/", "_")}-${theme}-${lang}.png`, {
            body: await page.screenshot({ fullPage: true }),
            contentType: "image/png",
          });
        }
      });
    }
  }
});
