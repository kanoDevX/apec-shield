import { useEffect, useRef } from "react";

import type { ExamRules, ViolationType } from "@/features/student/api";
import { FULLSCREEN_EVENTS, fullscreenElement } from "@/lib/fullscreen";

/**
 * Browser-side detection (prompt 06 §3). The browser only detects and reports; the server decides what a
 * report means. Log-only signals (shortcuts, clipboard, brief focus loss, DevTools) are throttled.
 */

export type GuardReport = { type: ViolationType; durationMs?: number | undefined; details?: string | undefined };

type Options = {
  attemptId: string;
  rules: ExamRules;
  /** Detection runs only while true (switched off before our own submit / exit of fullscreen). */
  active: boolean;
  report: (report: GuardReport) => void;
  tabId: string;
};

const LOG_THROTTLE_MS = 3000;
const DEVTOOLS_GAP_PX = 200;

export const EXAM_CHANNEL = "apec-exam";

/** True for keys the exam blocks. `inEditable`: focus is in an input / textarea (Ctrl+A stays allowed there). */
export function isBlockedShortcut(
  e: Pick<KeyboardEvent, "key" | "ctrlKey" | "metaKey" | "shiftKey" | "altKey">,
  inEditable: boolean,
  blockClipboard: boolean,
): boolean {
  const key = e.key.length === 1 ? e.key.toLowerCase() : e.key;
  if (key === "F12" || key === "PrintScreen") return true;
  const mod = e.ctrlKey || e.metaKey;
  if (!mod) return false;
  if (e.shiftKey && ["i", "j", "c"].includes(key)) return true;
  if (["u", "s", "p", "f"].includes(key)) return true;
  if (blockClipboard && ["c", "v", "x"].includes(key)) return true;
  if (key === "a" && !inEditable) return true;
  return false;
}

export function isEditable(target: EventTarget | null): boolean {
  if (!(target instanceof HTMLElement)) return false;
  return (
    target.isContentEditable ||
    target.tagName === "TEXTAREA" ||
    (target.tagName === "INPUT" &&
      (target as HTMLInputElement).type !== "checkbox" &&
      (target as HTMLInputElement).type !== "radio")
  );
}

export function beaconUrl(attemptId: string): string {
  return `/api/v1/me/attempts/${attemptId}/beacon`;
}

export function useExamGuard({ attemptId, rules, active, report, tabId }: Options): void {
  const activeRef = useRef(active);
  const reportRef = useRef(report);
  useEffect(() => {
    activeRef.current = active;
    reportRef.current = report;
  });

  useEffect(() => {
    const lastLog = new Map<ViolationType, number>();
    const emit = (r: GuardReport, throttle = false) => {
      if (!activeRef.current) return;
      if (throttle) {
        const now = Date.now();
        if (now - (lastLog.get(r.type) ?? 0) < LOG_THROTTLE_MS) return;
        lastLog.set(r.type, now);
      }
      reportRef.current(r);
    };

    // Tab hidden / minimised.
    const onVisibility = () => {
      if (document.visibilityState === "hidden") emit({ type: "TabHidden" });
    };

    // Window lost focus: long → WindowBlur (once, at the tolerance), short → BriefFocusLoss (log).
    let blurStart: number | null = null;
    let blurTimer: number | null = null;
    let blurReported = false;
    const onBlur = () => {
      if (blurStart !== null) return;
      blurStart = Date.now();
      blurReported = false;
      blurTimer = window.setTimeout(() => {
        blurTimer = null;
        if (blurStart === null || document.visibilityState === "hidden") return; // TabHidden already covers it
        blurReported = true;
        emit({ type: "WindowBlur", durationMs: Date.now() - blurStart });
      }, rules.blurToleranceMs);
    };
    const onFocus = () => {
      if (blurStart === null) return;
      const duration = Date.now() - blurStart;
      if (blurTimer !== null) window.clearTimeout(blurTimer);
      blurTimer = null;
      if (!blurReported && document.visibilityState === "visible") {
        emit({ type: duration > rules.blurToleranceMs ? "WindowBlur" : "BriefFocusLoss", durationMs: duration });
      }
      blurStart = null;
    };

    // Left fullscreen (Esc, F11, browser UI).
    const onFullscreen = () => {
      if (rules.requireFullscreen && !fullscreenElement()) emit({ type: "FullscreenExit" });
    };

    // Reload / close / navigate away: fire-and-forget beacon, never a "Leave site?" prompt.
    let beaconSent = false;
    const onPageHide = () => {
      if (!activeRef.current || beaconSent) return;
      beaconSent = true;
      const body = JSON.stringify({ attemptId, clientTimestamp: new Date().toISOString() });
      try {
        navigator.sendBeacon?.(beaconUrl(attemptId), new Blob([body], { type: "text/plain" }));
      } catch {
        // nothing more can be done while the page goes away
      }
    };

    // Second tab of the same attempt.
    let channel: BroadcastChannel | null = null;
    if (typeof BroadcastChannel !== "undefined") {
      channel = new BroadcastChannel(EXAM_CHANNEL);
      channel.onmessage = (event: MessageEvent<{ kind?: string; attemptId?: string; tabId?: string }>) => {
        const msg = event.data;
        if (msg?.attemptId !== attemptId || msg.tabId === tabId) return;
        if (msg.kind === "hello") channel?.postMessage({ kind: "here", attemptId, tabId });
        emit({ type: "MultipleSessions", details: "broadcast" });
      };
      channel.postMessage({ kind: "hello", attemptId, tabId });
    }
    let releaseLock: (() => void) | null = null;
    const locks = (navigator as Navigator & { locks?: LockManager }).locks;
    if (locks?.request) {
      void locks
        .request(`exam-${attemptId}`, { ifAvailable: true }, (lock) => {
          if (!lock) {
            emit({ type: "MultipleSessions", details: "lock" });
            return undefined;
          }
          return new Promise<void>((resolve) => {
            releaseLock = resolve;
          });
        })
        .catch(() => undefined);
    }

    // Extended display appears.
    const scr = window.screen as Screen & { isExtended?: boolean } & Partial<EventTarget>;
    const onScreen = () => {
      if (scr.isExtended) emit({ type: "ExtendedDisplay" });
    };
    scr.addEventListener?.("change", onScreen);

    // Blocked shortcuts.
    const onKey = (e: KeyboardEvent) => {
      if (!activeRef.current) return;
      if (isBlockedShortcut(e, isEditable(e.target), rules.blockClipboard)) {
        e.preventDefault();
        e.stopPropagation();
        emit(
          {
            type: "BlockedShortcut",
            details: `${e.ctrlKey || e.metaKey ? "Mod+" : ""}${e.shiftKey ? "Shift+" : ""}${e.key}`.slice(0, 40),
          },
          true,
        );
      }
    };

    // Clipboard / context menu / drag / selection.
    const onClipboard = (e: Event) => {
      if (!activeRef.current) return;
      if (e.type === "selectstart") {
        if (!isEditable(e.target)) e.preventDefault();
        return;
      }
      if (!rules.blockClipboard && e.type !== "contextmenu" && e.type !== "dragstart") return;
      e.preventDefault();
      emit({ type: "ClipboardAttempt", details: e.type }, true);
    };

    // DevTools heuristic (log only, never decisive).
    let devtoolsOpen = false;
    const onResize = () => {
      const gap = Math.max(window.outerWidth - window.innerWidth, window.outerHeight - window.innerHeight);
      const open = window.outerWidth > 0 && gap > DEVTOOLS_GAP_PX && !fullscreenElement();
      if (open && !devtoolsOpen) emit({ type: "DevToolsSuspected", details: `gap=${gap}` }, true);
      devtoolsOpen = open;
    };

    const clipboardEvents = ["copy", "cut", "paste", "contextmenu", "dragstart", "selectstart"] as const;
    document.addEventListener("visibilitychange", onVisibility);
    window.addEventListener("blur", onBlur);
    window.addEventListener("focus", onFocus);
    for (const name of FULLSCREEN_EVENTS) document.addEventListener(name, onFullscreen);
    window.addEventListener("pagehide", onPageHide);
    window.addEventListener("beforeunload", onPageHide);
    window.addEventListener("keydown", onKey, true);
    for (const name of clipboardEvents) document.addEventListener(name, onClipboard, true);
    window.addEventListener("resize", onResize);

    return () => {
      document.removeEventListener("visibilitychange", onVisibility);
      window.removeEventListener("blur", onBlur);
      window.removeEventListener("focus", onFocus);
      for (const name of FULLSCREEN_EVENTS) document.removeEventListener(name, onFullscreen);
      window.removeEventListener("pagehide", onPageHide);
      window.removeEventListener("beforeunload", onPageHide);
      window.removeEventListener("keydown", onKey, true);
      for (const name of clipboardEvents) document.removeEventListener(name, onClipboard, true);
      window.removeEventListener("resize", onResize);
      scr.removeEventListener?.("change", onScreen);
      if (blurTimer !== null) window.clearTimeout(blurTimer);
      channel?.close();
      (releaseLock as (() => void) | null)?.();
    };
  }, [attemptId, tabId, rules.blurToleranceMs, rules.requireFullscreen, rules.blockClipboard]);
}
