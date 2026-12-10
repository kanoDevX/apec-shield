import { expect, type Page, type Route, test } from "@playwright/test";

/**
 * ТЗ 11 screens against a mocked API: gradebook, notifications, student grades, admin settings, consent, verify.
 *   E2E_BASE_URL=https://localhost:5173 npx playwright test records-mocked --project=chromium
 * Screenshots go to build-report/ (git-ignored).
 */
const MID = "33333333-3333-3333-3333-333333333333";
const now = new Date().toISOString();
const ago = (minutes: number) => new Date(Date.now() - minutes * 60_000).toISOString();

const bands = [
  { minPercent: 90, letter: "A", gpa: 4, traditional: 5 },
  { minPercent: 75, letter: "B", gpa: 3, traditional: 4 },
  { minPercent: 50, letter: "C", gpa: 2, traditional: 3 },
  { minPercent: 0, letter: "F", gpa: 0, traditional: 2 },
];
const scale = { id: "sc1", name: "College scale", isDefault: true, bands, moduleCount: 4 };
const items = [
  {
    testId: "t1",
    title: "Midterm",
    kind: "Exam",
    weight: 40,
    aggregation: "Best",
    position: 1,
    gradesPublishedAt: now,
  },
  {
    testId: "t2",
    title: "Lab quiz",
    kind: "Quiz",
    weight: 20,
    aggregation: "Average",
    position: 2,
    gradesPublishedAt: null,
  },
  {
    testId: "t3",
    title: "Final exam",
    kind: "Exam",
    weight: 40,
    aggregation: "Last",
    position: 3,
    gradesPublishedAt: null,
  },
];
const letter = (p: number | null) => (p === null ? null : (bands.find((b) => p >= b.minPercent)?.letter ?? "F"));
const student = (id: string, name: string, login: string, marks: (number | null)[], badges: string[][] = []) => {
  const weighted = Math.round(marks.reduce<number>((s, m, i) => s + (m ?? 0) * (items[i]!.weight / 100), 0) * 10) / 10;
  return {
    studentId: id,
    fullName: name,
    userName: login,
    groupName: "NG-23",
    cells: items.map((it, i) => ({
      testId: it.testId,
      percent: marks[i] ?? null,
      letter: letter(marks[i] ?? null),
      attemptCount: marks[i] === null ? 0 : 1,
      badges: badges[i] ?? (marks[i] === null ? ["Missing"] : []),
    })),
    weightedPercent: weighted,
    isAdjusted: id === "s2",
    adjustedPercent: id === "s2" ? 78 : null,
    adjustmentComment: id === "s2" ? "Medical certificate, retake counted" : null,
    final: {
      percent: id === "s2" ? 78 : weighted,
      letter: letter(id === "s2" ? 78 : weighted)!,
      gpa: 3,
      traditional: 4,
    },
  };
};
const gradebook = {
  moduleId: MID,
  scale,
  weightTotal: 100,
  isFinal: false,
  warnings: [],
  items,
  students: [
    student("s1", "Aruzhan Bekova", "a.bekova", [92, 85, 88]),
    student("s2", "Daniyar Omarov", "d.omarov", [71, 64, null], [[], ["AppealOpen"]]),
    student("s3", "Madina Sapar", "m.sapar", [58, null, 47], [[], ["InProgress"], ["Violation"]]),
    student("s4", "Yerlan Tulegen", "y.tulegen", [35, 40, null], [["Terminated"], [], ["PendingGrading"]]),
  ],
};
const moduleDto = {
  id: MID,
  subjectName: "Drilling technology",
  code: "DRL-201",
  description: null,
  isArchived: false,
  testCount: 3,
  studentCount: 4,
  activeAttemptCount: 0,
  createdAt: now,
  rowVersion: "r",
  semesterId: "sem1",
  semesterName: "Autumn 2026",
  myRole: "Owner",
  gradingScaleId: "sc1",
};
const notifications = [
  { id: "n1", type: "ViolationAlert", payload: { testId: "t1" }, createdAt: ago(2), readAt: null },
  { id: "n2", type: "AppealCreated", payload: { testId: "t1" }, createdAt: ago(45), readAt: null },
  { id: "n3", type: "AiJobCompleted", payload: { jobId: "j" }, createdAt: ago(60 * 5), readAt: now },
  { id: "n4", type: "GradesPublished", payload: { moduleId: MID }, createdAt: ago(60 * 30), readAt: now },
];
const setting = (key: string, value: string, kind = "Text") => ({
  key,
  kind,
  value,
  default: "",
  isDefault: !value,
  isPublic: true,
  updatedAt: null,
});

const user = (role: string) => ({
  user: {
    id: "u1",
    userName: role.toLowerCase(),
    fullName: role === "Student" ? "Aruzhan Bekova" : role === "Admin" ? "Admin User" : "Aigerim Teacher",
    role,
    preferredLanguage: "en",
    mfaEnabled: true,
    mustChangePassword: false,
  },
  college: { name: "APEC", timeZone: "Asia/Almaty" },
  scope: "Full",
});

async function mockApi(page: Page, role: "Teacher" | "Student" | "Admin", opts: { consentRequired?: boolean } = {}) {
  await page.route("**/hubs/**", (route) => route.fulfill({ status: 404, body: "" }));
  await page.route("**/api/v1/**", async (route: Route) => {
    const url = new URL(route.request().url());
    const path = url.pathname.replace("/api/v1", "");
    const ok = (body: unknown, status = 200) =>
      route.fulfill({ status, contentType: "application/json", body: JSON.stringify(body) });
    if (path === "/auth/csrf") return ok({ token: "t" });
    if (path === "/auth/me") return ok(user(role));
    if (path === "/features") return ok({ enabled: ["AiEssayAssist", "EmailNotifications"] });
    if (path === "/me/notifications")
      return ok({ items: notifications, page: 1, pageSize: 10, totalCount: 4, unread: 2 });
    if (path === `/modules/${MID}`) return ok(moduleDto);
    if (path === `/modules/${MID}/gradebook`) return ok(gradebook);
    if (path === "/grading-scales") return ok([scale]);
    if (path === "/me/gradebook")
      return ok({
        modules: [
          {
            moduleId: MID,
            subjectName: "Drilling technology",
            code: "DRL-201",
            semesterName: "Autumn 2026",
            items: [{ testId: "t1", title: "Midterm", weight: 40, percent: 92, letter: "A", publishedAt: now }],
            final: null,
          },
        ],
      });
    if (path === "/admin/settings")
      return ok([
        setting("College.Name", "APEC Petrotechnic Higher College"),
        setting("College.ShortName", "APEC"),
        setting("College.LegalName", ""),
        setting("College.Address", "Atyrau, Satpayev st. 1"),
        setting("College.Bin", "", "Bin"),
        setting("College.ContactEmail", "info@apec.kz", "Email"),
        setting("College.TimeZone", "Asia/Atyrau", "TimeZone"),
      ]);
    if (path === "/admin/grading-scales") return ok([scale]);
    if (path === "/me/consent") {
      const docs = opts.consentRequired
        ? [
            { kind: "Terms", currentVersion: 2, acceptedVersion: 1, acceptedAt: now, required: true },
            { kind: "Privacy", currentVersion: 3, acceptedVersion: 2, acceptedAt: now, required: true },
          ]
        : [];
      return ok({
        currentVersion: 3,
        acceptedVersion: 2,
        acceptedAt: now,
        required: !!opts.consentRequired,
        documents: docs,
      });
    }
    if (path.startsWith("/legal/"))
      return ok({
        kind: "Terms",
        version: 2,
        language: "en",
        title: "Terms",
        body: "<h2>1. Using the platform</h2><p>Use APEC Shield only for your own studies. Do not share your password.</p><p>Exams are monitored for fairness.</p>",
        updatedAt: now,
        publishedAt: now,
        isCurrent: true,
        bodyMarkdown: null,
        needsLegalReview: false,
        reviewNotice: null,
      });
    if (path === "/documents/verify/44444444-4444-4444-4444-444444444444")
      return ok({ valid: true, kind: "ExamRecordSheet", issuedAt: now });
    return ok({ status: 404, title: "Not mocked", code: "NOT_FOUND" }, 404);
  });
}

const shot = async (page: Page, name: string) => {
  await page.waitForTimeout(600);
  await page.screenshot({ path: `build-report/${name}.png`, fullPage: true });
};

test("teacher: gradebook, adjust dialog and the notification bell", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await mockApi(page, "Teacher");
  await page.goto(`/teacher/modules/${MID}/gradebook`);
  await expect(page.getByRole("heading", { name: "Gradebook" })).toBeVisible();
  await expect(page.getByRole("table", { name: /students and tests/ })).toBeVisible();
  await expect(page.getByText("Aruzhan Bekova")).toBeVisible();
  await shot(page, "11-gradebook");

  await page
    .getByRole("button", { name: /Adjust grade/ })
    .first()
    .click();
  await expect(page.getByRole("dialog")).toBeVisible();
  await shot(page, "11-adjust");
  await page.keyboard.press("Escape");

  await page.getByRole("button", { name: /Notifications, 2 unread/ }).click();
  await expect(page.getByText("Violation alert")).toBeVisible();
  await shot(page, "11-notifications");
});

test("student: my grades", async ({ page }) => {
  await mockApi(page, "Student");
  await page.goto("/student/grades");
  await expect(page.getByRole("heading", { name: "My grades" })).toBeVisible();
  await expect(page.getByRole("heading", { name: /Drilling technology/ })).toBeVisible();
  await shot(page, "11-my-grades");
});

test("admin: settings with missing college details and the scale editor", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await mockApi(page, "Admin");
  await page.goto("/admin/settings");
  await expect(page.getByText(/legal pages and the footer need them/)).toBeVisible();
  await shot(page, "11-settings");
  await page.getByRole("button", { name: "Grading" }).click();
  await page.getByRole("button", { name: "Add scale" }).click();
  await expect(page.getByRole("figure", { name: /Preview/ })).toBeVisible();
  await shot(page, "11-scale-editor");
});

test("consent screen and public document check", async ({ page }) => {
  await mockApi(page, "Student", { consentRequired: true });
  await page.goto("/consent");
  await expect(page.getByRole("heading", { name: /updated terms/ })).toBeVisible();
  const accept = page.getByRole("button", { name: "Accept and continue" });
  await expect(accept).toBeDisabled();
  await page.getByRole("checkbox").first().check();
  await expect(accept).toBeDisabled();
  await page.getByRole("checkbox").nth(1).check();
  await expect(accept).toBeEnabled();
  await shot(page, "11-consent");

  await page.goto("/verify/44444444-4444-4444-4444-444444444444");
  await expect(page.getByText("This document is genuine")).toBeVisible();
  await shot(page, "11-verify");
});
