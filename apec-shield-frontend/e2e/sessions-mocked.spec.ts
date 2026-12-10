import { expect, type Page, type Route, test } from "@playwright/test";

/**
 * ТЗ 10 screens against a mocked API: lobby, projector, PIN entry with a wrong code, waiting room and overrides.
 *   E2E_BASE_URL=https://localhost:5173 npx playwright test sessions-mocked --project=chromium
 * Screenshots go to build-report/ (git-ignored).
 */
const TEST_ID = "11111111-1111-1111-1111-111111111111";
const SID = "22222222-2222-2222-2222-222222222222";
const now = new Date().toISOString();
const testDto = {
  id: TEST_ID,
  moduleId: "m1",
  title: "Drilling fluids quiz",
  description: null,
  instructions: null,
  language: "en",
  status: "Published",
  durationMinutes: 30,
  availableFrom: now,
  availableUntil: now,
  maxAttempts: 1,
  shuffleQuestions: true,
  shuffleOptions: true,
  questionsPerAttempt: null,
  navigationMode: "Linear",
  resultVisibility: "ScoreOnly",
  passingPercent: 50,
  antiCheat: {
    violationMode: "TerminateImmediately",
    maxWarnings: 1,
    requireFullscreen: true,
    blurToleranceMs: 1500,
    blockClipboard: true,
    blockExtendedDisplay: false,
    heartbeatTimeoutSeconds: 20,
    showViolationRulesBeforeStart: true,
  },
  hasAccessCode: false,
  questionCount: 1,
  maxScore: 2,
  attemptCount: 0,
  publishedAt: null,
  createdAt: now,
  rowVersion: "t",
  drawRuleCount: 3,
  drawnQuestionCount: 14,
  kind: "Exam",
  requireSession: false,
  allowedNetworkIds: null,
  appealWindowDays: 7,
};
const people = [
  ["s1", "Aruzhan Bekova", "a.bekova"],
  ["s2", "Daniyar Omarov", "d.omarov"],
  ["s3", "Madina Sapar", "m.sapar"],
  ["s4", "Yerlan Tulegen", "y.tulegen"],
];
const session = {
  id: SID,
  testId: TEST_ID,
  room: "Lab 214",
  status: "Lobby",
  isPaused: false,
  lateJoinCutoffMinutes: 10,
  lateJoinTimeMode: "FromSessionStart",
  startedAt: null,
  closedAt: null,
  createdAt: now,
  participants: people.map(([studentId, fullName, userName], i) => ({
    studentId,
    fullName,
    userName,
    joinedAt: now,
    kicked: i === 3,
    attemptId: null,
    attemptStatus: null,
  })),
};
const user = (role: string) => ({
  user: {
    id: "u1",
    userName: role.toLowerCase(),
    fullName: role === "Teacher" ? "Aigerim Teacher" : "Aruzhan Bekova",
    role,
    preferredLanguage: "en",
    mfaEnabled: true,
    mustChangePassword: false,
  },
  college: { name: "APEC", timeZone: "Asia/Almaty" },
  scope: "Full",
});

async function mockApi(page: Page, role: "Teacher" | "Student") {
  await page.route("**/hubs/**", (route) => route.fulfill({ status: 404, body: "" }));
  await page.route("**/api/v1/**", async (route: Route) => {
    const path = new URL(route.request().url()).pathname.replace("/api/v1", "");
    const method = route.request().method();
    const ok = (body: unknown, status = 200) =>
      route.fulfill({ status, contentType: "application/json", body: JSON.stringify(body) });
    if (path === "/auth/csrf") return ok({ token: "t" });
    if (path === "/auth/me") return ok(user(role));
    if (path === "/features") return ok({ enabled: ["ExamSessions"] });
    if (path === `/tests/${TEST_ID}`) return ok(testDto);
    if (path === `/tests/${TEST_ID}/sessions/${SID}`) return ok(session);
    if (path === `/tests/${TEST_ID}/sessions/${SID}/pin`)
      return ok({ pin: "482913", validUntil: new Date(Date.now() + 22_000).toISOString(), stepSeconds: 30 });
    if (path === `/tests/${TEST_ID}/overrides`)
      return ok([
        {
          id: "o1",
          studentId: "s2",
          studentName: "Daniyar Omarov",
          groupId: null,
          groupName: null,
          availableFrom: null,
          availableUntil: null,
          durationMinutes: 60,
          extraAttempts: 1,
          reason: "Illness, medical note",
          createdAt: now,
        },
      ]);
    if (path === `/tests/${TEST_ID}/terms`)
      return ok(
        people.slice(0, 3).map(([studentId, fullName, userName], i) => ({
          studentId,
          fullName,
          userName,
          groupName: "NG-23",
          availableFrom: now,
          availableUntil: now,
          durationMinutes: i === 1 ? 60 : 30,
          maxAttempts: i === 1 ? 2 : 1,
          timeMultiplier: i === 0 ? 1.5 : 1,
          accommodationMinutes: 0,
          hasOverride: i === 1,
          adjustment: null,
        })),
      );
    if (path === "/groups") return ok([{ id: "g1", name: "NG-23", admissionYear: 2023, memberCount: 24 }]);
    if (path === "/me/sessions/join" && method === "POST") {
      const { pin } = route.request().postDataJSON() as { pin: string };
      if (pin !== "482913")
        return ok(
          {
            status: 400,
            title: "Bad",
            code: "SESSION_PIN_INVALID",
            errors: [{ field: "pin", code: "SESSION_PIN_INVALID" }],
          },
          400,
        );
      return ok({
        sessionId: SID,
        testId: TEST_ID,
        testTitle: testDto.title,
        room: "Lab 214",
        status: "Lobby",
        isPaused: false,
        startedAt: null,
        attemptId: null,
      });
    }
    if (path === `/me/sessions/${SID}`)
      return ok({
        sessionId: SID,
        testId: TEST_ID,
        testTitle: testDto.title,
        room: "Lab 214",
        status: "Lobby",
        isPaused: false,
        startedAt: null,
        attemptId: null,
      });
    if (path === `/me/tests/${TEST_ID}`)
      return ok({
        id: TEST_ID,
        moduleName: "Drilling",
        title: testDto.title,
        description: null,
        instructions: null,
        language: "en",
        durationMinutes: 30,
        availableFrom: now,
        availableUntil: now,
        questionCount: 14,
        navigationMode: "Linear",
        requiresAccessCode: false,
        state: "Available",
        attemptsUsed: 0,
        attemptsAllowed: 1,
        activeAttemptId: null,
        kind: "Exam",
        rules: {
          violationMode: "TerminateImmediately",
          maxWarnings: 0,
          requireFullscreen: true,
          blurToleranceMs: 1500,
          blockClipboard: true,
          blockExtendedDisplay: false,
          heartbeatTimeoutSeconds: 20,
          heartbeatIntervalSeconds: 5,
          mustAcknowledgeRules: true,
          endingActions: [],
        },
      });
    if (path === "/me/tests" || path === "/me/gradebook") return ok([]);
    return ok({});
  });
}

test("teacher: lobby, projector and overrides", async ({ page }) => {
  await mockApi(page, "Teacher");
  await page.goto(`/teacher/tests/${TEST_ID}/sessions/${SID}`);
  await expect(page.getByText("Daniyar Omarov")).toBeVisible();
  await expect(page.getByText("3 students in the room")).toBeVisible();
  await page.screenshot({ path: "build-report/10-lobby.png", fullPage: true });

  await page.goto(`/teacher/tests/${TEST_ID}/sessions/${SID}/projector`);
  await expect(page.getByText("Session code 4 8 2 9 1 3")).toBeVisible();
  await page.screenshot({ path: "build-report/10-projector.png" });

  await page.goto(`/teacher/tests/${TEST_ID}/overrides`);
  await expect(page.getByText("Illness, medical note")).toBeVisible();
  await expect(page.getByText("+50 % time")).toBeVisible();
  await page.screenshot({ path: "build-report/10-overrides.png", fullPage: true });
  await page.getByRole("button", { name: "Add override" }).click();
  await expect(page.getByRole("dialog")).toBeVisible();
  await page.waitForTimeout(500); // let the dialog finish fading in
  await page.screenshot({ path: "build-report/10-override-dialog.png" });
});

test("student: wrong PIN, then the waiting room", async ({ page }) => {
  await mockApi(page, "Student");
  await page.goto("/student/join");
  const first = page.getByLabel("Digit 1 of 6");
  await first.fill("111111");
  await expect(page.getByRole("alert")).toContainText("PIN");
  await page.waitForTimeout(600); // let the shake finish
  await page.screenshot({ path: "build-report/10-join-error.png" });
  await first.fill("482913");
  await expect(page.getByText("Waiting for your teacher to start…")).toBeVisible();
  await expect(page.getByRole("button", { name: /begin/i })).toBeDisabled();
  await page.screenshot({ path: "build-report/10-waiting.png", fullPage: true });
});
