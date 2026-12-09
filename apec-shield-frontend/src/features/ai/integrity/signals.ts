import { i18n } from "@/lib/i18n";
import { richTextToPlain } from "@/lib/sanitize";

/** Untyped lookup: keys are built from codes that come from the AI service. */
const t = (key: string, values?: Record<string, unknown>): string =>
  i18n.t(key as never, values as never) as unknown as string;

import type { AttemptQuestionReview, Signal, StudentAnswer } from "../api";

export const SIGNAL_CODES = [
  "FAST_CORRECT_HARD",
  "FAST_ANSWERS_OVERALL",
  "IDLE_THEN_CORRECT",
  "UNIFORM_TIMING",
  "ANSWER_CHANGES_TO_CORRECT",
  "SKIP_PATTERN",
  "VIOLATIONS_PRESENT",
  "BRIEF_FOCUS_LOSSES",
  "NETWORK_CHANGED",
  "SHARED_WRONG_ANSWERS",
  "SYNCHRONIZED_ANSWERS",
  "SIMILAR_ESSAY",
  "PERFECT_SCORE_FAST",
] as const;

const n = (v: unknown) => (typeof v === "number" && Number.isFinite(v) ? v : null);
const seconds = (ms: unknown) => {
  const v = n(ms);
  return v === null ? null : Math.max(0, Math.round(v / 100) / 10);
};
const percent = (rate: unknown) => {
  const v = n(rate);
  return v === null ? null : Math.round(v * 100);
};

/**
 * Plain-language evidence for a signal ("Answered in 4 s — class median 38 s"). The evidence object comes from the
 * AI service, so only known numeric fields are read; anything else is ignored.
 */
export function evidenceText(signal: Signal): string | null {
  const e = signal.evidence ?? {};
  const key = (k: string, values: Record<string, unknown>) =>
    Object.values(values).some((v) => v === null) ? null : t(`ai:evidence.${k}`, values);
  switch (signal.code) {
    case "FAST_CORRECT_HARD":
      return e.cohortMedianMs !== undefined
        ? key("fastCorrectCohort", { count: n(e.count), time: seconds(e.timeMs), median: seconds(e.cohortMedianMs) })
        : key("fastCorrectRead", { count: n(e.count), time: seconds(e.timeMs), read: seconds(e.expectedReadMs) });
    case "FAST_ANSWERS_OVERALL":
      return key("fastOverall", { count: n(e.fastCount), total: n(e.answeredCount), rate: percent(e.fastRate) });
    case "PERFECT_SCORE_FAST": {
      const reference = e.cohortMedianTotalMs ?? e.expectedTotalMs;
      return key("perfectFast", {
        score: percent(e.scoreRate),
        time: minutes(e.totalTimeMs),
        reference: minutes(reference),
      });
    }
    case "IDLE_THEN_CORRECT":
      return key("idleThenCorrect", {
        count: n(e.count),
        longest: seconds(e.longestMs),
        median: seconds(e.cohortMedianMs),
      });
    case "UNIFORM_TIMING":
      return key("uniformTiming", { count: n(e.questions), mean: seconds(e.meanMs) });
    case "ANSWER_CHANGES_TO_CORRECT":
      return key("changesToCorrect", { count: n(e.questions), changes: n(e.changes) });
    case "SKIP_PATTERN":
      return key("skipPattern", { count: n(e.questions) });
    case "VIOLATIONS_PRESENT":
      return key(e.terminated === true ? "violationsTerminated" : "violations", { count: n(e.terminatingCount) });
    case "BRIEF_FOCUS_LOSSES":
      return key("focusLosses", {
        count: n(e.count),
        total: seconds(e.totalDurationMs),
        before: n(e.beforeCorrectAnswer) ?? 0,
      });
    case "NETWORK_CHANGED":
      return key("networkChanged", { count: n(e.count) });
    default:
      return null;
  }
}

function minutes(ms: unknown) {
  const v = n(ms);
  return v === null ? null : Math.max(1, Math.round(v / 60000));
}

export function signalTitle(code: string): string {
  return (SIGNAL_CODES as readonly string[]).includes(code)
    ? t(`ai:signals.${code}.title`)
    : t("ai:signals.unknown", { code });
}

export function signalHelp(code: string): string | null {
  return (SIGNAL_CODES as readonly string[]).includes(code) ? t(`ai:signals.${code}.help`) : null;
}

/** A student's answer as short plain text, for the side-by-side comparison. */
export function answerText(q: AttemptQuestionReview, answer: StudentAnswer | null): string {
  if (!answer) return t("ai:cohort.noAnswer");
  const option = (id: string) => {
    const o = q.options.find((x) => x.id === id);
    return o ? richTextToPlain(o.text) : "?";
  };
  switch (answer.type) {
    case "singleChoice":
      return option(answer.optionId);
    case "multipleChoice":
      return answer.optionIds.map(option).join("; ");
    case "ordering":
      return answer.optionIds.map(option).join(" → ");
    case "trueFalse":
      return answer.value ? t("exam:question.true") : t("exam:question.false");
    case "shortAnswer":
    case "essay":
      return answer.text;
    case "numeric":
      return String(answer.value);
    case "calculated":
      return answer.value;
    case "fillInTheBlanks":
      return Object.entries(answer.blanks)
        .map(([id, v]) => `[${id}] ${v}`)
        .join("; ");
    case "matching": {
      const pairs = q.answerKey?.type === "matching" ? q.answerKey.pairs : [];
      const label = (id: string, side: "left" | "right") => pairs.find((p) => p.id === id)?.[side] ?? id;
      return Object.entries(answer.pairs)
        .map(([l, r]) => `${label(l, "left")} → ${label(r, "right")}`)
        .join("; ");
    }
    default:
      return "";
  }
}

/** Stable comparison key for "same answer" detection. */
export function answerKeyOf(answer: StudentAnswer | null): string | null {
  if (!answer) return null;
  if (answer.type === "shortAnswer" || answer.type === "essay")
    return `${answer.type}:${answer.text.trim().toLowerCase()}`;
  if (answer.type === "multipleChoice") return `mc:${[...answer.optionIds].sort().join(",")}`;
  return JSON.stringify(answer);
}
