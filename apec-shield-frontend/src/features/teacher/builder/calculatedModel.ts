import type { CalculatedDefinition, CalculatedVariable } from "@/features/bank/api";

import type { AnswerKey } from "../api";

/* Calculated questions (BE11): the answer key edited as a typed definition. Pure helpers, unit-tested. */

export const CALC_FUNCTIONS = [
  "sqrt",
  "abs",
  "ln",
  "log10",
  "exp",
  "sin",
  "cos",
  "tan",
  "asin",
  "acos",
  "atan",
  "min",
  "max",
  "pow",
  "round",
] as const;
export const CALC_CONSTANTS = ["pi", "e"] as const;
export const MAX_VARIABLES = 8;
const NAME = /^[a-zA-Z_][a-zA-Z0-9_]{0,15}$/;
const RESERVED = new Set<string>([...CALC_FUNCTIONS, ...CALC_CONSTANTS].map((n) => n.toLowerCase()));

export const variable = (name: string, min = 1, max = 10, step = 1): CalculatedVariable => ({
  name,
  min,
  max,
  step,
  decimals: 0,
  unit: null,
});

export function defaultDefinition(): CalculatedDefinition {
  return {
    variables: [variable("a"), variable("b")],
    formula: "a + b",
    tolerance: { type: "Absolute", value: 0 },
    answerDecimals: 2,
    unit: null,
    sharedVariableGroup: null,
  };
}

const num = (v: unknown, fallback: number) => (typeof v === "number" && Number.isFinite(v) ? v : fallback);
const str = (v: unknown) => (typeof v === "string" && v.trim() ? v : null);

/** Stored key (loosely typed JSON) → definition; anything missing gets the default. */
export function toDefinition(key: AnswerKey | null): CalculatedDefinition {
  const fallback = defaultDefinition();
  if (!key || key.type !== "calculated") return fallback;
  const k = key as Record<string, unknown>;
  const vars = Array.isArray(k.variables) ? (k.variables as Record<string, unknown>[]) : [];
  const tolerance = (k.tolerance ?? {}) as Record<string, unknown>;
  return {
    variables: vars.map((v) => ({
      name: typeof v.name === "string" ? v.name : "",
      min: num(v.min, 0),
      max: num(v.max, 0),
      step: num(v.step, 1),
      decimals: num(v.decimals, 0),
      unit: str(v.unit),
    })),
    formula: typeof k.formula === "string" ? k.formula : "",
    tolerance: {
      type: tolerance.type === "Relative" ? "Relative" : "Absolute",
      value: num(tolerance.value, 0),
    },
    answerDecimals: num(k.answerDecimals, 2),
    unit: str(k.unit),
    sharedVariableGroup: str(k.sharedVariableGroup),
  };
}

export function toKey(d: CalculatedDefinition): AnswerKey {
  return {
    type: "calculated",
    variables: d.variables.map((v) => ({ ...v, name: v.name.trim(), unit: v.unit?.trim() || null })),
    formula: d.formula.trim(),
    tolerance: d.tolerance,
    answerDecimals: d.answerDecimals,
    unit: d.unit?.trim() || null,
    sharedVariableGroup: d.sharedVariableGroup?.trim() || null,
  };
}

export type VariableProblem = "nameInvalid" | "nameDuplicate" | "range" | "step" | "decimals";

/** Client checks per variable row (the server repeats them and also parses the formula). */
export function variableProblems(vars: readonly CalculatedVariable[]): (VariableProblem | null)[] {
  const seen = new Map<string, number>();
  for (const v of vars) seen.set(v.name.toLowerCase(), (seen.get(v.name.toLowerCase()) ?? 0) + 1);
  return vars.map((v) => {
    if (!NAME.test(v.name) || RESERVED.has(v.name.toLowerCase())) return "nameInvalid";
    if ((seen.get(v.name.toLowerCase()) ?? 0) > 1) return "nameDuplicate";
    if (!(v.step > 0)) return "step";
    if (!(v.max > v.min)) return "range";
    if (!Number.isInteger(v.decimals) || v.decimals < 0 || v.decimals > 6) return "decimals";
    return null;
  });
}

/** Variables whose `{name}` placeholder is missing from the question text. */
export function missingPlaceholders(text: string, vars: readonly CalculatedVariable[]): string[] {
  return vars.map((v) => v.name).filter((name) => name && !text.includes(`{${name}}`));
}

export type FormulaToken = {
  text: string;
  kind: "variable" | "function" | "constant" | "number" | "operator" | "space" | "unknown";
};

/** Splits a formula for highlighting (mirrors the backend tokenizer, but never throws). */
export function tokenizeFormula(formula: string, names: readonly string[]): FormulaToken[] {
  const vars = new Set(names);
  const tokens: FormulaToken[] = [];
  const re = /(\s+)|(\d+\.?\d*(?:[eE][+-]?\d+)?|\.\d+(?:[eE][+-]?\d+)?)|([A-Za-z_][A-Za-z0-9_]*)|([-+*/^(),])|(.)/g;
  for (const m of formula.matchAll(re)) {
    const [text, space, number, ident, op] = m;
    if (space) tokens.push({ text, kind: "space" });
    else if (number) tokens.push({ text, kind: "number" });
    else if (ident) {
      const lower = ident.toLowerCase();
      tokens.push({
        text,
        kind: vars.has(ident)
          ? "variable"
          : (CALC_FUNCTIONS as readonly string[]).includes(lower)
            ? "function"
            : (CALC_CONSTANTS as readonly string[]).includes(lower)
              ? "constant"
              : "unknown",
      });
    } else if (op) tokens.push({ text, kind: "operator" });
    else tokens.push({ text, kind: "unknown" });
  }
  return tokens;
}

/** Inserts `snippet` into `value` at the selection, returning the new value and caret. */
export function insertAt(value: string, snippet: string, start: number, end = start): { value: string; caret: number } {
  const s = Math.max(0, Math.min(start, value.length));
  const e = Math.max(s, Math.min(end, value.length));
  return { value: value.slice(0, s) + snippet + value.slice(e), caret: s + snippet.length };
}

export type CalcTemplateId = "hydrostatic" | "darcy" | "porosity" | "mudWeight";

/** Petroleum templates (ТЗ 09). Texts are localised (`bank:calc.templateText.*`). */
export const CALC_TEMPLATES: Record<CalcTemplateId, CalculatedDefinition> = {
  hydrostatic: {
    variables: [
      { name: "rho", min: 1000, max: 2000, step: 10, decimals: 0, unit: "kg/m³" },
      { name: "h", min: 500, max: 4000, step: 50, decimals: 0, unit: "m" },
    ],
    formula: "rho * 9.81 * h / 1000000",
    tolerance: { type: "Relative", value: 0.01 },
    answerDecimals: 2,
    unit: "MPa",
    sharedVariableGroup: null,
  },
  darcy: {
    variables: [
      { name: "k", min: 50, max: 500, step: 10, decimals: 0, unit: "mD" },
      { name: "A", min: 1, max: 10, step: 0.5, decimals: 1, unit: "m²" },
      { name: "mu", min: 1, max: 5, step: 0.5, decimals: 1, unit: "cP" },
      { name: "dp", min: 5, max: 50, step: 1, decimals: 0, unit: "bar" },
      { name: "L", min: 10, max: 100, step: 5, decimals: 0, unit: "m" },
    ],
    formula: "k * 9.869233e-16 * A * dp * 100000 / (mu * 0.001 * L) * 86400",
    tolerance: { type: "Relative", value: 0.02 },
    answerDecimals: 3,
    unit: "m³/day",
    sharedVariableGroup: null,
  },
  porosity: {
    variables: [
      { name: "vb", min: 50, max: 100, step: 1, decimals: 0, unit: "cm³" },
      { name: "vg", min: 30, max: 45, step: 1, decimals: 0, unit: "cm³" },
    ],
    formula: "(vb - vg) / vb * 100",
    tolerance: { type: "Absolute", value: 0.5 },
    answerDecimals: 1,
    unit: "%",
    sharedVariableGroup: null,
  },
  mudWeight: {
    variables: [
      { name: "p", min: 10, max: 60, step: 1, decimals: 0, unit: "MPa" },
      { name: "h", min: 1000, max: 4000, step: 100, decimals: 0, unit: "m" },
    ],
    formula: "p * 1000000 / (9.81 * h)",
    tolerance: { type: "Absolute", value: 5 },
    answerDecimals: 0,
    unit: "kg/m³",
    sharedVariableGroup: null,
  },
};
