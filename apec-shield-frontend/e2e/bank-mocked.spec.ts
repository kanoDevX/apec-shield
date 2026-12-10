import { expect, type Page, type Route, test } from "@playwright/test";

/**
 * ТЗ 09 screens against a mocked API (no accounts or seeded data needed): the question bank, draw rules with
 * pool sizes, the calculated editor's error position and preview, and "AI flags off → no AI buttons, no AI chunk".
 *   E2E_BASE_URL=http://localhost:5173 npx playwright test bank-mocked --project=chromium
 * Screenshots go to build-report/ (git-ignored).
 */
const TEST_ID = "11111111-1111-1111-1111-111111111111";
const now = new Date().toISOString();
const cat = (id: string, parentId: string | null, name: string, count: number, extra = {}) => ({
  id,
  parentId,
  name,
  depth: parentId ? 1 : 0,
  isOwner: true,
  sharedRole: null,
  ownerName: null,
  questionCount: count,
  rowVersion: "r",
  ...extra,
});
const categories = [
  cat("c1", null, "Drilling", 31),
  cat("c2", "c1", "Mud", 23),
  cat("c3", "c1", "Well control", 8),
  cat("c4", null, "Geology", 12, { isOwner: false, sharedRole: "Viewer", ownerName: "A. Seitkali" }),
  cat("c5", null, "Empty category", 0),
];
const summaries = [
  ["q1", "SingleChoice", "Easy", "What does drilling mud do at the bottom of the well?", "Manual"],
  ["q2", "Calculated", "Medium", "Mud density is {rho} kg/m³ and the depth is {h} m. Find the pressure.", "Manual"],
  ["q3", "TrueFalse", "Hard", "Mud weight above fracture gradient causes lost circulation.", "AiGenerated"],
  ["q4", "MultipleChoice", "Medium", "Which mud additives raise viscosity?", "FileImport"],
].map(([id, type, difficulty, preview, source], i) => ({
  id,
  categoryId: "c2",
  type,
  difficulty,
  preview,
  tags: i % 2 ? ["mud", "density"] : ["mud"],
  currentVersionNo: i + 1,
  source,
  isArchived: false,
  updatedAt: now,
}));
const version = {
  id: "v3",
  versionNo: 3,
  type: "SingleChoice",
  text: "<p>What does drilling mud do at the bottom of the well?</p>",
  points: 1,
  difficulty: "Easy",
  options: [
    { text: "Carries cuttings up", isCorrect: true },
    { text: "Heats the bit", isCorrect: false },
  ],
  answerKey: { type: "choice", allOrNothing: false, partialOrdering: false },
  explanation: null,
  imageFileId: null,
  imageAltText: null,
  source: "Manual",
  aiConfidence: null,
  createdByUserId: "u1",
  createdAt: now,
  timeLimitSeconds: null,
};
const testDto = {
  id: TEST_ID,
  moduleId: "m1",
  title: "Drilling fluids quiz",
  description: null,
  instructions: null,
  language: "en",
  status: "Draft",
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
const calcQuestion = {
  id: "tq1",
  type: "Calculated",
  text: "<p>Mud density is {rho} kg/m³, depth {h} m. Pressure in MPa?</p>",
  points: 2,
  difficulty: "Medium",
  orderIndex: 0,
  options: [],
  answerKey: {
    type: "calculated",
    variables: [
      { name: "rho", min: 1000, max: 2000, step: 10, decimals: 0, unit: "kg/m³" },
      { name: "h", min: 500, max: 4000, step: 50, decimals: 0, unit: "m" },
    ],
    formula: "rho * 9.81 * hh / 1000000",
    tolerance: { type: "Relative", value: 0.01 },
    answerDecimals: 2,
    unit: "MPa",
    sharedVariableGroup: null,
  },
  explanation: null,
  imageFileId: null,
  imageAltText: null,
  source: "Manual",
  aiConfidence: null,
  rowVersion: "q",
  bankQuestionId: null,
  bankVersionNo: null,
  timeLimitSeconds: 90,
};
const rules = [
  ["r1", "c2", "Mud", 5, 23],
  ["r2", "c3", "Well control", 5, 8],
  ["r3", "c4", "Geology", 4, 3],
].map(([id, categoryId, categoryName, count, poolSize], i) => ({
  id,
  categoryId,
  categoryName,
  count,
  includeSubcategories: true,
  difficulty: null,
  tags: [],
  pointsEach: 2,
  balanceDifficulty: i === 0,
  orderIndex: i,
  poolSize,
  warning: null,
}));

async function mockApi(page: Page, enabled: string[]) {
  await page.route("**/api/v1/**", async (route: Route) => {
    const url = new URL(route.request().url());
    const path = url.pathname.replace("/api/v1", "");
    const method = route.request().method();
    const ok = (body: unknown, status = 200) =>
      route.fulfill({ status, contentType: "application/json", body: JSON.stringify(body) });
    if (path === "/auth/csrf") return ok({ token: "t" });
    if (path === "/auth/me")
      return ok({
        user: {
          id: "u1",
          userName: "teacher",
          fullName: "Aigerim Teacher",
          role: "Teacher",
          preferredLanguage: "en",
          mfaEnabled: true,
          mustChangePassword: false,
        },
        college: { name: "APEC", timeZone: "Asia/Almaty" },
        scope: "Full",
      });
    if (path === "/features") return ok({ enabled });
    if (path === "/bank/categories") return ok(categories);
    if (path === "/bank/questions/search") {
      const body = route.request().postDataJSON() as { categoryId?: string; query?: string };
      const items =
        body.categoryId === "c5"
          ? []
          : summaries.filter((s) => !body.query || s.preview.toLowerCase().includes(body.query.toLowerCase()));
      return ok({ items, page: 1, pageSize: 30, totalCount: items.length });
    }
    if (path === "/bank/questions/q1")
      return ok({
        id: "q1",
        categoryId: "c2",
        tags: ["mud"],
        currentVersionNo: 3,
        isArchived: false,
        canEdit: true,
        current: version,
        rowVersion: "b",
      });
    if (path === "/bank/questions/q1/usage")
      return ok({
        tests: [{ testId: TEST_ID, title: "Drilling fluids quiz", versionNo: 3, inDrawPool: true }],
        timesServed: 148,
        pValue: 0.72,
        versions: [],
      });
    if (path === "/bank/questions/q1/versions")
      return ok(
        [1, 2, 3].map((n) => ({
          id: `v${n}`,
          versionNo: n,
          createdByUserId: "u1",
          createdAt: now,
          isCurrent: n === 3,
        })),
      );
    if (path === "/bank/questions/q1/diff")
      return ok({
        fromVersion: 1,
        toVersion: 3,
        changes: [
          {
            field: "Text",
            before: "<p>What does mud do in the well?</p>",
            after: "<p>What does drilling mud do at the bottom of the well?</p>",
          },
        ],
      });
    if (path === `/tests/${TEST_ID}`) return ok(testDto);
    if (path === `/tests/${TEST_ID}/questions`) return ok([calcQuestion]);
    if (path === `/tests/${TEST_ID}/questions/tq1` && method === "PUT")
      return ok({
        ...calcQuestion,
        ...(route.request().postDataJSON() as object),
        id: "tq1",
        orderIndex: 0,
        rowVersion: "q2",
      });
    if (path === `/tests/${TEST_ID}/draw-rules`) return ok(rules);
    if (path === "/questions/calculated/preview") {
      const body = route.request().postDataJSON() as { definition: { formula: string } };
      if (body.definition.formula.includes("hh"))
        return ok(
          {
            status: 400,
            title: "Validation",
            errors: [{ field: "definition", code: "UNKNOWN_VARIABLE", values: { position: 15 } }],
          },
          400,
        );
      return ok({
        samples: Array.from({ length: 5 }, (_, i) => {
          const rho = 1100 + i * 170;
          const h = 1200 + i * 550;
          return {
            values: { rho, h },
            expected: (rho * 9.81 * h) / 1e6,
            expectedText: ((rho * 9.81 * h) / 1e6).toFixed(2),
            text: `<p>Mud density is ${rho} kg/m³, depth ${h} m. Pressure in MPa?</p>`,
          };
        }),
        stable: true,
        unusedVariables: [],
      });
    }
    if (method === "GET") return ok([]);
    return ok({});
  });
}

test("question bank, draw rules and the calculated editor", async ({ page }) => {
  const aiChunks: string[] = [];
  page.on("request", (r) => {
    if (/\/(src\/features\/ai\/|assets\/(CalculatedSuggest|GeneratePage|TranslatePage|QualityPage)[-.])/.test(r.url()))
      aiChunks.push(r.url());
  });
  await mockApi(page, ["ExamSessions"]);
  await page.setViewportSize({ width: 1440, height: 900 });

  await page.goto("/teacher/bank?category=c2");
  await expect(page.getByRole("heading", { name: "Question bank" })).toBeVisible();
  await expect(page.getByText("What does drilling mud do at the bottom")).toBeVisible();
  await page.getByRole("button", { name: /What does drilling mud do/ }).click();
  await expect(page.getByText("Solved by 72%")).toBeVisible();
  await page.getByRole("searchbox").fill("viscosity");
  await expect(page.getByText("Which mud additives raise")).toBeVisible();
  await page.screenshot({ path: "build-report/09-bank.png", fullPage: true });

  await page.getByRole("button", { name: "History" }).click();
  await page.getByRole("button", { name: "Compare with current" }).first().click();
  await expect(page.locator("ins.diff-add").first()).toBeVisible();
  await page.screenshot({ path: "build-report/09-history.png" });
  await page.keyboard.press("Escape");

  await page.goto("/teacher/bank?category=c5");
  await expect(page.getByText("This category is empty")).toBeVisible();
  await page.screenshot({ path: "build-report/09-empty.png" });

  await page.goto(`/teacher/tests/${TEST_ID}/edit`);
  await expect(page.getByText("Pool: 23 ✓")).toBeVisible();
  await expect(page.getByText("Pool: 8")).toBeVisible();
  await expect(page.getByText("Pool: 3 ✗ needs 4")).toBeVisible();
  await expect(page.getByText(/at least one pool is too small/)).toBeVisible();
  await expect(page.getByText(/character 16/)).toBeVisible();
  await page.screenshot({ path: "build-report/09-builder-error.png", fullPage: true });

  const formula = page.getByLabel("Answer formula");
  await formula.fill("rho * 9.81 * h / 1000000");
  await expect(page.getByText(/Variant 5/)).toBeVisible();
  await page.screenshot({ path: "build-report/09-builder-preview.png", fullPage: true });

  // AI flags off: no AI buttons, no AI chunk.
  await expect(page.getByRole("link", { name: /Translate|Quality review|Generate from lecture/ })).toHaveCount(0);
  expect(aiChunks).toEqual([]);
});
