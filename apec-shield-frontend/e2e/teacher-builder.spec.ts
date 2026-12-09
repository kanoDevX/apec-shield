import { expect, type Page, test } from "@playwright/test";

/**
 * ТЗ 04 acceptance: a teacher creates a module, builds a test with 5 question types, sets the language
 * to RU and publishes it in under 10 minutes. Needs a running stack and a teacher account:
 *   E2E_TEACHER_USER=… E2E_TEACHER_PASSWORD=… npx playwright test
 */
const user = process.env.E2E_TEACHER_USER;
const password = process.env.E2E_TEACHER_PASSWORD;

test.skip(!user || !password, "Set E2E_TEACHER_USER and E2E_TEACHER_PASSWORD to run the teacher flow.");

async function signIn(page: Page) {
  await page.goto("/login");
  await page.getByLabel("Login").fill(user ?? "");
  await page.getByLabel("Password", { exact: true }).fill(password ?? "");
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveURL(/\/teacher/);
}

async function addQuestion(page: Page, typeName: string) {
  await page.getByRole("button", { name: "Add question" }).click();
  await page.getByRole("menuitem", { name: new RegExp(typeName) }).click();
  await expect(page.getByRole("status")).toHaveText(/Saved/, { timeout: 10_000 });
}

test("teacher builds and publishes a 5-type test in RU", async ({ page }) => {
  const started = Date.now();
  const stamp = Date.now().toString(36).toUpperCase();
  await signIn(page);

  await page.getByRole("button", { name: "New module" }).first().click();
  await page.getByLabel("Subject").fill(`E2E Petroleum ${stamp}`);
  await page.getByLabel("Code").fill(`E2E-${stamp}`);
  await page.getByRole("button", { name: "Create module" }).click();
  await expect(page.getByRole("heading", { level: 1, name: `E2E Petroleum ${stamp}` })).toBeVisible();

  await page.getByRole("button", { name: "New test" }).first().click();
  await page.getByLabel("Title").fill("E2E quiz");
  await page.getByLabel("Test language").selectOption("ru");
  await page.getByRole("button", { name: "Create and open builder" }).click();
  await expect(page).toHaveURL(/\/teacher\/tests\/.+\/edit/);

  for (const type of ["Single choice", "Multiple choice", "True / false", "Short answer", "Number"]) {
    await addQuestion(page, type);
  }
  await expect(page.getByRole("navigation", { name: "Questions" }).getByRole("listitem")).toHaveCount(5);

  // Keyboard reorder: move question 1 below question 2.
  await page.getByRole("button", { name: "Move question 1" }).focus();
  await page.keyboard.press("Space");
  await page.keyboard.press("ArrowDown");
  await page.keyboard.press("Space");

  // Preview is in the test language and records nothing.
  await page.getByRole("link", { name: "Preview" }).click();
  await expect(page.getByText("Предпросмотр — ничего не записывается")).toBeVisible();
  await page.getByRole("link", { name: "Назад в конструктор" }).click();

  await page.getByRole("button", { name: "Publish" }).click();
  await expect(page.getByText("Test published.", { exact: false })).toBeVisible();
  expect(Date.now() - started).toBeLessThan(10 * 60 * 1000);
});
