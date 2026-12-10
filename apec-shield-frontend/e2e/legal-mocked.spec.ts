/// <reference lib="dom" />
import AxeBuilder from "@axe-core/playwright";
import { expect, type Page, type Route, test } from "@playwright/test";

/**
 * ТЗ 12 screens against a mocked API: public legal pages, cookie registry, about, guardian consent, unsubscribe,
 * the student Privacy tab and the admin guardian-consent list. axe (WCAG 2.1 AA) on every public page.
 *   E2E_BASE_URL=http://localhost:5173 npx playwright test legal-mocked --project=chromium
 * Screenshots go to build-report/ (git-ignored).
 */
const now = new Date().toISOString();
const ago = (days: number) => new Date(Date.now() - days * 86_400_000).toISOString();

const about = {
  collegeName: "APEC Petrotechnic Higher College",
  legalName: "APEC Petrotechnic Higher College LLP",
  address: "Atyrau, Satpayev st. 1",
  bin: "123456789012",
  contactEmail: "info@apec.kz",
  contactPhone: "+7 7122 00 00 00",
  dataProtectionContact: "dpo@apec.kz",
  logoFileId: null,
  timeZone: "Asia/Atyrau",
  privacyPolicyVersion: 3,
  shortName: "APEC",
  dpoName: "Data officer",
};

const legalDoc = (kind: string, version: number, isCurrent = true) => ({
  kind,
  version,
  language: "en",
  title: kind === "Cookies" ? "Cookie policy" : kind === "Terms" ? "Terms of use" : "Privacy policy",
  body: `<h2>1. Who we are</h2><p>The college runs APEC Shield for study and testing.</p><h2>2. What we keep</h2><ul><li>Your account details.</li><li>Your answers and results.</li></ul><p>Version ${version}.</p>`,
  updatedAt: now,
  publishedAt: ago(version === 3 ? 10 : 200),
  isCurrent,
  bodyMarkdown: null,
  needsLegalReview: false,
  reviewNotice: null,
});

const user = (role: string) => ({
  user: {
    id: "u1",
    userName: role.toLowerCase(),
    fullName: role === "Student" ? "Aruzhan Bekova" : "Admin User",
    role,
    preferredLanguage: "en",
    mfaEnabled: true,
    mustChangePassword: false,
  },
  college: { name: "APEC", timeZone: "Asia/Almaty" },
  scope: "Full",
});

async function mockApi(page: Page, role: "Student" | "Admin" | null, opts: { guardianBlocked?: boolean } = {}) {
  await page.route("**/hubs/**", (route) => route.fulfill({ status: 404, body: "" }));
  await page.route("**/api/v1/**", async (route: Route) => {
    const url = new URL(route.request().url());
    const path = url.pathname.replace("/api/v1", "");
    const method = route.request().method();
    const ok = (body: unknown, status = 200) =>
      route.fulfill({ status, contentType: "application/json", body: JSON.stringify(body) });
    const problem = (status: number, code: string) =>
      route.fulfill({
        status,
        contentType: "application/problem+json",
        body: JSON.stringify({ status, title: code, code, errors: [{ code }] }),
      });
    if (path === "/auth/csrf") return ok({ token: "t" });
    if (path === "/auth/me") return role ? ok(user(role)) : problem(401, "UNAUTHENTICATED");
    if (path === "/auth/login" && opts.guardianBlocked) return problem(403, "GUARDIAN_CONSENT_REQUIRED");
    if (path === "/features") return ok({ enabled: [] });
    if (path === "/about") return ok(about);
    if (path === "/me/notifications") return ok({ items: [], page: 1, pageSize: 10, totalCount: 0, unread: 0 });
    if (path === "/legal/cookies/registry")
      return ok({
        cookies: [
          {
            name: "__Host-apec-session",
            purpose: "Keeps you signed in.",
            lifetime: "8 hours",
            category: "StrictlyNecessary",
          },
          {
            name: "__Host-apec-csrf",
            purpose: "Protects forms from forged requests.",
            lifetime: "session",
            category: "StrictlyNecessary",
          },
        ],
        browserStorage: [
          { key: "theme", purpose: "Remembers light, dark or high-contrast display.", lifetime: "until you clear it" },
          { key: "lang", purpose: "Remembers the interface language.", lifetime: "until you clear it" },
          {
            key: "cookieNotice",
            purpose: "Remembers that you closed the cookie notice.",
            lifetime: "until you clear it",
          },
          { key: "examReading", purpose: "Remembers your reading settings in a test.", lifetime: "until you clear it" },
        ],
        consentBannerRequired: false,
      });
    if (path === "/legal/third-party")
      return route.fulfill({
        status: 200,
        contentType: "text/plain",
        body: "react 19.2.0 — MIT\nCopyright (c) Meta Platforms, Inc. and affiliates.\n\nlucide-react — ISC\n",
      });
    const versions = path.match(/^\/legal\/(privacy|terms|cookies)\/versions$/);
    if (versions)
      return ok([
        { version: 3, publishedAt: ago(10), languages: ["en", "ru", "kk"], isCurrent: true },
        { version: 2, publishedAt: ago(200), languages: ["en", "ru"], isCurrent: false },
      ]);
    const doc = path.match(/^\/legal\/(privacy|terms|cookies)$/);
    if (doc) {
      const kind = doc[1]![0]!.toUpperCase() + doc[1]!.slice(1);
      const v = Number(url.searchParams.get("version")) || 3;
      return ok(legalDoc(kind, v, v === 3));
    }
    if (path === "/email/unsubscribe" && method === "POST")
      return route.fulfill({ status: 200, contentType: "text/html", body: "<p>ok</p>" });
    if (path === "/me/consent")
      return ok({
        currentVersion: 3,
        acceptedVersion: 3,
        acceptedAt: ago(5),
        required: false,
        documents: [
          { kind: "Privacy", currentVersion: 3, acceptedVersion: 3, acceptedAt: ago(5), required: false },
          { kind: "Terms", currentVersion: 2, acceptedVersion: 2, acceptedAt: ago(5), required: false },
        ],
      });
    if (path === "/me/data-requests" && method === "GET")
      return ok([
        {
          id: "r1",
          kind: "Export",
          status: "Completed",
          requestedAt: ago(40),
          processedAt: ago(38),
          note: null,
          downloadAvailable: false,
          downloadExpiresAt: null,
          dueAt: ago(10),
        },
      ]);
    if (path === "/me/data-requests" && method === "POST")
      return ok({
        id: "r2",
        kind: "Erase",
        status: "Pending",
        requestedAt: now,
        processedAt: null,
        note: null,
        downloadAvailable: false,
        downloadExpiresAt: null,
        dueAt: ago(-30),
      });
    if (path === "/admin/guardian-consents/missing")
      return ok([
        {
          studentId: "s1",
          fullName: "Dana Serikova",
          userName: "d.serikova",
          groupName: "NG-23",
          isMinor: true,
          consentOnFile: false,
          documentRef: null,
          recordedAt: null,
          revokedAt: null,
          revokeReason: null,
        },
        {
          studentId: "s2",
          fullName: "Timur Akhmetov",
          userName: "t.akhmetov",
          groupName: "GD-24",
          isMinor: true,
          consentOnFile: false,
          documentRef: null,
          recordedAt: null,
          revokedAt: ago(3),
          revokeReason: "Guardian withdrew consent in writing",
        },
      ]);
    if (path.startsWith("/admin/dashboard"))
      return ok({
        teachers: 12,
        students: 340,
        activeAttempts: 0,
        aiJobsQueued: 0,
        aiJobsProcessing: 0,
        aiJobsFailedLast24Hours: 0,
        lockedOutUsers: 0,
        inactiveUsers: 3,
        minorsWithoutGuardianConsent: 2,
      });
    return ok([]);
  });
}

async function audit(page: Page, label: string) {
  const result = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"]).analyze();
  const blocking = result.violations.filter((v) => v.impact === "serious" || v.impact === "critical");
  expect(
    blocking.map((v) => `${label}: ${v.id} (${v.impact}) — ${v.nodes.map((n) => n.target.join(" ")).join(", ")}`),
  ).toEqual([]);
}

test.describe("public legal pages", () => {
  for (const theme of ["light", "dark"] as const) {
    test(`privacy, terms, cookies, about, third-party (${theme})`, async ({ page }) => {
      await page.addInitScript((t) => localStorage.setItem("theme", t), theme);
      await mockApi(page, null);
      for (const path of ["/privacy", "/terms", "/cookies", "/about", "/legal/third-party"]) {
        await page.goto(path);
        await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
        await audit(page, `${path} ${theme}`);
      }
      await page.goto("/cookies");
      await expect(page.getByRole("table").first()).toBeVisible();
      await expect(page.getByText("examReading")).toBeVisible();
      if (theme === "light") await page.screenshot({ path: "build-report/12-cookies.png", fullPage: true });
    });
  }

  test("older version and cookie notice", async ({ page }) => {
    await mockApi(page, null);
    await page.goto("/privacy");
    const notice = page.getByRole("region", { name: "Cookie notice" });
    await expect(notice).toBeVisible();
    await notice.getByRole("button", { name: "OK" }).click();
    await expect(notice).toBeHidden();
    await page.getByRole("link", { name: /Version 2/ }).click();
    await expect(page.getByText("This is an earlier version.")).toBeVisible();
    await page.screenshot({ path: "build-report/12-privacy-v2.png", fullPage: true });
  });

  test("unsubscribe changes nothing until confirmed", async ({ page }) => {
    await mockApi(page, null);
    const posts: string[] = [];
    page.on("request", (r) => {
      if (r.method() === "POST" && r.url().includes("/email/unsubscribe")) posts.push(r.url());
    });
    await page.goto("/email/unsubscribe?t=abc");
    await expect(page.getByRole("button", { name: "Confirm unsubscribe" })).toBeVisible();
    expect(posts).toEqual([]);
    await audit(page, "/email/unsubscribe");
    await page.getByRole("button", { name: "Confirm unsubscribe" }).click();
    await expect(page.getByText(/You will not get notification emails/)).toBeVisible();
    expect(posts).toHaveLength(1);
  });

  test("minor without guardian consent is sent to the explanation page", async ({ page }) => {
    await mockApi(page, null, { guardianBlocked: true });
    await page.goto("/login");
    await page
      .getByLabel(/login|user/i)
      .first()
      .fill("d.serikova");
    await page
      .getByLabel(/password/i)
      .first()
      .fill("Correct-horse-1");
    await page.getByRole("button", { name: /sign in/i }).click();
    await expect(page).toHaveURL(/\/guardian-consent$/);
    await expect(page.locator("#main").getByText("info@apec.kz")).toBeVisible();
    await audit(page, "/guardian-consent");
    await page.screenshot({ path: "build-report/12-guardian.png", fullPage: true });
  });
});

test("student privacy tab: erase request explains what stays", async ({ page }) => {
  await mockApi(page, "Student");
  await page.goto("/student/profile?tab=privacy");
  await expect(page.getByRole("heading", { name: "What we keep about you" })).toBeVisible();
  await page.getByRole("button", { name: "Request deletion" }).click();
  await expect(page.getByText(/Published grades and exam records stay/)).toBeVisible();
  await page.screenshot({ path: "build-report/12-privacy-tab.png", fullPage: true });
  await page.getByRole("button", { name: "Send request" }).click();
  await expect(page.getByText("Request sent")).toBeVisible();
});

test("admin guardian consents: list and record dialog", async ({ page }) => {
  await mockApi(page, "Admin");
  await page.goto("/admin/guardian-consents");
  await expect(page.getByText("Dana Serikova")).toBeVisible();
  await expect(page.getByText(/Guardian withdrew consent/)).toBeVisible();
  await page.getByRole("button", { name: "Record consent" }).first().click();
  const save = page.getByRole("dialog").getByRole("button", { name: "Record consent" });
  await expect(save).toBeDisabled();
  await page.getByLabel("Document number").fill("GC-2026-014");
  await expect(save).toBeEnabled();
  await page.screenshot({ path: "build-report/12-guardians.png", fullPage: true });
});
