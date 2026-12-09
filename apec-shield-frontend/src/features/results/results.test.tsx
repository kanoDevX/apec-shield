import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { createMemoryRouter, Outlet, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { axe } from "vitest-axe";

import { ToastProvider } from "@/components/ui/Toast";
import { correctAnswerText, yourAnswerText } from "@/features/student/review";
import { configureApi } from "@/lib/api";
import { fileNameFrom } from "@/lib/download";
import { i18n } from "@/lib/i18n";

import type { AttemptQuestion, Gradebook, ItemStatistics, LiveAttempt, LiveTest } from "./api";
import { RestoreDialog, restorePreviewMinutes } from "./AttemptActions";
import { ChartCard, correctness } from "./AttemptDetailPage";
import { answerKeyText, formatDuration, violationLabel } from "./format";
import { applyFilter, LiveMonitorPage } from "./LiveMonitorPage";
import { heatClass, studentsAtRisk } from "./ModuleStatisticsPage";
import { reviewNotes } from "./StatisticsPage";

// ---------- SignalR stub: records handlers so tests can push server messages ----------
const hub = vi.hoisted(() => ({
  handlers: new Map<string, (arg?: unknown) => void>(),
  invoke: vi.fn(async (method: string) => (method === "JoinTest" ? true : null) as unknown),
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
        start: async () => undefined,
        stop: async () => undefined,
        invoke: hub.invoke,
      };
    }
  }
  return { HubConnectionBuilder: Builder, HubConnectionState: { Connected: "Connected" }, LogLevel: { None: 6 } };
});

const me = {
  user: {
    id: "u1",
    userName: "teacher",
    fullName: "Teacher",
    role: "Teacher",
    preferredLanguage: "en",
    mfaEnabled: true,
  },
  college: { name: "APEC", timeZone: "Asia/Almaty" },
  scope: "Full",
};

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
  const router = createMemoryRouter([{ element: <Outlet context={me} />, children: routes }], {
    initialEntries: [path],
  });
  const view = render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <RouterProvider router={router} />
      </ToastProvider>
    </QueryClientProvider>,
  );
  return { ...view, fetchMock };
}

const live = (over: Partial<LiveAttempt> = {}): LiveAttempt => ({
  attemptId: "a1",
  studentId: "s1",
  fullName: "Aigerim Bekova",
  userName: "aigerim",
  attemptNumber: 1,
  status: "InProgress",
  startedAt: "2026-12-09T09:00:00Z",
  deadlineAt: "2026-12-09T10:00:00Z",
  remainingSeconds: 1800,
  answered: 3,
  questionCount: 10,
  violationCount: 0,
  warningCount: 0,
  cheatingSuspected: false,
  restoreCount: 0,
  online: true,
  lastHeartbeatAt: null,
  ...over,
});

beforeEach(async () => {
  configureApi({});
  hub.handlers.clear();
  hub.invoke.mockClear();
  await i18n.changeLanguage("en");
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("restore dialog", () => {
  it("previews the minutes the student will have", () => {
    expect(restorePreviewMinutes("ResumeSameAttempt", 600, 45, 5)).toBe(15);
    expect(restorePreviewMinutes("GrantNewAttempt", 600, 45, 5)).toBe(50);
  });

  it("requires a 10+ character reason and posts mode, minutes and reason", async () => {
    const user = userEvent.setup();
    const { fetchMock } = renderAt(
      "/x",
      [
        {
          path: "/x",
          element: (
            <RestoreDialog
              open
              onClose={() => undefined}
              attemptId="a1"
              testId="t1"
              studentName="Aigerim"
              remainingSeconds={600}
              durationMinutes={45}
            />
          ),
        },
      ],
      () =>
        json({
          attemptId: "a1",
          status: "InProgress",
          remainingSeconds: 1200,
          restoreCount: 1,
          frequentRestores: false,
        }),
    );

    expect(screen.getByText("Aigerim will have 10 minutes.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Restore" }));
    expect(await screen.findByText("Write at least 10 characters.")).toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();

    await user.click(screen.getByRole("radio", { name: /Grant a new attempt/ }));
    const minutes = screen.getByRole("spinbutton", { name: /Extra minutes/ });
    await user.clear(minutes);
    await user.type(minutes, "10");
    await user.type(screen.getByRole("textbox", { name: /Reason/ }), "Power outage in room 204");
    expect(screen.getByText("Aigerim will have 55 minutes.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Restore" }));

    await waitFor(() => expect(fetchMock.mock.calls.some(([u]) => String(u).includes("/restore"))).toBe(true));
    const [url, init = {}] = fetchMock.mock.calls.find(([u]) => String(u).includes("/restore"))!;
    expect(url).toContain("/api/v1/attempts/a1/restore");
    expect(init.method).toBe("POST");
    expect(JSON.parse(String(init.body))).toEqual({
      mode: "GrantNewAttempt",
      extraMinutes: 10,
      reason: "Power outage in room 204",
    });
  });
});

describe("live monitor", () => {
  const snapshot: LiveTest = {
    testId: "t1",
    title: "Pumps",
    serverTime: new Date().toISOString(),
    assignedStudents: 3,
    notStarted: 1,
    finished: 0,
    attempts: [
      live(),
      live({ attemptId: "a2", studentId: "s2", fullName: "Bolat Nurov", status: "TerminatedViolation" }),
    ],
  };

  it("joins the test and highlights a tile when a violation arrives", async () => {
    renderAt("/teacher/tests/t1/live", [{ path: "/teacher/tests/:testId/live", element: <LiveMonitorPage /> }], () =>
      json(snapshot),
    );
    const tile = await screen.findByRole("article", { name: "Aigerim Bekova" });
    expect(hub.invoke).toHaveBeenCalledWith("JoinTest", "t1");
    expect(tile.className).not.toContain("violation-flash");

    act(() => {
      hub.handlers.get("Violation")?.({
        attemptId: "a1",
        type: "TabHidden",
        action: "Warned",
        at: new Date().toISOString(),
      });
    });

    const updated = screen.getByRole("article", { name: "Aigerim Bekova" });
    expect(updated.className).toContain("violation-flash");
    expect(updated).toHaveTextContent("1 violation · Switched tab");
    expect(await screen.findByText("Aigerim Bekova: Switched tab")).toBeInTheDocument();
  });

  it("filters tiles by state", () => {
    const list = [
      live(),
      live({ attemptId: "a2", status: "TerminatedViolation" }),
      live({ attemptId: "a3", status: "Submitted" }),
    ];
    expect(applyFilter(list, "all")).toHaveLength(3);
    expect(applyFilter(list, "inProgress").map((a) => a.attemptId)).toEqual(["a1"]);
    expect(applyFilter(list, "terminated").map((a) => a.attemptId)).toEqual(["a2"]);
  });
});

describe("export", () => {
  it("uses the localised file name from Content-Disposition", () => {
    const header = `attachment; filename="results.xlsx"; filename*=UTF-8''${encodeURIComponent("Результаты — Насосы.xlsx")}`;
    expect(fileNameFrom(header, "fallback.xlsx")).toBe("Результаты — Насосы.xlsx");
    expect(fileNameFrom('attachment; filename="plain.csv"', "x")).toBe("plain.csv");
    expect(fileNameFrom(null, "x.csv")).toBe("x.csv");
  });
});

describe("charts", () => {
  it("toggles a chart into an accessible table", async () => {
    const user = userEvent.setup();
    const { container } = render(
      <ChartCard
        title="Score distribution"
        table={
          <table>
            <tbody>
              <tr>
                <td>0–10%</td>
                <td>2</td>
              </tr>
            </tbody>
          </table>
        }
      >
        <div data-testid="chart" />
      </ChartCard>,
    );
    expect(screen.getByTestId("chart")).toBeInTheDocument();
    await user.click(screen.getByRole("switch", { name: "Show as table" }));
    expect(screen.queryByTestId("chart")).not.toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "0–10%" })).toBeInTheDocument();
    expect(await axe(container)).toHaveNoViolations();
  });
});

describe("formatting", () => {
  it("formats durations and violation labels", () => {
    expect(formatDuration(65)).toBe("1:05");
    expect(formatDuration(3725)).toBe("1:02:05");
    expect(formatDuration(null)).toBe("—");
    expect(violationLabel("FullscreenExit")).toBe("Exited full screen");
    expect(violationLabel("<script>")).toBe("Other (<script>)");
  });

  it("explains review flags in plain language", () => {
    const item = { difficulty: 0.12, reviewReasons: ["TOO_HARD", "LOW_DISCRIMINATION"] } as unknown as ItemStatistics;
    const notes = reviewNotes(item);
    expect(notes[0]).toContain("Only 12% answered correctly");
    expect(notes[1]).toContain("Strong and weak students");
  });

  it("shades the heatmap and finds students at risk", () => {
    expect(heatClass(null)).toContain("bg-sunken");
    expect(heatClass(90)).toContain("bg-brand-700");
    const gradebook = {
      items: [],
      students: [
        { studentId: "s1", fullName: "A", weightedPercent: 40, cells: [{ testId: "t1", percent: 40 }] },
        { studentId: "s2", fullName: "B", weightedPercent: 80, cells: [{ testId: "t1", percent: 80 }] },
      ],
    } as unknown as Gradebook;
    expect(studentsAtRisk(gradebook).map((s) => s.studentId)).toEqual(["s1"]);
  });

  it("shows answer keys and correctness", () => {
    const q = {
      type: "SingleChoice",
      options: [
        { id: "o1", text: "<b>Centrifugal</b>", isCorrect: true, orderIndex: 0 },
        { id: "o2", text: "Piston", isCorrect: false, orderIndex: 1 },
      ],
      answerKey: null,
      answer: { type: "singleChoice", optionId: "o2" },
      isCorrect: false,
      pointsAwarded: 0,
      needsManualGrading: false,
      manuallyGraded: false,
    } as unknown as AttemptQuestion;
    expect(answerKeyText(q)).toBe("Centrifugal");
    expect(correctness(q)).toBe("wrong");
    expect(correctness({ ...q, answer: null })).toBe("unanswered");
    expect(
      answerKeyText({ ...q, type: "Numeric", answerKey: { type: "numeric", value: 5, tolerance: 0.5, unit: "bar" } }),
    ).toBe("5 ± 0.5 bar");
  });
});

describe("student review", () => {
  it("shows your answer and the correct answer without teacher code", async () => {
    const q = {
      type: "MultipleChoice",
      options: [
        { id: "o1", text: "Valve", isCorrect: true },
        { id: "o2", text: "Pump", isCorrect: true },
        { id: "o3", text: "Pipe", isCorrect: false },
      ],
      correctAnswer: { type: "choice" as const },
    };
    expect(yourAnswerText(q, { type: "multipleChoice", optionIds: ["o1", "o3"] })).toBe("Valve; Pipe");
    expect(correctAnswerText(q)).toBe("Valve; Pump");
    expect(yourAnswerText(q, null)).toBe("No answer");
    expect(correctAnswerText({ type: "Essay", options: [], correctAnswer: { type: "essay" } })).toBeNull();

    const sources = [
      (await import("@/features/student/ResultPage.tsx?raw")).default,
      (await import("@/features/student/review.ts?raw")).default,
      (await import("@/features/student/api.ts?raw")).default,
    ];
    for (const source of sources) {
      expect(source).not.toMatch(/features\/(teacher|ai|results|admin)\//);
    }
  });
});
