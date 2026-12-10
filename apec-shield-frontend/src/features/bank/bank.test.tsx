import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { axe } from "vitest-axe";

import { ToastProvider } from "@/components/ui/Toast";
import { parseCalculatedProposal, parseImportDraft, parseQualityIssues } from "@/features/ai/api";
import { toReviewItem } from "@/features/ai/importModel";
import { CalculatedEditor } from "@/features/teacher/builder/CalculatedEditor";
import {
  CALC_TEMPLATES,
  defaultDefinition,
  insertAt,
  missingPlaceholders,
  toDefinition,
  tokenizeFormula,
  toKey,
  variableProblems,
} from "@/features/teacher/builder/calculatedModel";
import { NumericAiSuggest } from "@/features/teacher/builder/NumericAiSuggest";
import { starterDraft, validateDraft } from "@/features/teacher/builder/questionModel";
import { configureApi } from "@/lib/api";

import { type BankCategory, buildTree, categoryPath, choose, guessFormat, subtreeIds } from "./api";
import { combinations, poolStatus } from "./DrawRules";
import { displayValue, wordDiff } from "./diff";
import { highlightParts } from "./parts";

const cat = (id: string, parentId: string | null, name = id): BankCategory => ({
  id,
  parentId,
  name,
  depth: 0,
  isOwner: true,
  sharedRole: null,
  ownerName: null,
  questionCount: 1,
  rowVersion: "r",
});

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });

function renderWith(node: ReactNode, handler: (url: string, init: RequestInit) => Response) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit = {}) => handler(url, init));
  vi.stubGlobal("fetch", fetchMock);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const view = render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <MemoryRouter>{node}</MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  );
  return { ...view, fetchMock };
}

beforeEach(() => {
  document.cookie = "XSRF-TOKEN=t; path=/";
  configureApi({});
});
afterEach(() => vi.unstubAllGlobals());

describe("category helpers", () => {
  const list = [cat("a", null, "Drilling"), cat("b", "a", "Mud"), cat("c", "b", "Density"), cat("d", null, "Geology")];

  it("builds a sorted tree and treats orphans as roots", () => {
    const tree = buildTree([...list, cat("x", "missing", "Orphan")]);
    expect(tree.map((n) => n.name)).toEqual(["Drilling", "Geology", "Orphan"]);
    expect(tree[0]?.children[0]?.children[0]?.name).toBe("Density");
  });

  it("finds a subtree (a category cannot move into itself)", () => {
    expect([...subtreeIds(list, "a")].sort()).toEqual(["a", "b", "c"]);
    expect([...subtreeIds(list, "d")]).toEqual(["d"]);
  });

  it("writes category paths", () => {
    expect(categoryPath(list, "c")).toBe("Drilling ▸ Mud ▸ Density");
  });

  it("guesses import formats from the file name", () => {
    expect(guessFormat("quiz.xml")).toBe("MoodleXml");
    expect(guessFormat("export.gift")).toBe("Gift");
    expect(guessFormat("aiken.txt")).toBe("Aiken");
    expect(guessFormat("bank.json")).toBe("ApecJson");
    expect(guessFormat("package.zip")).toBe("Qti21");
  });
});

describe("draw rules", () => {
  it("counts combinations", () => {
    expect(choose(5, 2)).toBe(10);
    expect(choose(3, 5)).toBe(0);
    expect(
      combinations([
        { poolSize: 23, count: 5 },
        { poolSize: 10, count: 2 },
      ]),
    ).toBe(33649 * 45);
  });

  it("rates the pool: short, small (< 2×count) or ok", () => {
    expect(poolStatus(4, 5)).toBe("short");
    expect(poolStatus(9, 5)).toBe("small");
    expect(poolStatus(10, 5)).toBe("ok");
  });
});

describe("version diff", () => {
  it("marks added and removed words", () => {
    const parts = wordDiff("The pump is fast", "The big pump is slow");
    expect(parts.filter((p) => p.op === "add").map((p) => p.text.trim())).toEqual(["big", "slow"]);
    expect(parts.filter((p) => p.op === "del").map((p) => p.text.trim())).toEqual(["fast"]);
    expect(
      parts
        .filter((p) => p.op !== "del")
        .map((p) => p.text)
        .join(""),
    ).toBe("The big pump is slow");
  });

  it("shows field values as text", () => {
    expect(displayValue("<p>Hello <b>world</b></p>")).toBe("Hello world");
    expect(
      displayValue([
        { text: "A", isCorrect: true },
        { text: "B", isCorrect: false },
      ]),
    ).toBe("✓ A\n• B");
    expect(displayValue(null)).toBe("");
  });

  it("highlights search hits without HTML", () => {
    expect(highlightParts("Mud weight and MUD loss", "mud")).toEqual([
      { text: "Mud", hit: true },
      { text: " weight and ", hit: false },
      { text: "MUD", hit: true },
      { text: " loss", hit: false },
    ]);
    expect(highlightParts("a+b", "+")).toEqual([
      { text: "a", hit: false },
      { text: "+", hit: true },
      { text: "b", hit: false },
    ]);
  });
});

describe("calculated questions", () => {
  it("round-trips the key and fills defaults", () => {
    const def = CALC_TEMPLATES.hydrostatic;
    expect(toDefinition(toKey(def))).toEqual(def);
    expect(toDefinition({ type: "calculated" }).answerDecimals).toBe(2);
    expect(toDefinition(null)).toEqual(defaultDefinition());
  });

  it("checks variables like the server", () => {
    const v = (name: string, min = 1, max = 2, step = 1) => ({ name, min, max, step, decimals: 0, unit: null });
    expect(variableProblems([v("rho"), v("1x"), v("sqrt"), v("rho"), v("h", 5, 5), v("k", 1, 2, 0)])).toEqual([
      "nameDuplicate",
      "nameInvalid",
      "nameInvalid",
      "nameDuplicate",
      "range",
      "step",
    ]);
    expect(missingPlaceholders("<p>{rho} and {h}</p>", [v("rho"), v("h"), v("g")])).toEqual(["g"]);
  });

  it("tokenizes formulas for highlighting", () => {
    const tokens = tokenizeFormula("rho * 9.81e0 * sqrt(h) + pi - zz", ["rho", "h"]);
    const kinds = Object.fromEntries(tokens.filter((x) => x.kind !== "space").map((x) => [x.text, x.kind]));
    expect(kinds).toMatchObject({
      rho: "variable",
      "9.81e0": "number",
      sqrt: "function",
      h: "variable",
      pi: "constant",
      zz: "unknown",
      "*": "operator",
    });
    expect(tokens.map((x) => x.text).join("")).toBe("rho * 9.81e0 * sqrt(h) + pi - zz");
  });

  it("inserts at the caret", () => {
    expect(insertAt("a + b", "sqrt(", 4)).toEqual({ value: "a + sqrt(b", caret: 9 });
  });

  it("a starter calculated question is valid", () => {
    const draft = starterDraft("Calculated", {
      question: "Q",
      option: () => "o",
      answer: "a",
      blankSentence: "s",
      left: () => "l",
      right: () => "r",
      trueLabel: "True",
    });
    expect(validateDraft(draft)).toEqual([]);
    expect(draft.text).toContain("{a}");
  });

  it("shows the formula error at its exact position and five samples", async () => {
    const draft = starterDraft("Calculated", {
      question: "Q",
      option: () => "o",
      answer: "a",
      blankSentence: "s",
      left: () => "l",
      right: () => "r",
      trueLabel: "True",
    });
    const user = userEvent.setup();
    let calls = 0;
    const onChange = vi.fn();
    const { rerender, container } = renderWith(
      <CalculatedEditor draft={draft} onChange={onChange} readOnly={false} />,
      (url) => {
        expect(url).toContain("/questions/calculated/preview");
        calls++;
        if (calls === 1) {
          return json({
            samples: Array.from({ length: 5 }, (_, i) => ({
              values: { a: i, b: 1 },
              expected: i + 1,
              expectedText: String(i + 1),
              text: `<p>${i} + 1</p>`,
            })),
            stable: true,
            unusedVariables: [],
          });
        }
        return json(
          {
            status: 400,
            errors: [{ field: "definition", code: "UNKNOWN_VARIABLE", values: { position: 4 } }],
          },
          400,
        );
      },
    );
    await waitFor(() => expect(screen.getAllByText(/Variant \d/)).toHaveLength(5));
    expect(await axe(container)).toHaveNoViolations();

    rerender(
      <QueryClientProvider client={new QueryClient()}>
        <ToastProvider>
          <MemoryRouter>
            <CalculatedEditor
              draft={{ ...draft, rawKey: toKey({ ...defaultDefinition(), formula: "a + zz" }) }}
              onChange={onChange}
              readOnly={false}
            />
          </MemoryRouter>
        </ToastProvider>
      </QueryClientProvider>,
    );
    expect(await screen.findByText(/character 5/)).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Insert sqrt" }));
    expect(onChange).toHaveBeenCalled();
  });
});

describe("AI output in the question bank is untrusted too", () => {
  it("parses quality issues and calculated proposals defensively", () => {
    const issues = parseQualityIssues([
      { questionId: "q1", code: "AMBIGUOUS", severity: "High", message: "Two answers fit", suggestion: "Say which" },
      { code: "<b>x</b>", severity: "Panic", message: 5 },
      "junk",
    ]);
    expect(issues).toHaveLength(2);
    expect(issues[1]).toMatchObject({ code: "OTHER", severity: "Medium", message: "", questionId: null });
    expect(parseCalculatedProposal({ text: "x", answerKey: { type: "numeric" } })?.answerKey).toBeNull();
    expect(parseCalculatedProposal("nope")).toBeNull();
  });

  it("keeps the lecture quote and Bloom level as plain text", () => {
    const draft = parseImportDraft({
      questions: [
        {
          type: "SingleChoice",
          text: "Q",
          answerSource: "Marked",
          confidence: 0.9,
          sourceQuote: "<script>x</script>Mud keeps the well stable",
          bloomLevel: "Apply",
        },
        { type: "TrueFalse", text: "Q", bloomLevel: "Hacker" },
      ],
    });
    const item = toReviewItem(draft.questions[0]!, 0);
    expect(item.sourceQuote).toBe("Mud keeps the well stable");
    expect(item.bloomLevel).toBe("Apply");
    expect(draft.questions[1]?.bloomLevel).toBeNull();
  });
});

describe("AI flags", () => {
  it("renders no AI button and loads no AI code when the flag is off", async () => {
    const { container, fetchMock } = renderWith(
      <NumericAiSuggest questionId="q1" onApply={() => undefined} />,
      (url) => {
        expect(url).toContain("/features");
        return json({ enabled: ["ExamSessions"] });
      },
    );
    await waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await new Promise((r) => setTimeout(r, 20));
    expect(container.querySelector("button")).toBeNull();
  });

  it("shows the AI button when the flag is on", async () => {
    renderWith(<NumericAiSuggest questionId="q1" onApply={() => undefined} />, () =>
      json({ enabled: ["AiQuestionGeneration"] }),
    );
    expect(await screen.findByRole("button", { name: "Suggest variables with AI" })).toBeInTheDocument();
  });
});
