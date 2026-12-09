import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { createMemoryRouter, Outlet, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { axe } from "vitest-axe";

import { ToastProvider } from "@/components/ui/Toast";
import type { MeResponse } from "@/features/auth/api";
import type { Test } from "@/features/teacher/api";
import { configureApi } from "@/lib/api";
import { i18n } from "@/lib/i18n";

import type { AttemptDetail, DraftQuestion, IntegrityReport } from "./api";
import { parseImportDraft, parsePairs, parseSignals } from "./api";
import { ReviewScreen } from "./import/ReviewScreen";
import { blockingReason, confidenceLevel, safeQuestionHtml, splitBulkField, toReviewItem } from "./importModel";
import { compareAnswers } from "./integrity/CohortPage";
import { IntegrityPanel } from "./integrity/IntegrityPanel";
import { evidenceText } from "./integrity/signals";
import { nextDelay, POLL_MAX_MS, POLL_START_MS } from "./useJobPolling";

const XSS = `<img src=x onerror="window.__xss=1"><script>window.__xss=2</script>Which pump?`;

const me: MeResponse = {
  user: {
    id: "u1",
    userName: "teacher",
    fullName: "Teacher",
    role: "Teacher",
    preferredLanguage: "en",
    mfaEnabled: true,
  } as MeResponse["user"],
  college: { name: "APEC", timeZone: "Asia/Almaty" },
  scope: "Full",
};

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });

function renderWith(node: ReactNode, handler: (url: string, init: RequestInit) => Response) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit = {}) => handler(url, init));
  vi.stubGlobal("fetch", fetchMock);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(
    [
      {
        element: <Outlet context={me} />,
        children: [
          { path: "/review", element: node },
          { path: "/teacher/tests/:testId/edit", element: <p>Builder page</p> },
        ],
      },
    ],
    { initialEntries: ["/review"] },
  );
  const view = render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <RouterProvider router={router} />
      </ToastProvider>
    </QueryClientProvider>,
  );
  return { ...view, fetchMock };
}

function dq(overrides: Partial<DraftQuestion> = {}): DraftQuestion {
  return {
    clientRef: "q1",
    type: "SingleChoice",
    text: "Which pump is used for crude oil?",
    points: 1,
    difficulty: "Medium",
    answerSource: "Marked",
    confidence: 0.92,
    options: [
      { text: "Centrifugal", isCorrect: true },
      { text: "Piston", isCorrect: false },
    ],
    warnings: [],
    sourcePage: 2,
    ...overrides,
  };
}

beforeEach(() => {
  document.cookie = "XSRF-TOKEN=t; path=/";
  configureApi({});
  delete (window as { __xss?: number }).__xss;
});

afterEach(async () => {
  vi.unstubAllGlobals();
  await act(() => i18n.changeLanguage("en"));
});

describe("AI output is untrusted", () => {
  it("parses drafts defensively", () => {
    const draft = parseImportDraft({
      questions: [
        dq(),
        "junk",
        { ...dq(), confidence: 7, answerSource: "Whatever", warnings: ["OK_CODE", "<b>bad</b>"] },
      ],
      detectedLanguage: "ru",
      warnings: ["SCANNED_PDF_OCR_USED"],
      extra: { evil: true },
    });
    expect(draft.questions).toHaveLength(2);
    expect(draft.questions[1]?.confidence).toBe(1);
    expect(draft.questions[1]?.answerSource).toBe("Missing");
    expect(draft.questions[1]?.warnings).toEqual(["OK_CODE"]);
    expect(parseImportDraft("not an object").questions).toEqual([]);
    expect(parseSignals("{oops")).toEqual([]);
    expect(parsePairs(JSON.stringify([{ attemptIdA: "a" }]))).toEqual([]);
  });

  it("turns AI text into safe editor HTML", () => {
    expect(safeQuestionHtml("Line 1\nLine <2>")).toBe("<p>Line 1<br>Line &lt;2&gt;</p>");
    const html = safeQuestionHtml(`<p>${XSS}</p>`);
    expect(html).not.toMatch(/script|onerror|<img/i);
    const item = toReviewItem(
      dq({
        options: [
          { text: "<img src=x onerror=alert(1)>", isCorrect: true },
          { text: "b", isCorrect: false },
        ],
      }),
      0,
    );
    expect(item.draft.options[0]?.text).not.toContain("onerror");
  });

  it("never executes AI text on the review screen", async () => {
    renderWith(
      <ReviewScreen
        testId="t1"
        test={{ id: "t1", title: "Pumps" } as Test}
        draft={{ questions: [dq({ text: XSS })] }}
        back={null}
      />,
      () => json({}),
    );
    await screen.findByText("Review imported questions");
    await new Promise((r) => setTimeout(r, 20));
    expect((window as { __xss?: number }).__xss).toBeUndefined();
    expect(document.querySelector("article img, article script")).toBeNull();
  });
});

describe("review rules", () => {
  it("maps confidence and default inclusion", () => {
    expect(confidenceLevel(0.85)).toBe("High");
    expect(confidenceLevel(0.6)).toBe("Medium");
    expect(confidenceLevel(0.59)).toBe("Low");
    expect(toReviewItem(dq({ confidence: 0.4 }), 0).include).toBe(false);
  });

  it("blocks missing and unconfirmed answers", () => {
    const missing = toReviewItem(dq({ answerSource: "Missing" }), 0);
    expect(blockingReason(missing)).toBe("missing");
    expect(blockingReason({ ...missing, touchedAnswer: true })).toBeNull();
    const suggested = toReviewItem(dq({ answerSource: "AiSuggested" }), 0);
    expect(blockingReason(suggested)).toBe("unchecked");
    expect(blockingReason({ ...suggested, checked: true })).toBeNull();
    expect(blockingReason({ ...suggested, include: false })).toBeNull();
  });

  it("splits bulk field errors", () => {
    expect(splitBulkField("questions[3].Options[1].Text")).toEqual({ index: 3, field: "options[1].Text" });
    expect(splitBulkField("title")).toBeNull();
  });

  it("keeps Insert disabled until AI-suggested answers are confirmed, then inserts", async () => {
    const user = userEvent.setup();
    const { fetchMock } = renderWith(
      <ReviewScreen
        testId="t1"
        test={{ id: "t1", title: "Pumps" } as Test}
        draft={{ questions: [dq(), dq({ clientRef: "q2", answerSource: "AiSuggested" })], detectedLanguage: "ru" }}
        back={null}
      />,
      (url) => (url.endsWith("/questions/bulk") ? json({ createdIds: ["n1", "n2"] }) : json([])),
    );
    const insert = await screen.findByRole("button", { name: "Insert 2 questions" });
    expect(insert).toBeDisabled();
    expect(screen.getByText("1 included question still needs attention.")).toBeInTheDocument();

    await user.click(screen.getByRole("checkbox", { name: /I checked this answer/ }));
    expect(insert).toBeEnabled();
    await user.click(insert);

    expect(await screen.findByText("Builder page")).toBeInTheDocument();
    const call = fetchMock.mock.calls.find(([u]) => String(u).endsWith("/questions/bulk"));
    const body = JSON.parse(String(call?.[1]?.body)) as { source: string; questions: unknown[] };
    expect(body.source).toBe("AiImport");
    expect(body.questions).toHaveLength(2);
  });

  it("shows server errors on the matching card", async () => {
    const user = userEvent.setup();
    renderWith(
      <ReviewScreen
        testId="t1"
        test={{ id: "t1", title: "Pumps" } as Test}
        draft={{ questions: [dq(), dq({ clientRef: "q2" })] }}
        back={null}
      />,
      (url) =>
        url.endsWith("/questions/bulk")
          ? json(
              {
                status: 400,
                code: "VALIDATION_FAILED",
                errors: [{ field: "questions[1].Points", code: "POINTS_INVALID" }],
              },
              400,
            )
          : json([]),
    );
    await user.click(await screen.findByRole("button", { name: "Insert 2 questions" }));
    expect(await screen.findByText(/1 question was rejected by the server/)).toBeInTheDocument();
    const second = screen.getByRole("article", { name: "Question 2" });
    expect(within(second).getByRole("spinbutton", { name: /^Points/ })).toHaveAttribute("aria-invalid", "true");
    const first = screen.getByRole("article", { name: "Question 1" });
    expect(within(first).getByRole("spinbutton", { name: /^Points/ })).not.toHaveAttribute("aria-invalid", "true");
  });
});

describe("polling", () => {
  it("backs off from 2 s to 10 s", () => {
    const delays = [POLL_START_MS];
    while (delays.length < 8) delays.push(nextDelay(delays.at(-1) ?? 0));
    expect(delays[0]).toBe(2000);
    expect(delays[1]).toBe(3000);
    expect(Math.max(...delays)).toBe(POLL_MAX_MS);
  });
});

describe("integrity", () => {
  const report: IntegrityReport = {
    id: "r1",
    riskScore: 72,
    riskLevel: "High",
    summaryText: "<b>Fast</b> answers on hard questions.",
    signalsJson: JSON.stringify([
      {
        code: "FAST_CORRECT_HARD",
        severity: "High",
        weight: 30,
        questionIds: ["q1"],
        evidence: { count: 1, timeMs: 4000, cohortMedianMs: 38000 },
      },
      { code: "SOMETHING_NEW", severity: "Low", weight: 1, questionIds: [], evidence: null },
    ]),
    modelUsed: null,
    generatedAt: "2026-12-09T08:00:00Z",
    verdict: "None",
    teacherNote: null,
    reviewedAt: null,
  };

  it("writes evidence in plain language", () => {
    const [signal] = parseSignals(report.signalsJson);
    expect(signal && evidenceText(signal)).toBe("1 question; fastest answered in 4 s — class median 38 s");
  });

  it("shows the disclaimer, signals and saves a verdict", async () => {
    const user = userEvent.setup();
    const { fetchMock, container } = renderWith(
      <IntegrityPanel attemptId="a1" report={report} />,
      () => new Response(null, { status: 204 }),
    );
    expect(
      await screen.findByText("This is an automatic hint, not proof. Review the timeline before deciding."),
    ).toBeInTheDocument();
    expect(screen.getByText("Hard questions answered correctly very fast")).toBeInTheDocument();
    expect(screen.getByText("Other signal (SOMETHING_NEW)")).toBeInTheDocument();
    // Summary is plain text: the tag is shown, not rendered.
    expect(screen.getByText("<b>Fast</b> answers on hard questions.")).toBeInTheDocument();
    expect(await axe(container)).toHaveNoViolations();

    await user.click(screen.getByRole("button", { name: "Mark as cleared" }));
    await waitFor(() => {
      const call = fetchMock.mock.calls.find(([u]) => String(u).endsWith("/attempts/a1/integrity-verdict"));
      expect(JSON.parse(String(call?.[1]?.body))).toEqual({ verdict: "Cleared", note: null });
    });
  });

  it("finds the same wrong answers in a pair", () => {
    const q = (id: string, optionId: string, isCorrect: boolean) => ({
      position: 1,
      questionId: id,
      type: "SingleChoice" as const,
      text: "Q",
      maxPoints: 1,
      pointsAwarded: 0,
      isCorrect,
      answer: { type: "singleChoice" as const, optionId },
      answerKey: null,
      options: [],
      totalTimeMs: 1000,
    });
    const a = { questions: [q("1", "x", false), q("2", "y", true), q("3", "z", false)] } as unknown as AttemptDetail;
    const b = { questions: [q("1", "x", false), q("2", "y", true), q("3", "w", false)] } as unknown as AttemptDetail;
    expect(compareAnswers(a, b).map((r) => r.match)).toEqual(["sameWrong", "same", "different"]);
  });
});

describe("student isolation", () => {
  it("no student or exam module imports the AI feature", () => {
    const files = import.meta.glob(["../student/**/*.{ts,tsx}", "../exam/**/*.{ts,tsx}"], {
      query: "?raw",
      import: "default",
      eager: true,
    });
    for (const [path, source] of Object.entries(files)) {
      expect(String(source), path).not.toMatch(/features\/ai|from "\.\.\/ai/);
    }
  });

  it("AI texts are not in the shared i18n bundle", async () => {
    const source = (await import("../../lib/i18n.ts?raw")).default as string;
    expect(source).not.toContain("/ai.json");
  });

  it("AI routes live only under the teacher role", async () => {
    const router = (await import("../../app/router.tsx?raw")).default as string;
    const teacher = router.indexOf('roles={["Teacher"]}');
    const student = router.indexOf('roles={["Student"]}');
    const uses = [...router.matchAll(/features\/ai\//g)].map((m) => m.index);
    expect(uses.length).toBeGreaterThan(0);
    for (const at of uses) {
      expect(at).toBeGreaterThan(teacher);
      expect(at).toBeLessThan(student);
    }
  });
});
