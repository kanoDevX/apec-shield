import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { axe } from "vitest-axe";

import { ToastProvider } from "@/components/ui/Toast";
import { correctAnswerLines } from "@/features/exam/PracticeFeedback";
import { secondsLeft } from "@/features/exam/QuestionTimer";
import { ReadingMenu, readingAttributes } from "@/features/exam/ReadingMenu";
import type { StudentResult } from "@/features/student/api";
import { newTestRequest } from "@/features/teacher/api";
import { configureApi } from "@/lib/api";
import { DEFAULT_EXAM_READING, getExamReading, setExamReading } from "@/lib/preferences";

import { activeParticipants, effectiveMinutes, type ExamSession, pinSecondsLeft, sessionsApi, timeBadge } from "./api";
import { JoinSessionPage } from "./JoinSessionPage";
import { applyPreset } from "./KindCards";
import { practiceBars } from "./PracticeProgress";
import { WaitingRoomPage } from "./WaitingRoomPage";

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });

function renderAt(
  path: string,
  routes: { path: string; element: ReactNode }[],
  handler: (url: string, init: RequestInit) => Response,
) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit = {}) => handler(url, init));
  vi.stubGlobal("fetch", fetchMock);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(routes, { initialEntries: [path] });
  const view = render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <RouterProvider router={router} />
      </ToastProvider>
    </QueryClientProvider>,
  );
  return { ...view, fetchMock, router };
}

beforeEach(() => {
  document.cookie = "XSRF-TOKEN=t; path=/";
  configureApi({});
});
afterEach(() => vi.unstubAllGlobals());

describe("time and PIN helpers", () => {
  it("computes the effective time like “40 min × 1.5 = 60 min”", () => {
    expect(effectiveMinutes(40, 1.5)).toBe(60);
    expect(effectiveMinutes(45, 1.25, 10)).toBe(67);
    expect(effectiveMinutes(30)).toBe(30);
  });

  it("labels extra time only when there is some", () => {
    expect(timeBadge(1.5, 0)).toEqual({ percent: 50, minutes: 0 });
    expect(timeBadge(1, 15)).toEqual({ percent: 0, minutes: 15 });
    expect(timeBadge(1, 0)).toBeNull();
  });

  it("counts PIN and question seconds down to zero, never below", () => {
    const now = Date.parse("2026-12-10T10:00:00Z");
    expect(pinSecondsLeft("2026-12-10T10:00:12.300Z", now)).toBe(13);
    expect(pinSecondsLeft("2026-12-10T09:59:00Z", now)).toBe(0);
    expect(secondsLeft(now + 9_100, now)).toBe(10);
    expect(secondsLeft(now - 1, now)).toBe(0);
  });

  it("does not count removed students in the lobby", () => {
    const session = {
      participants: [
        { studentId: "a", kicked: false },
        { studentId: "b", kicked: true },
      ],
    } as ExamSession;
    expect(activeParticipants(session).map((p) => p.studentId)).toEqual(["a"]);
  });
});

describe("test kind presets", () => {
  it("practice drops sessions and networks; exam keeps them", () => {
    const base = {
      ...newTestRequest("T", "2026-12-11T04:00:00Z", "2026-12-11T06:00:00Z"),
      requireSession: true,
      allowedNetworkIds: ["n1"],
    };
    const practice = applyPreset(base, {
      kind: "Practice",
      antiCheat: { ...base.antiCheat, requireFullscreen: false },
      maxAttempts: 10,
      resultVisibility: "ScoreAndReview",
      allowsSessionsAndNetworks: false,
    });
    expect(practice).toMatchObject({
      kind: "Practice",
      maxAttempts: 10,
      requireSession: false,
      allowedNetworkIds: null,
    });
    expect(practice.antiCheat.requireFullscreen).toBe(false);
    const exam = applyPreset(base, {
      kind: "Exam",
      antiCheat: base.antiCheat,
      maxAttempts: 1,
      resultVisibility: "ScoreOnly",
      allowsSessionsAndNetworks: true,
    });
    expect(exam).toMatchObject({ kind: "Exam", requireSession: true, allowedNetworkIds: ["n1"] });
  });
});

describe("practice mode", () => {
  it("shows the correct answer as plain text, never HTML", () => {
    const lines = correctAnswerLines(
      {
        id: "q",
        type: "SingleChoice",
        text: "",
        points: 1,
        imageUrl: null,
        imageAlt: null,
        options: [
          { id: "o1", text: "<b>Centrifugal</b>" },
          { id: "o2", text: "Piston" },
        ],
      },
      {
        isCorrect: false,
        points: 0,
        maxPoints: 1,
        pendingManual: false,
        correctOptionIds: ["o1"],
        correctPairs: [],
        acceptedAnswers: [],
        acceptedBlanks: {},
        correctValue: null,
        explanation: null,
      },
    );
    expect(lines).toEqual(["Centrifugal"]);
  });

  it("turns the review into per-question bars", () => {
    const result = {
      review: [
        { position: 1, points: 2, pointsAwarded: 2, isCorrect: true },
        { position: 2, points: 2, pointsAwarded: 1, isCorrect: false },
        { position: 3, points: 5, pointsAwarded: null, isCorrect: null },
      ],
    } as StudentResult;
    expect(practiceBars(result)).toEqual([
      { name: 1, value: 100, correct: true },
      { name: 2, value: 50, correct: false },
      { name: 3, value: null, correct: null },
    ]);
  });
});

describe("exam reading options", () => {
  it("are stored per user and become data attributes", () => {
    setExamReading("u1", { fontScale: 150, highContrast: true, wideSpacing: false, easyFont: true });
    expect(getExamReading("u1")).toEqual({ fontScale: 150, highContrast: true, wideSpacing: false, easyFont: true });
    expect(getExamReading("someone-else")).toEqual(DEFAULT_EXAM_READING);
    expect(readingAttributes(getExamReading("u1"))).toEqual({
      "data-font-scale": "150",
      "data-high-contrast": "",
      "data-wide-spacing": undefined,
      "data-easy-font": "",
    });
  });

  it("the Aa popover changes options in the page without blurring it", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    const blur = vi.fn();
    window.addEventListener("blur", blur);
    const { container } = render(<ReadingMenu value={DEFAULT_EXAM_READING} onChange={onChange} />);
    await user.click(screen.getByRole("button", { name: "Reading options" }));
    await user.click(screen.getByRole("radio", { name: "125 %" }));
    await user.click(screen.getByRole("switch", { name: "High contrast" }));
    expect(onChange).toHaveBeenCalledWith({ fontScale: 125 });
    expect(onChange).toHaveBeenCalledWith({ highContrast: true });
    expect(blur).not.toHaveBeenCalled();
    expect(await axe(container)).toHaveNoViolations();
    await user.keyboard("{Escape}");
    expect(screen.queryByRole("group", { name: "Reading options" })).toBeNull();
    window.removeEventListener("blur", blur);
  });
});

describe("joining a session", () => {
  it("rejects a wrong PIN with a message and lets the student retry", async () => {
    const { fetchMock } = renderAt("/student/join", [{ path: "/student/join", element: <JoinSessionPage /> }], () =>
      json(
        {
          status: 400,
          title: "Bad",
          code: "SESSION_PIN_INVALID",
          errors: [{ field: "pin", code: "SESSION_PIN_INVALID" }],
        },
        400,
      ),
    );
    fireEvent.change(await screen.findByLabelText("Digit 1 of 6"), { target: { value: "123456" } });
    expect(await screen.findByText("The session PIN is wrong.")).toBeInTheDocument();
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toContain("/me/sessions/join");
    expect(JSON.parse(String(init.body))).toEqual({ pin: "123456" });
  });

  it("the waiting room enables “begin” only after the teacher starts", async () => {
    let status = "Lobby";
    renderAt(
      "/student/sessions/s1",
      [{ path: "/student/sessions/:sessionId", element: <WaitingRoomPage /> }],
      (url) => {
        if (url.includes("/health/live")) return new Response("ok");
        if (url.includes("/me/sessions/s1"))
          return json({
            sessionId: "s1",
            testId: "t1",
            testTitle: "Drilling exam",
            room: "Lab 214",
            status,
            isPaused: false,
            startedAt: null,
            attemptId: null,
          });
        if (url.includes("/me/tests/t1"))
          return json({
            id: "t1",
            moduleName: "Drilling",
            title: "Drilling exam",
            description: null,
            instructions: null,
            language: "en",
            durationMinutes: 40,
            availableFrom: "2026-12-10T00:00:00Z",
            availableUntil: "2026-12-11T00:00:00Z",
            questionCount: 10,
            navigationMode: "Free",
            requiresAccessCode: false,
            state: "Available",
            attemptsUsed: 0,
            attemptsAllowed: 1,
            activeAttemptId: null,
            kind: "Exam",
            rules: {
              violationMode: "TerminateImmediately",
              maxWarnings: 0,
              requireFullscreen: false,
              blurToleranceMs: 1500,
              blockClipboard: false,
              blockExtendedDisplay: false,
              heartbeatTimeoutSeconds: 30,
              heartbeatIntervalSeconds: 5,
              mustAcknowledgeRules: true,
              endingActions: [],
            },
          });
        return json({});
      },
    );
    expect(await screen.findByText("Waiting for your teacher to start…")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Begin" })).toBeDisabled();
    status = "Running";
    await waitFor(() => expect(screen.getByRole("button", { name: "Begin" })).toBeEnabled(), { timeout: 5000 });
  }, 10_000);
});

describe("pausing a session", () => {
  it("sends the optional reason as JSON and no body without one", async () => {
    const bodies: (string | null)[] = [];
    vi.stubGlobal(
      "fetch",
      vi.fn(async (_url: string, init: RequestInit = {}) => {
        bodies.push(typeof init.body === "string" ? init.body : null);
        return new Response("{}", { status: 200, headers: { "Content-Type": "application/json" } });
      }),
    );
    await sessionsApi.pause("t1", "s1", "Fire drill");
    await sessionsApi.pause("t1", "s1");
    expect(bodies.at(-2)).toBe(JSON.stringify({ reason: "Fire drill" }));
    expect(bodies.at(-1)).toBeNull();
  });
});
