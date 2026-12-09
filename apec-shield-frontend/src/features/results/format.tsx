import "@/features/teacher/locales";
import {
  AppWindow,
  Clipboard,
  Clock3,
  Copy,
  EyeOff,
  Keyboard,
  type LucideIcon,
  Minimize,
  MonitorSmartphone,
  Network,
  RefreshCw,
  ShieldQuestion,
  Unplug,
  Wifi,
  Wrench,
  Zap,
} from "lucide-react";

import { i18n } from "@/lib/i18n";
import { richTextToPlain } from "@/lib/sanitize";

import type { AttemptQuestion } from "./api";

/** Icon per violation type; unknown types get a neutral icon. Meaning is always also given as text. */
export const VIOLATION_ICONS: Record<string, LucideIcon> = {
  TabHidden: EyeOff,
  WindowBlur: AppWindow,
  FullscreenExit: Minimize,
  PageUnload: RefreshCw,
  MultipleSessions: Copy,
  HeartbeatLost: Unplug,
  ExtendedDisplay: MonitorSmartphone,
  BlockedShortcut: Keyboard,
  ClipboardAttempt: Clipboard,
  ClientTampering: Wrench,
  DevToolsSuspected: Wrench,
  BriefFocusLoss: AppWindow,
  NetworkNotAllowed: Network,
  NetworkChanged: Wifi,
  AnswerTooFast: Zap,
  UnservedQuestionAnswer: ShieldQuestion,
  ClockDrift: Clock3,
};

const t = (key: string, values?: Record<string, unknown>): string =>
  i18n.t(key as never, values as never) as unknown as string;

export function violationLabel(type: string): string {
  return /^[A-Za-z]{2,40}$/.test(type) && i18n.exists(`teacher:violations.${type}`)
    ? t(`teacher:violations.${type}`)
    : t("teacher:violations.other", { type });
}

/** `1:05:09` / `12:04` / `0:42`. */
export function formatDuration(totalSeconds: number | null | undefined): string {
  if (totalSeconds === null || totalSeconds === undefined || !Number.isFinite(totalSeconds)) return "—";
  const s = Math.max(0, Math.round(totalSeconds));
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const sec = s % 60;
  const pad = (n: number) => String(n).padStart(2, "0");
  return h ? `${h}:${pad(m)}:${pad(sec)}` : `${m}:${pad(sec)}`;
}

export function formatPercent(value: number | null | undefined, digits = 0): string {
  return value === null || value === undefined ? "—" : `${value.toFixed(digits)}%`;
}

/** The correct answer as plain text for the teacher's answer card. */
export function answerKeyText(q: AttemptQuestion): string {
  const key = q.answerKey;
  const sorted = [...q.options].sort((a, b) => a.orderIndex - b.orderIndex);
  switch (q.type) {
    case "SingleChoice":
    case "MultipleChoice":
      return (
        sorted
          .filter((o) => o.isCorrect)
          .map((o) => richTextToPlain(o.text))
          .join("; ") || "—"
      );
    case "Ordering":
      return sorted.map((o) => richTextToPlain(o.text)).join(" → ");
    default:
      break;
  }
  if (!key) return q.expectedValue !== null && q.expectedValue !== undefined ? String(q.expectedValue) : "—";
  switch (key.type) {
    case "trueFalse":
      return key.value ? t("exam:question.true") : t("exam:question.false");
    case "shortAnswer":
      return key.accepted.join(" / ");
    case "numeric":
      return `${key.value}${key.tolerance ? ` ± ${key.tolerance}` : ""}${key.unit ? ` ${key.unit}` : ""}`;
    case "fillInTheBlanks":
      return key.blanks.map((b) => `[${b.id}] ${b.accepted.join(" / ")}`).join("; ");
    case "matching":
      return key.pairs.map((p) => `${p.left} → ${p.right}`).join("; ");
    case "essay":
      return t("teacher:attempt.manualGrading");
    case "calculated":
      return q.expectedValue !== null && q.expectedValue !== undefined ? String(q.expectedValue) : "—";
    default:
      return "—";
  }
}

/** Colour-blind safe chart colours (CSS variables, so dark mode follows the theme). */
export const CHART = {
  primary: "var(--color-primary)",
  ink: "var(--color-fg)",
  amber: "var(--color-warning)",
  danger: "var(--color-danger)",
  grey: "var(--color-muted)",
  line: "var(--color-line)",
};
