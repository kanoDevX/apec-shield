import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { i18n } from "@/lib/i18n";
import { renderWithProviders } from "@/test/render";

import { type Question, type Test, teacherApi } from "./api";
import { fromQuestion, validateDraft } from "./builder/questionModel";
import { TestSettingsPanel, windowSpan } from "./builder/TestSettingsPanel";

/**
 * A test exactly as the API sends it: null fields are left out of the JSON (WhenWritingNull). A missing
 * `questionsPerAttempt` used to show "NaN" and block saving every setting, the dates included.
 */
function apiTest(): Test {
  return {
    id: "t1",
    moduleId: "m1",
    title: "Petroleum basics",
    language: "en",
    status: "Draft",
    durationMinutes: 45,
    availableFrom: "2026-12-10T04:00:00+00:00",
    availableUntil: "2026-12-11T06:00:00+00:00",
    maxAttempts: 1,
    shuffleQuestions: false,
    shuffleOptions: false,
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
    },
    hasAccessCode: false,
    questionCount: 3,
    maxScore: 3,
    attemptCount: 0,
    createdAt: "2026-12-01T00:00:00Z",
    rowVersion: "rv1",
    drawRuleCount: 0,
    drawnQuestionCount: 0,
    kind: "Exam",
    requireSession: false,
    appealWindowDays: 3,
  } as unknown as Test;
}

function renderPanel(test: Test) {
  return renderWithProviders(
    <TestSettingsPanel
      test={test}
      open
      onClose={() => {}}
      onSaved={() => {}}
      onStatus={() => {}}
      timeZone="Asia/Almaty"
    />,
  );
}

describe("test settings", () => {
  afterEach(() => vi.restoreAllMocks());

  it("saves a changed end time when the API left out the null fields", async () => {
    const test = apiTest();
    const update = vi
      .spyOn(teacherApi, "updateTest")
      .mockImplementation(async (_id, body) => ({ ...test, ...body, rowVersion: "rv2" }) as Test);
    renderPanel(test);

    expect(screen.getByRole("spinbutton", { name: /questions per attempt/i })).toHaveValue("");
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByText("Open for 1 day 2 h.")).toBeInTheDocument();

    const until = document.querySelectorAll<HTMLInputElement>('input[type="datetime-local"]')[1]!;
    expect(until.value).toBe("2026-12-11T11:00");
    fireEvent.change(until, { target: { value: "2026-12-11T13:30" } });

    await waitFor(() => expect(update).toHaveBeenCalled(), { timeout: 3000 });
    const sent = update.mock.calls[0]![1];
    expect(sent.availableUntil).toBe("2026-12-11T08:30:00.000Z");
    expect(sent.questionsPerAttempt).toBeNull();
  });

  it("lists what blocks saving at the top and leads to the field", async () => {
    vi.spyOn(teacherApi, "updateTest");
    renderPanel(apiTest());
    fireEvent.change(screen.getByRole("spinbutton", { name: /duration/i }), { target: { value: "0" } });

    const summary = await screen.findByRole("alert");
    expect(summary).toHaveTextContent("Not saved: 1 setting needs fixing");
    fireEvent.click(screen.getByRole("button", { name: /^Duration:/ }));
    expect(screen.getByRole("spinbutton", { name: /duration/i })).toHaveFocus();
    expect(teacherApi.updateTest).not.toHaveBeenCalled();
  });

  it("describes how long the test stays open", () => {
    const t = (key: string, o: { count: number }) => i18n.t(key as never, o);
    expect(windowSpan("2026-12-10T04:00:00Z", "2026-12-10T07:30:00Z", t)).toBe("3 h 30 min");
    expect(windowSpan("2026-12-10T04:00:00Z", "2026-12-12T04:00:00Z", t)).toBe("2 days");
    expect(windowSpan("2026-12-10T04:00:00Z", "2026-12-10T04:00:00Z", t)).toBeNull();
  });
});

describe("question from the API", () => {
  it("is valid without the null fields the API leaves out", () => {
    const q = {
      id: "q1",
      type: "SingleChoice",
      text: "<p>What is frequency?</p>",
      points: 1,
      difficulty: "Medium",
      orderIndex: 0,
      options: [
        { id: "o1", text: "Cycles per second", isCorrect: true, orderIndex: 0 },
        { id: "o2", text: "Peak value", isCorrect: false, orderIndex: 1 },
      ],
      answerKey: { type: "choice", allOrNothing: false, partialOrdering: false },
      explanation: "From the lecture.",
      source: "AiGenerated",
      rowVersion: "rv1",
    } as unknown as Question;
    const draft = fromQuestion(q);
    expect(draft.timeLimitSeconds).toBeNull();
    expect(draft.imageFileId).toBeNull();
    expect(validateDraft(draft)).toEqual([]);
  });
});
