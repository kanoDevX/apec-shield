import { expect, test } from "@playwright/test";

/**
 * ТЗ 05: import a file with 20 mixed questions, fix the review and insert.
 * Needs the AI service running and a teacher with a draft test:
 *   E2E_TEACHER_USER=… E2E_TEACHER_PASSWORD=… E2E_DRAFT_TEST_ID=… npx playwright test ai-import
 */
const user = process.env.E2E_TEACHER_USER;
const password = process.env.E2E_TEACHER_PASSWORD;
const testId = process.env.E2E_DRAFT_TEST_ID;

test.skip(!user || !password || !testId, "Set E2E_TEACHER_USER, E2E_TEACHER_PASSWORD and E2E_DRAFT_TEST_ID.");

function sampleFile(): string {
  const lines: string[] = [];
  for (let i = 1; i <= 20; i++) {
    if (i % 4 === 0) {
      lines.push(`${i}. True or false: crude oil is lighter than water.`, "Answer: True", "");
    } else if (i % 5 === 0) {
      lines.push(`${i}. What is the boiling point of water at sea level in °C?`, "Answer: 100", "");
    } else {
      lines.push(
        `${i}. Which pump type is most common for pipeline crude transport?`,
        "a) Centrifugal *",
        "b) Piston",
        "c) Gear",
        "",
      );
    }
  }
  return lines.join("\n");
}

test("teacher imports, reviews and inserts questions", async ({ page }) => {
  test.setTimeout(6 * 60 * 1000);
  await page.goto("/login");
  await page.getByLabel("Login").fill(user ?? "");
  await page.getByLabel("Password", { exact: true }).fill(password ?? "");
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveURL(/\/teacher/);

  await page.goto(`/teacher/tests/${testId}/import`);
  await page
    .locator('input[type="file"]')
    .setInputFiles({ name: "questions.txt", mimeType: "text/plain", buffer: Buffer.from(sampleFile()) });
  await page.getByRole("button", { name: "Upload and analyse" }).click();
  await expect(page.getByRole("heading", { name: "Review imported questions" })).toBeVisible({
    timeout: 5 * 60 * 1000,
  });

  // Resolve every blocking card: confirm AI suggestions, exclude anything else still blocked.
  for (const box of await page.getByRole("checkbox", { name: /I checked this answer/ }).all()) await box.check();
  const insert = page.getByRole("button", { name: /^Insert \d+ question/ });
  if (await insert.isDisabled()) await page.getByRole("radio", { name: "Only missing answers" }).check();
  for (const box of await page.getByRole("checkbox", { name: "Include" }).all()) {
    if (await insert.isEnabled()) break;
    await box.uncheck();
  }
  await expect(insert).toBeEnabled();
  await insert.click();
  await expect(page).toHaveURL(new RegExp(`/teacher/tests/${testId}/edit`));
  await expect(page.getByText(/questions? added/)).toBeVisible();
});
