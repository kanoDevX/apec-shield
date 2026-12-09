import { useCallback, useEffect, useRef, useState } from "react";

import { isApiError } from "@/lib/api";

import type { QuestionAnswer } from "../api";

export const SAVE_DEBOUNCE_MS = 500;
export const RETRY_DELAYS_MS = [1000, 2000, 5000] as const;
export const SAVE_WARNING_MS = 30_000;

/** Codes that mean the attempt no longer accepts answers: stop and let the page check the state. */
const FATAL = new Set([
  "ATTEMPT_NOT_IN_PROGRESS",
  "ATTEMPT_DEADLINE_PASSED",
  "EXAM_SESSION_INVALID",
  "ATTEMPT_NOT_FOUND",
]);

export type SaveStatus = "idle" | "pending" | "saving" | "saved" | "retrying";

type Send = (position: number, answer: QuestionAnswer | null) => Promise<unknown>;

function retryable(error: unknown): boolean {
  if (!isApiError(error)) return true; // network failure
  return error.status >= 500 || error.status === 408 || error.status === 429;
}

/**
 * Auto-save queue (prompt 06 §3): every change is debounced 500 ms, the latest answer per question wins,
 * sends run one at a time and failures retry with back-off until they succeed. `stale` turns on when
 * saving has been failing for more than 30 s.
 */
export function useAnswerOutbox(send: Send, onFatal: (code: string) => void) {
  const pending = useRef(new Map<number, QuestionAnswer | null>());
  const timers = useRef(new Map<number, number>());
  const ready = useRef(new Set<number>());
  const running = useRef(false);
  const failingSince = useRef<number | null>(null);
  const attempt = useRef(0);
  const retryTimer = useRef<number | null>(null);
  const stopped = useRef(false);
  const waiters = useRef<(() => void)[]>([]);
  const sendRef = useRef(send);
  const fatalRef = useRef(onFatal);
  sendRef.current = send;
  fatalRef.current = onFatal;

  const [status, setStatus] = useState<SaveStatus>("idle");
  const [stale, setStale] = useState(false);

  const settle = useCallback(() => {
    if (pending.current.size === 0) {
      const list = waiters.current;
      waiters.current = [];
      for (const resolve of list) resolve();
    }
  }, []);

  const run = useCallback(async () => {
    if (running.current || stopped.current) return;
    running.current = true;
    try {
      while (!stopped.current) {
        const position = [...ready.current][0];
        if (position === undefined) break;
        const answer = pending.current.get(position) ?? null;
        setStatus(failingSince.current ? "retrying" : "saving");
        try {
          await sendRef.current(position, answer);
          // A newer change may have arrived while sending: keep it queued.
          if (pending.current.get(position) === answer) {
            pending.current.delete(position);
            ready.current.delete(position);
          }
          failingSince.current = null;
          attempt.current = 0;
          setStale(false);
        } catch (error) {
          if (isApiError(error) && FATAL.has(error.code)) {
            stopped.current = true;
            fatalRef.current(error.code);
            break;
          }
          if (!retryable(error)) {
            pending.current.delete(position);
            ready.current.delete(position);
            continue;
          }
          failingSince.current ??= Date.now();
          if (Date.now() - failingSince.current > SAVE_WARNING_MS) setStale(true);
          const delay = RETRY_DELAYS_MS[Math.min(attempt.current, RETRY_DELAYS_MS.length - 1)] ?? 5000;
          attempt.current += 1;
          setStatus("retrying");
          retryTimer.current = window.setTimeout(() => {
            retryTimer.current = null;
            void run();
          }, delay);
          return;
        }
      }
      if (!stopped.current) setStatus(pending.current.size ? "pending" : "saved");
      settle();
    } finally {
      running.current = false;
    }
  }, [settle]);

  const queue = useCallback(
    (position: number, answer: QuestionAnswer | null) => {
      if (stopped.current) return;
      pending.current.set(position, answer);
      ready.current.delete(position);
      setStatus((s) => (s === "retrying" ? s : "pending"));
      const existing = timers.current.get(position);
      if (existing) window.clearTimeout(existing);
      timers.current.set(
        position,
        window.setTimeout(() => {
          timers.current.delete(position);
          ready.current.add(position);
          if (retryTimer.current === null) void run();
        }, SAVE_DEBOUNCE_MS),
      );
    },
    [run],
  );

  /** Sends everything now (before navigation-free actions such as submit). Resolves when the queue is empty. */
  const flush = useCallback((): Promise<void> => {
    for (const [position, id] of timers.current) {
      window.clearTimeout(id);
      ready.current.add(position);
    }
    timers.current.clear();
    if (pending.current.size === 0) return Promise.resolve();
    const done = new Promise<void>((resolve) => waiters.current.push(resolve));
    if (retryTimer.current !== null) {
      window.clearTimeout(retryTimer.current);
      retryTimer.current = null;
    }
    void run();
    return done;
  }, [run]);

  const stop = useCallback(() => {
    stopped.current = true;
    for (const id of timers.current.values()) window.clearTimeout(id);
    timers.current.clear();
    if (retryTimer.current !== null) window.clearTimeout(retryTimer.current);
    retryTimer.current = null;
    const list = waiters.current;
    waiters.current = [];
    for (const resolve of list) resolve();
  }, []);

  useEffect(() => stop, [stop]);

  const hasPending = useCallback(() => pending.current.size > 0, []);

  return { queue, flush, stop, status, stale, hasPending };
}
