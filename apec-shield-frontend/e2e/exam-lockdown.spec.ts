/// <reference lib="dom" />
import { expect, test, type Page } from "@playwright/test";

/**
 * Acceptance tests against the real backend. Each test needs a fresh available test for the student
 * (one attempt each), so the ids come from the environment:
 *   E2E_STUDENT_USER, E2E_STUDENT_PASSWORD, E2E_EXAM_TEST_IDS=<id1>,<id2>,<id3>,<id4>
 * The test must use TerminateImmediately, blur tolerance 1500 ms and require full-screen.
 */
const user = process.env.E2E_STUDENT_USER;
const password = process.env.E2E_STUDENT_PASSWORD;
const testIds = (process.env.E2E_EXAM_TEST_IDS ?? "").split(",").filter(Boolean);

test.skip(
  !user || !password || testIds.length < 4,
  "Set E2E_STUDENT_USER, E2E_STUDENT_PASSWORD and 4 ids in E2E_EXAM_TEST_IDS.",
);

async function signIn(page: Page) {
  await page.goto("/login");
  await page.getByLabel("Login").fill(user ?? "");
  await page.getByLabel("Password", { exact: true }).fill(password ?? "");
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveURL(/\/student/);
}

async function startExam(page: Page, testId: string) {
  await page.goto(`/student/tests/${testId}`);
  await page.getByRole("checkbox", { name: "I have read and understand the rules" }).check();
  const start = page.getByRole("button", { name: /Start the test|Continue the test/ });
  await expect(start).toBeEnabled({ timeout: 10_000 });
  await start.click();
  await expect(page).toHaveURL(/\/exam\//);
  await expect(page.locator("[data-question]")).toBeVisible();
}

test("start → answer → finish; the PC clock does not change the timer", async ({ page }) => {
  await page.clock.install();
  await signIn(page);
  await startExam(page, testIds[0] ?? "");
  const timer = page.locator(".font-mono").first();
  const before = await timer.textContent();
  await page.clock.setSystemTime(Date.now() + 2 * 60 * 60 * 1000);
  await page.clock.runFor(1000);
  expect(await timer.textContent()).not.toBe("00:00");
  expect(before).toBeTruthy();

  const first = page.locator("[data-question] input").first();
  await first.click();
  await expect(page.getByText("Saved")).toBeVisible({ timeout: 10_000 });

  // Clipboard and context menu are blocked inside the question area.
  const menu = await page.locator("[data-question]").evaluate((el) => {
    const event = new MouseEvent("contextmenu", { bubbles: true, cancelable: true });
    el.dispatchEvent(event);
    return event.defaultPrevented;
  });
  expect(menu).toBe(true);

  await page.getByRole("button", { name: "Finish test" }).first().click();
  await page.getByRole("button", { name: "Finish and submit" }).click();
  await expect(page).toHaveURL(/\/student\/attempts\/.+\/result/);
});

test("switching tab ends the attempt", async ({ page }) => {
  await signIn(page);
  await startExam(page, testIds[1] ?? "");
  await page.evaluate(() => {
    Object.defineProperty(document, "visibilityState", { configurable: true, get: () => "hidden" });
    document.dispatchEvent(new Event("visibilitychange"));
  });
  await expect(page.getByText("The test has ended")).toBeVisible({ timeout: 10_000 });
});

test("an 800 ms blur within a 1500 ms tolerance does not end the attempt", async ({ page }) => {
  await signIn(page);
  await startExam(page, testIds[2] ?? "");
  await page.evaluate(async () => {
    window.dispatchEvent(new Event("blur"));
    await new Promise((r) => setTimeout(r, 800));
    window.dispatchEvent(new Event("focus"));
  });
  await page.waitForTimeout(2000);
  await expect(page.getByText("The test has ended")).toHaveCount(0);
  await expect(page.locator("[data-question]")).toBeVisible();
});

test("opening the same attempt in a second tab ends it", async ({ page, context }) => {
  await signIn(page);
  await startExam(page, testIds[3] ?? "");
  const second = await context.newPage();
  await second.goto(page.url());
  await expect(page.getByText("The test has ended")).toBeVisible({ timeout: 15_000 });
});
