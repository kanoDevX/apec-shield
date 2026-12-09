import { defineConfig, devices } from "@playwright/test";

/**
 * End-to-end flows against a running stack (backend + `npm run dev`).
 * Browsers are not bundled: run `npx playwright install chromium` once.
 * Accounts come from the environment only (E2E_TEACHER_USER / E2E_TEACHER_PASSWORD); nothing is stored here.
 */
export default defineConfig({
  testDir: "./e2e",
  timeout: 10 * 60 * 1000,
  fullyParallel: false,
  retries: 0,
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? "https://localhost:5173",
    // The dev server uses the local development certificate.
    ignoreHTTPSErrors: (process.env.E2E_BASE_URL ?? "https://localhost:5173").startsWith("https://localhost"),
    trace: "retain-on-failure",
    locale: "en-GB",
  },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
});
