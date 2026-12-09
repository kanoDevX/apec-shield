import { expect, test } from "@playwright/test";

/**
 * ТЗ 05: a student can never load an AI route or chunk.
 *   E2E_STUDENT_USER=… E2E_STUDENT_PASSWORD=… npx playwright test student-no-ai
 */
const user = process.env.E2E_STUDENT_USER;
const password = process.env.E2E_STUDENT_PASSWORD;

test.skip(!user || !password, "Set E2E_STUDENT_USER and E2E_STUDENT_PASSWORD to run the student check.");

const AI_CHUNK = /\/assets\/(ImportPage|ReviewScreen|CohortPage|IntegrityPanel|importModel)[-.]/;

test("student gets 403 on AI routes and never downloads AI code", async ({ page }) => {
  const aiRequests: string[] = [];
  page.on("request", (request) => {
    if (AI_CHUNK.test(new URL(request.url()).pathname) || /\/api\/v1\/ai\//.test(request.url()))
      aiRequests.push(request.url());
  });

  await page.goto("/login");
  await page.getByLabel("Login").fill(user ?? "");
  await page.getByLabel("Password", { exact: true }).fill(password ?? "");
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveURL(/\/student/);

  for (const path of [
    "/teacher/tests/00000000-0000-0000-0000-000000000001/import",
    "/teacher/tests/00000000-0000-0000-0000-000000000001/integrity",
  ]) {
    await page.goto(path);
    await expect(page).toHaveURL(/\/403/);
  }
  expect(aiRequests).toEqual([]);
});
