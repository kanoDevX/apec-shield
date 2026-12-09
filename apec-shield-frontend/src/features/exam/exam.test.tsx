import { act, render, renderHook, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { createMemoryRouter, Outlet, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { axe } from "vitest-axe";

import { ToastProvider } from "@/components/ui/Toast";
import type { MeResponse } from "@/features/auth/api";
import type { AttemptSession, ExamRules } from "@/features/student/api";
import { rememberSession } from "@/features/student/api";
import { evaluateChecks, isSupportedBrowser } from "@/features/student/systemCheck";
import { PreExamPage } from "@/features/student/PreExamPage";
import { ApiError, configureApi } from "@/lib/api";
import { recordServerTime, serverNow } from "@/lib/server-clock";

import { toQuestionAnswer, toViewAnswer, type QuestionAnswer } from "./api";
import { ExamPage } from "./ExamPage";
import { useAnswerOutbox } from "./hooks/useAnswerOutbox";
import { isBlockedShortcut, useExamGuard, type GuardReport } from "./hooks/useExamGuard";

// ---------- SignalR stub: records handlers so tests can push server messages ----------
const hub = vi.hoisted(() => ({
  handlers: new Map<string, (arg?: unknown) => void>(),
  invoke: vi.fn(async () => null as unknown),
  started: 0,
}));

vi.mock("@microsoft/signalr", () => {
  class Builder {
    withUrl() {
      return this;
    }
    withAutomaticReconnect() {
      return this;
    }
    configureLogging() {
      return this;
    }
    build() {
      return {
        state: "Connected",
        on: (name: string, fn: (arg?: unknown) => void) => hub.handlers.set(name, fn),
        onreconnecting: () => undefined,
        onreconnected: () => undefined,
        onclose: () => undefined,
        start: async () => {
          hub.started += 1;
        },
        stop: async () => undefined,
        invoke: hub.invoke,
      };
    }
  }
  return {
    HubConnectionBuilder: Builder,
    HubConnectionState: { Connected: "Connected" },
    LogLevel: { None: 6 },
  };
});

const RULES: ExamRules = {
  violationMode: "TerminateImmediately",
  maxWarnings: 0,
  requireFullscreen: true,
  blurToleranceMs: 1500,
  blockClipboard: true,
  blockExtendedDisplay: true,
  heartbeatTimeoutSeconds: 30,
  heartbeatIntervalSeconds: 5,
  mustAcknowledgeRules: true,
  endingActions: ["TabHidden", "FullscreenExit"],
};

const me = {
  user: { id: "s1", userName: "student1", fullName: "Aigerim Student", role: "Student", preferredLanguage: "en" },
  college: { name: "APEC", timeZone: "Asia/Almaty" },
  scope: "Full",
} as unknown as MeResponse;

const json = (body: unknown, status = 200, headers: Record<string, string> = {}) =>
  new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json", ...headers } });

let fullscreen: Element | null = null;

beforeEach(() => {
  document.cookie = "XSRF-TOKEN=t; path=/";
  configureApi({});
  hub.handlers.clear();
  hub.invoke.mockClear();
  fullscreen = document.documentElement;
  Object.defineProperty(document, "fullscreenElement", { configurable: true, get: () => fullscreen });
  Object.defineProperty(document, "fullscreenEnabled", { configurable: true, get: () => true });
  Object.defineProperty(document, "visibilityState", { configurable: true, get: () => "visible" });
  document.documentElement.requestFullscreen = vi.fn(async () => {
    fullscreen = document.documentElement;
  });
  document.exitFullscreen = vi.fn(async () => {
    fullscreen = null;
  });
  vi.spyOn(document, "hasFocus").mockReturnValue(true);
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

function setup(
  path: string,
  routes: { path: string; element: ReactNode }[],
  handler: (url: string, init: RequestInit) => Response,
) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit = {}) => handler(String(url), init));
  vi.stubGlobal("fetch", fetchMock);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(
    [{ element: <Outlet context={me} />, children: [...routes, { path: "*", element: <p>Elsewhere</p> }] }],
    { initialEntries: [path] },
  );
  const view = render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <RouterProvider router={router} />
      </ToastProvider>
    </QueryClientProvider>,
  );
  return { ...view, fetchMock, router };
}

describe("answer conversion", () => {
  it("round-trips every answer type", () => {
    const cases: [Parameters<typeof toQuestionAnswer>[0], QuestionAnswer][] = [
      ["SingleChoice", { type: "singleChoice", optionId: "a" }],
      ["MultipleChoice", { type: "multipleChoice", optionIds: ["a", "b"] }],
      ["TrueFalse", { type: "trueFalse", value: false }],
      ["ShortAnswer", { type: "shortAnswer", text: "pump" }],
      ["Numeric", { type: "numeric", value: 3.5 }],
      ["Calculated", { type: "calculated", value: "12.5" }],
      ["FillInTheBlanks", { type: "fillInTheBlanks", blanks: { b1: "oil" } }],
      ["Matching", { type: "matching", pairs: { l1: "r2" } }],
      ["Ordering", { type: "ordering", optionIds: ["c", "a", "b"] }],
      ["Essay", { type: "essay", text: "Long text" }],
    ];
    for (const [type, answer] of cases) expect(toQuestionAnswer(type, toViewAnswer(answer))).toEqual(answer);
  });

  it("sends null for cleared answers", () => {
    expect(toQuestionAnswer("ShortAnswer", { kind: "text", value: "  " })).toBeNull();
    expect(toQuestionAnswer("Matching", { kind: "pairs", values: { l1: "" } })).toBeNull();
    expect(toQuestionAnswer("Numeric", { kind: "number", value: null })).toBeNull();
  });
});

describe("blocked shortcuts", () => {
  const key = (k: string, mods: Partial<Record<"ctrlKey" | "metaKey" | "shiftKey" | "altKey", boolean>> = {}) => ({
    key: k,
    ctrlKey: false,
    metaKey: false,
    shiftKey: false,
    altKey: false,
    ...mods,
  });
  it("blocks DevTools, print, save and clipboard keys", () => {
    expect(isBlockedShortcut(key("F12"), false, true)).toBe(true);
    expect(isBlockedShortcut(key("I", { ctrlKey: true, shiftKey: true }), false, true)).toBe(true);
    expect(isBlockedShortcut(key("p", { metaKey: true }), false, true)).toBe(true);
    expect(isBlockedShortcut(key("v", { ctrlKey: true }), true, true)).toBe(true);
    expect(isBlockedShortcut(key("v", { ctrlKey: true }), true, false)).toBe(false);
  });
  it("keeps typing and Ctrl+A inside inputs", () => {
    expect(isBlockedShortcut(key("a"), true, true)).toBe(false);
    expect(isBlockedShortcut(key("a", { ctrlKey: true }), true, true)).toBe(false);
    expect(isBlockedShortcut(key("a", { ctrlKey: true }), false, true)).toBe(true);
  });
});

describe("useExamGuard", () => {
  function guard(rules = RULES, active = true) {
    const reports: GuardReport[] = [];
    const hook = renderHook(
      (props: { active: boolean }) =>
        useExamGuard({ attemptId: "a1", rules, active: props.active, tabId: "t1", report: (r) => reports.push(r) }),
      { initialProps: { active } },
    );
    return { reports, ...hook };
  }

  it("reports a hidden tab and leaving fullscreen", () => {
    const { reports } = guard();
    Object.defineProperty(document, "visibilityState", { configurable: true, get: () => "hidden" });
    document.dispatchEvent(new Event("visibilitychange"));
    fullscreen = null;
    document.dispatchEvent(new Event("fullscreenchange"));
    expect(reports.map((r) => r.type)).toEqual(["TabHidden", "FullscreenExit"]);
  });

  it("treats an 800 ms blur as brief with a 1500 ms tolerance, a long one as WindowBlur", () => {
    vi.useFakeTimers();
    const { reports } = guard();
    window.dispatchEvent(new Event("blur"));
    vi.advanceTimersByTime(800);
    window.dispatchEvent(new Event("focus"));
    expect(reports).toEqual([{ type: "BriefFocusLoss", durationMs: 800 }]);

    window.dispatchEvent(new Event("blur"));
    vi.advanceTimersByTime(1600);
    expect(reports[1]).toMatchObject({ type: "WindowBlur" });
    window.dispatchEvent(new Event("focus"));
    expect(reports).toHaveLength(2);
  });

  it("sends a beacon on page hide without a leave prompt", () => {
    const beacon = vi.fn((_url: string, _body?: BodyInit) => true);
    vi.stubGlobal("navigator", { ...navigator, sendBeacon: beacon });
    guard();
    const event = new Event("beforeunload", { cancelable: true });
    window.dispatchEvent(event);
    window.dispatchEvent(new Event("pagehide"));
    expect(event.defaultPrevented).toBe(false);
    expect(beacon).toHaveBeenCalledTimes(1);
    expect(beacon.mock.calls[0]?.[0]).toBe("/api/v1/me/attempts/a1/beacon");
  });

  it("blocks clipboard and context menu but lets the student type", () => {
    const { reports } = guard();
    const copy = new Event("copy", { cancelable: true, bubbles: true });
    document.body.dispatchEvent(copy);
    const menu = new Event("contextmenu", { cancelable: true, bubbles: true });
    document.body.dispatchEvent(menu);
    const textarea = document.createElement("textarea");
    document.body.append(textarea);
    const select = new Event("selectstart", { cancelable: true, bubbles: true });
    textarea.dispatchEvent(select);
    expect(copy.defaultPrevented).toBe(true);
    expect(menu.defaultPrevented).toBe(true);
    expect(select.defaultPrevented).toBe(false);
    expect(reports.map((r) => r.type)).toContain("ClipboardAttempt");
    textarea.remove();
  });

  it("reports nothing while inactive", () => {
    const { reports } = guard(RULES, false);
    Object.defineProperty(document, "visibilityState", { configurable: true, get: () => "hidden" });
    document.dispatchEvent(new Event("visibilitychange"));
    expect(reports).toEqual([]);
  });
});

describe("useAnswerOutbox", () => {
  it("debounces, keeps the latest answer and retries failures", async () => {
    vi.useFakeTimers();
    const sent: [number, QuestionAnswer | null][] = [];
    let fail = true;
    const send = vi.fn(async (position: number, answer: QuestionAnswer | null) => {
      if (fail) {
        fail = false;
        throw new TypeError("offline");
      }
      sent.push([position, answer]);
    });
    const { result } = renderHook(() => useAnswerOutbox(send, () => undefined));
    act(() => {
      result.current.queue(1, { type: "shortAnswer", text: "a" });
      result.current.queue(1, { type: "shortAnswer", text: "ab" });
    });
    expect(send).not.toHaveBeenCalled();
    await act(async () => {
      await vi.advanceTimersByTimeAsync(500);
    });
    expect(result.current.status).toBe("retrying");
    await act(async () => {
      await vi.advanceTimersByTimeAsync(1000);
    });
    expect(sent).toEqual([[1, { type: "shortAnswer", text: "ab" }]]);
    expect(result.current.status).toBe("saved");
  });

  it("stops when the attempt no longer accepts answers", async () => {
    vi.useFakeTimers();
    const fatal = vi.fn();
    const send = vi.fn(async () => {
      throw new ApiError({ status: 409, code: "ATTEMPT_NOT_IN_PROGRESS" });
    });
    const { result } = renderHook(() => useAnswerOutbox(send, fatal));
    act(() => result.current.queue(2, null));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(600);
    });
    expect(fatal).toHaveBeenCalledWith("ATTEMPT_NOT_IN_PROGRESS");
  });
});

describe("server clock", () => {
  it("ignores changes to the PC clock", () => {
    vi.useFakeTimers({ toFake: ["Date", "performance"] });
    recordServerTime(new Date(Date.now() + 5000).toISOString());
    const before = serverNow();
    vi.setSystemTime(Date.now() + 3_600_000);
    expect(Math.abs(serverNow() - before)).toBeLessThan(50);
  });
});

describe("system check", () => {
  const env = {
    fullscreen: true,
    ios: false,
    visible: true,
    focused: true,
    extended: false,
    websockets: true,
    cookies: true,
    server: true,
    supportedBrowser: true,
    phone: false,
  };
  it("passes on a normal computer", () => {
    expect(evaluateChecks(env, RULES).every((c) => c.status === "ok")).toBe(true);
  });
  it("blocks iOS, a second monitor when forbidden, and an unreachable server", () => {
    const failed = (e: Partial<typeof env>) =>
      evaluateChecks({ ...env, ...e }, RULES)
        .filter((c) => c.status === "fail")
        .map((c) => c.id);
    expect(failed({ ios: true })).toEqual(["fullscreen"]);
    expect(failed({ extended: true })).toEqual(["display"]);
    expect(failed({ server: false })).toEqual(["server"]);
    expect(
      evaluateChecks({ ...env, extended: true }, { ...RULES, blockExtendedDisplay: false }).find(
        (c) => c.id === "display",
      )?.status,
    ).toBe("warn");
  });
  it("recognises current browsers", () => {
    expect(isSupportedBrowser("Mozilla/5.0 (Windows NT 10.0) AppleWebKit/537.36 Chrome/140.0 Safari/537.36")).toBe(
      true,
    );
    expect(isSupportedBrowser("Mozilla/5.0 (Windows NT 6.1; Trident/7.0; rv:11.0) like Gecko")).toBe(false);
  });
});

// ---------- pages ----------

const details = {
  id: "t1",
  moduleName: "Pumps",
  title: "Pump basics",
  description: null,
  instructions: "<p>Read carefully.</p>",
  language: "en",
  durationMinutes: 30,
  availableFrom: "2026-12-01T00:00:00Z",
  availableUntil: "2026-12-31T00:00:00Z",
  questionCount: 2,
  navigationMode: "Free",
  requiresAccessCode: false,
  state: "Available",
  attemptsUsed: 0,
  attemptsAllowed: 1,
  activeAttemptId: null,
  rules: RULES,
};

const session: AttemptSession = {
  attemptId: "a1",
  deadlineAt: new Date(Date.now() + 30 * 60_000).toISOString(),
  serverNow: new Date().toISOString(),
  questionCount: 2,
  navigationMode: "Free",
  antiCheat: RULES,
  language: "en",
  watermarkText: "Aigerim Student · student1",
  resumed: false,
  testTitle: "Pump basics",
};

describe("PreExamPage", () => {
  it("shows the rules, waits for the checks and starts in fullscreen", async () => {
    const user = userEvent.setup();
    const { fetchMock, container } = setup(
      "/student/tests/t1",
      [
        { path: "/student/tests/:testId", element: <PreExamPage /> },
        { path: "/exam/:attemptId", element: <p>Exam opened</p> },
      ],
      (url) => {
        if (url === "/health/live") return new Response("ok");
        if (url.endsWith("/eligibility")) return json({ eligible: true, failures: [] });
        if (url.endsWith("/me/tests/t1/attempts")) return json(session);
        return json(details);
      },
    );
    expect(await screen.findByText("It ends the test immediately.")).toBeInTheDocument();
    const start = screen.getByRole("button", { name: "Start the test" });
    expect(start).toBeDisabled();
    await waitFor(() => expect(screen.getByText(/Connection to the server/).textContent).toContain("passed"));
    await user.click(screen.getByRole("checkbox", { name: "I have read and understand the rules" }));
    expect(start).toBeEnabled();
    expect(await axe(container)).toHaveNoViolations();

    await user.click(start);
    expect(await screen.findByText("Exam opened")).toBeInTheDocument();
    expect(document.documentElement.requestFullscreen).toHaveBeenCalled();
    const post = fetchMock.mock.calls.find(([u, init]) => String(u).endsWith("/attempts") && init?.method === "POST");
    expect(post).toBeTruthy();
  });

  it("stays on the page when fullscreen is refused", async () => {
    const user = userEvent.setup();
    document.documentElement.requestFullscreen = vi.fn(async () => {
      throw new Error("denied");
    });
    const { fetchMock } = setup(
      "/student/tests/t1",
      [{ path: "/student/tests/:testId", element: <PreExamPage /> }],
      (url) =>
        url === "/health/live"
          ? new Response("ok")
          : url.endsWith("/eligibility")
            ? json({ eligible: true, failures: [] })
            : json(details),
    );
    await user.click(await screen.findByRole("checkbox", { name: "I have read and understand the rules" }));
    await waitFor(() => expect(screen.getByRole("button", { name: "Start the test" })).toBeEnabled());
    await user.click(screen.getByRole("button", { name: "Start the test" }));
    expect(await screen.findByText(/did not allow full-screen/)).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === "POST")).toBe(false);
  });
});

describe("ExamPage", () => {
  const state = {
    attemptId: "a1",
    status: "InProgress",
    serverNow: new Date().toISOString(),
    deadlineAt: session.deadlineAt,
    questionCount: 2,
    answeredPositions: [],
    currentPosition: 1,
    navigationMode: "Free",
    warningsUsed: 0,
    maxWarnings: 0,
  };
  const question = {
    id: "q1",
    position: 1,
    questionCount: 2,
    type: "SingleChoice",
    text: "<p>Which pump?</p>",
    points: 1,
    imageFileId: null,
    imageAltText: null,
    options: [
      { id: "o1", text: "Centrifugal" },
      { id: "o2", text: "Piston" },
    ],
    matchTargets: [],
    maxWords: null,
    savedAnswer: null,
  };
  const handler = (url: string) => {
    if (url.endsWith("/state")) return json(state, 200, { "X-Server-Time": new Date().toISOString() });
    if (url.includes("/questions/") && url.endsWith("/answer"))
      return json({ position: 1, savedAt: new Date().toISOString(), changed: true });
    if (url.includes("/questions/")) return json(question);
    return json({});
  };

  it("shows the question in fullscreen, saves answers and ends on a termination push", async () => {
    rememberSession(session);
    const user = userEvent.setup();
    const { fetchMock } = setup("/exam/a1", [{ path: "/exam/:attemptId", element: <ExamPage /> }], handler);
    expect(await screen.findByText("Which pump?")).toBeInTheDocument();
    expect(screen.getAllByText(/Aigerim Student · student1/).length).toBeGreaterThan(0);

    await user.click(screen.getByRole("radio", { name: "Centrifugal" }));
    await waitFor(
      () =>
        expect(
          fetchMock.mock.calls.some(([u, i]) => String(u).endsWith("/questions/1/answer") && i?.method === "PUT"),
        ).toBe(true),
      { timeout: 2000 },
    );
    expect(await screen.findByText("Saved")).toBeInTheDocument();

    await act(async () => {
      hub.handlers.get("AttemptTerminated")?.({ attemptId: "a1", reason: "TerminatedViolation", code: "VIOLATION" });
    });
    expect(await screen.findByText("The test has ended")).toBeInTheDocument();
    expect(screen.queryByText("Which pump?")).not.toBeInTheDocument();
    expect(document.exitFullscreen).toHaveBeenCalled();
  });

  it("hides questions outside fullscreen and reports leaving it", async () => {
    rememberSession(session);
    setup("/exam/a1", [{ path: "/exam/:attemptId", element: <ExamPage /> }], handler);
    expect(await screen.findByText("Which pump?")).toBeInTheDocument();
    await act(async () => {
      fullscreen = null;
      document.dispatchEvent(new Event("fullscreenchange"));
    });
    expect(screen.getByText("Return to full-screen to continue")).toBeInTheDocument();
    expect(screen.queryByText("Which pump?")).not.toBeInTheDocument();
    await waitFor(() =>
      expect(hub.invoke).toHaveBeenCalledWith("ReportViolation", expect.objectContaining({ type: "FullscreenExit" })),
    );
  });
});

describe("bundle isolation", () => {
  it("exam and student code import nothing from teacher, admin or AI", () => {
    const files = import.meta.glob(
      ["./**/*.{ts,tsx}", "../student/**/*.{ts,tsx}", "!./**/*.test.tsx", "!../student/**/*.test.tsx"],
      {
        query: "?raw",
        import: "default",
        eager: true,
      },
    );
    expect(Object.keys(files).length).toBeGreaterThan(5);
    for (const [path, source] of Object.entries(files)) {
      expect(String(source), path).not.toMatch(/features\/(teacher|admin|ai)\b/);
    }
  });
});
