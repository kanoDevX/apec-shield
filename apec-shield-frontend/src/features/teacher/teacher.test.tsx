import { act, render, renderHook, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { createMemoryRouter, Outlet, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { axe } from "vitest-axe";

import { RichText } from "@/components/editor/RichTextEditor";
import { ToastProvider } from "@/components/ui/Toast";
import type { MeResponse } from "@/features/auth/api";
import { ApiError, configureApi } from "@/lib/api";
import { i18n } from "@/lib/i18n";
import { sanitizeRichText } from "@/lib/sanitize";

import { type Question, QUESTION_TYPES, type Test } from "./api";
import { TestBuilderPage } from "./builder/TestBuilderPage";
import { starterDraft, type StarterTexts, toRequest, validateDraft } from "./builder/questionModel";
import { validateSettings } from "./builder/TestSettingsPanel";
import { useAutosave } from "./builder/useAutosave";
import { toSaveTest } from "./api";
import { PreviewPage } from "./PreviewPage";

const XSS = `<p>Hi<img src=x onerror="window.__xss=1"><script>window.__xss=2</script><a href="javascript:window.__xss=3">x</a></p>`;

const me: MeResponse = {
  user: {
    id: "u1",
    userName: "teacher",
    fullName: "Teacher",
    role: "Teacher",
    preferredLanguage: "en",
    mfaEnabled: false,
  } as MeResponse["user"],
  college: { name: "APEC", timeZone: "Asia/Almaty" },
  scope: "Full",
};

const starters: StarterTexts = {
  question: "Question text",
  option: (n) => `Option ${n}`,
  answer: "answer",
  blankSentence: "Complete:",
  left: (n) => `L${n}`,
  right: (n) => `R${n}`,
  trueLabel: "True",
};

function makeTest(overrides: Partial<Test> = {}): Test {
  return {
    id: "t1",
    moduleId: "m1",
    title: "Petroleum basics",
    description: null,
    instructions: null,
    language: "ru",
    status: "Draft",
    durationMinutes: 45,
    availableFrom: "2026-12-10T04:00:00Z",
    availableUntil: "2026-12-10T06:00:00Z",
    maxAttempts: 1,
    shuffleQuestions: false,
    shuffleOptions: false,
    questionsPerAttempt: null,
    navigationMode: "Free",
    resultVisibility: "ScoreOnly",
    passingPercent: 50,
    antiCheat: {
      violationMode: "TerminateImmediately",
      maxWarnings: 1,
      requireFullscreen: true,
      blurToleranceMs: 1500,
      blockClipboard: true,
      blockExtendedDisplay: false,
      heartbeatTimeoutSeconds: 30,
    } as Test["antiCheat"],
    hasAccessCode: false,
    questionCount: 3,
    maxScore: 3,
    attemptCount: 0,
    publishedAt: null,
    createdAt: "2026-12-01T00:00:00Z",
    rowVersion: "rv1",
    drawRuleCount: 0,
    drawnQuestionCount: 0,
    kind: "Exam",
    requireSession: false,
    allowedNetworkIds: null,
    appealWindowDays: 3,
    ...overrides,
  };
}

function makeQuestion(i: number, overrides: Partial<Question> = {}): Question {
  return {
    id: `q${i}`,
    type: "SingleChoice",
    text: `<p>Question ${i}</p>`,
    points: 1,
    difficulty: "Medium",
    orderIndex: i,
    options: [
      { id: `q${i}o1`, text: "Yes", isCorrect: true, orderIndex: 0 },
      { id: `q${i}o2`, text: "No", isCorrect: false, orderIndex: 1 },
    ],
    answerKey: { type: "choice", allOrNothing: true, partialOrdering: false },
    explanation: null,
    imageFileId: null,
    imageAltText: null,
    source: "Manual",
    aiConfidence: null,
    rowVersion: `qrv${i}`,
    bankQuestionId: null,
    bankVersionNo: null,
    timeLimitSeconds: null,
    ...overrides,
  };
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });

function renderAt(page: ReactNode, route: string, path: string, handler: (url: string, init: RequestInit) => Response) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit = {}) => handler(url, init));
  vi.stubGlobal("fetch", fetchMock);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(
    [{ element: <Outlet context={me} />, children: [{ path: route, element: page }] }],
    {
      initialEntries: [path],
    },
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

beforeEach(() => {
  document.cookie = "XSRF-TOKEN=t; path=/";
  configureApi({});
  delete (window as { __xss?: number }).__xss;
});

afterEach(async () => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.useRealTimers();
  await act(() => i18n.changeLanguage("en"));
});

describe("rich text safety", () => {
  it("keeps only the backend allow-list", () => {
    const clean = sanitizeRichText(
      `${XSS}<b>bold</b><span class="math">x²</span><span class="evil">e</span><span style="color:red">s</span><table><tr><td colspan="2">c</td></tr></table>`,
    );
    expect(clean).not.toMatch(/script|onerror|javascript:|<img|<a |style=/i);
    expect(clean).toContain("<b>bold</b>");
    expect(clean).toContain('<span class="math">x²</span>');
    expect(clean).toContain("<span>e</span>");
    expect(clean).toContain('colspan="2"');
  });

  it("never executes a payload when rendering", async () => {
    const { container } = render(<RichText html={XSS} />);
    await new Promise((r) => setTimeout(r, 20));
    expect((window as { __xss?: number }).__xss).toBeUndefined();
    expect(container.querySelector("img, script, a")).toBeNull();
    expect(container.textContent).toContain("Hi");
  });

  it("escapes option text, which is plain text", () => {
    const d = starterDraft("SingleChoice", starters);
    d.options[0] = { ...d.options[0]!, text: `<img src=x onerror=alert(1)>` };
    expect(toRequest(d).options?.[0]?.text).toBe("&lt;img src=x onerror=alert(1)&gt;");
  });
});

describe("question validation", () => {
  it.each(QUESTION_TYPES)("a fresh %s question is valid", (type) => {
    expect(validateDraft(starterDraft(type, starters))).toEqual([]);
  });

  it("flags the classic mistakes", () => {
    const single = starterDraft("SingleChoice", starters);
    single.options = single.options.map((o) => ({ ...o, isCorrect: false }));
    expect(validateDraft(single).length).toBeGreaterThan(0);

    const blanks = starterDraft("FillInTheBlanks", starters);
    blanks.text = "<p>No blanks here</p>";
    expect(validateDraft(blanks).map((p) => p.code)).toContain("BLANKS_MISMATCH");

    const image = starterDraft("TrueFalse", starters);
    image.imageFileId = "f1";
    image.imageAltText = "";
    expect(validateDraft(image).map((p) => p.code)).toContain("IMAGE_ALT_TEXT_REQUIRED");

    const points = starterDraft("Essay", starters);
    points.points = 0.3;
    expect(validateDraft(points).some((p) => p.field === "points")).toBe(true);
  });

  it("checks test settings like the backend", () => {
    const s = toSaveTest(makeTest());
    expect(validateSettings(s)).toEqual([]);
    expect(validateSettings({ ...s, availableUntil: s.availableFrom }).map((p) => p.code)).toContain(
      "TEST_WINDOW_INVALID",
    );
    expect(validateSettings({ ...s, antiCheat: { ...s.antiCheat, maxWarnings: 4 } }).map((p) => p.field)).toContain(
      "antiCheat.maxWarnings",
    );
  });
});

describe("autosave", () => {
  it("debounces 800 ms, then blocks after a conflict until resumed", async () => {
    vi.useFakeTimers();
    const save = vi.fn<(v: string) => Promise<void>>().mockResolvedValue(undefined);
    const statuses: string[] = [];
    const { result, rerender } = renderHook(
      ({ value }) => useAutosave(value, { valid: true, enabled: true, save, onStatus: (s) => statuses.push(s) }),
      { initialProps: { value: "a" } },
    );
    rerender({ value: "ab" });
    rerender({ value: "abc" });
    await act(() => vi.advanceTimersByTimeAsync(700));
    expect(save).not.toHaveBeenCalled();
    await act(() => vi.advanceTimersByTimeAsync(150));
    expect(save).toHaveBeenCalledTimes(1);
    expect(save).toHaveBeenLastCalledWith("abc");
    expect(statuses.at(-1)).toBe("saved");

    save.mockRejectedValueOnce(new ApiError({ status: 409, code: "CONCURRENCY_CONFLICT", message: "conflict" }));
    rerender({ value: "abcd" });
    await act(() => vi.advanceTimersByTimeAsync(900));
    expect(statuses.at(-1)).toBe("conflict");

    rerender({ value: "abcde" });
    await act(() => vi.advanceTimersByTimeAsync(900));
    expect(save).toHaveBeenCalledTimes(2); // blocked while the dialog is open

    await act(() => result.current.resume(true));
    expect(save).toHaveBeenCalledTimes(3);
    expect(save).toHaveBeenLastCalledWith("abcde");
  });
});

/** jsdom has no layout: give each question row a 40 px slot so dnd-kit can move by keyboard. */
function fakeLayout() {
  vi.spyOn(HTMLElement.prototype, "getBoundingClientRect").mockImplementation(function (this: HTMLElement) {
    const row = this.closest<HTMLElement>("[data-flip-id]");
    const index = row?.parentElement ? Array.from(row.parentElement.children).indexOf(row) : 0;
    const top = index * 40;
    return {
      x: 0,
      y: top,
      top,
      left: 0,
      right: 280,
      bottom: top + 36,
      width: 280,
      height: 36,
      toJSON: () => ({}),
    } as DOMRect;
  });
}

describe("test builder", () => {
  const questions = [makeQuestion(0), makeQuestion(1, { text: XSS }), makeQuestion(2)];

  it("reorders questions with the keyboard and saves the new order", async () => {
    fakeLayout();
    const user = userEvent.setup();
    const { fetchMock } = renderAt(
      <TestBuilderPage />,
      "/teacher/tests/:testId/edit",
      "/teacher/tests/t1/edit",
      (url) => {
        if (url.endsWith("/questions/reorder")) return new Response(null, { status: 204 });
        if (url.endsWith("/tests/t1/questions")) return json(questions);
        if (url.endsWith("/tests/t1")) return json(makeTest());
        return json({}, 404);
      },
    );

    const handle = await screen.findByRole("button", { name: "Move question 1" });
    expect((window as { __xss?: number }).__xss).toBeUndefined();
    handle.focus();
    await user.keyboard("[Space]");
    await user.keyboard("[ArrowDown]");
    await user.keyboard("[Space]");

    await waitFor(() => {
      const call = fetchMock.mock.calls.find(([u]) => String(u).endsWith("/questions/reorder"));
      expect(call).toBeDefined();
      expect(JSON.parse(String(call?.[1]?.body))).toEqual({ questionIds: ["q1", "q0", "q2"] });
    });
  });

  it("shows the publish checklist with links to questions", async () => {
    const user = userEvent.setup();
    renderAt(<TestBuilderPage />, "/teacher/tests/:testId/edit", "/teacher/tests/t1/edit", (url) => {
      if (url.endsWith("/publish"))
        return json(
          {
            status: 400,
            code: "TEST_NOT_PUBLISHABLE",
            title: "Not publishable",
            errors: [{ field: "questions[2]", code: "CHOICE_NEEDS_CORRECT" }],
          },
          400,
        );
      if (url.endsWith("/tests/t1/questions")) return json(questions);
      if (url.endsWith("/tests/t1")) return json(makeTest());
      return json({}, 404);
    });
    await user.click(await screen.findByRole("button", { name: "Publish" }));
    const dialog = await screen.findByRole("dialog", { name: "Fix these before publishing" });
    expect(within(dialog).getByText("Question 3")).toBeInTheDocument();
    await user.click(within(dialog).getByRole("button", { name: "Go to question" }));
    await waitFor(() => expect(screen.getByRole("button", { current: true })).toHaveTextContent("Question 2"));
  });

  it("locks a test that students have started and offers a copy", async () => {
    renderAt(<TestBuilderPage />, "/teacher/tests/:testId/edit", "/teacher/tests/t1/edit", (url) => {
      if (url.endsWith("/tests/t1/questions")) return json(questions);
      if (url.endsWith("/tests/t1")) return json(makeTest({ status: "Published", attemptCount: 4 }));
      return json({}, 404);
    });
    expect(await screen.findByText(/4 students have already started this test/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Duplicate as new draft" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Move question 1" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Add question" })).toBeNull();
  });
});

describe("preview", () => {
  it("shows the banner in the test language and never runs question HTML", async () => {
    const { container } = renderAt(
      <PreviewPage />,
      "/teacher/tests/:testId/preview",
      "/teacher/tests/t1/preview",
      (url) => {
        if (url.endsWith("/tests/t1/preview"))
          return json({ test: makeTest({ language: "kk" }), questions: [makeQuestion(0, { text: XSS })] });
        return json({}, 404);
      },
    );
    expect(await screen.findByText("Алдын ала қарау — ештеңе жазылмайды")).toBeInTheDocument();
    expect(screen.getByText("1-сұрақ")).toBeInTheDocument();
    await new Promise((r) => setTimeout(r, 20));
    expect((window as { __xss?: number }).__xss).toBeUndefined();
    expect(container.querySelector("main img, li script")).toBeNull();
    expect(await axe(container)).toHaveNoViolations();
  });
});
