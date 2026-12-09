import { useCallback, useEffect, useRef } from "react";

import { isApiError } from "@/lib/api";

export type SaveStatus = "idle" | "pending" | "saving" | "saved" | "invalid" | "conflict" | "error";

export const isConflict = (error: unknown) =>
  isApiError(error) &&
  error.status === 409 &&
  (error.code === "CONCURRENCY_CONFLICT" || error.code === "ROW_VERSION_REQUIRED");

type Options<T> = {
  /** `false` while the value is invalid: nothing is sent, the status becomes "invalid". */
  valid: boolean;
  /** `false` (read-only): changes are ignored. */
  enabled: boolean;
  save: (value: T) => Promise<void>;
  onStatus: (status: SaveStatus, error?: unknown) => void;
  delay?: number;
};

/**
 * Debounced autosave (800 ms). Saves never overlap: a change during a save is sent right after it.
 * `flush()` sends a pending change immediately (switching questions, leaving the page).
 */
export function useAutosave<T>(value: T, { valid, enabled, save, onStatus, delay = 800 }: Options<T>) {
  const latest = useRef(value);
  const saveRef = useRef(save);
  const statusRef = useRef(onStatus);
  const timer = useRef<number | undefined>(undefined);
  const inFlight = useRef<Promise<void> | null>(null);
  const dirty = useRef(false);
  const skipFirst = useRef(true);
  const blocked = useRef(false);

  latest.current = value;
  saveRef.current = save;
  statusRef.current = onStatus;

  const run = useCallback(async (): Promise<void> => {
    window.clearTimeout(timer.current);
    timer.current = undefined;
    if (!dirty.current || blocked.current) return;
    if (inFlight.current) {
      await inFlight.current;
      return run();
    }
    dirty.current = false;
    statusRef.current("saving");
    const task = (async () => {
      try {
        await saveRef.current(latest.current);
        statusRef.current(dirty.current ? "pending" : "saved");
      } catch (error) {
        if (isConflict(error)) blocked.current = true; // wait for Reload / Overwrite
        statusRef.current(isConflict(error) ? "conflict" : "error", error);
      }
    })();
    inFlight.current = task;
    await task;
    inFlight.current = null;
    if (dirty.current) await run();
  }, []);

  useEffect(() => {
    if (skipFirst.current) {
      skipFirst.current = false;
      return;
    }
    if (!enabled) return;
    if (!valid) {
      window.clearTimeout(timer.current);
      dirty.current = false;
      statusRef.current("invalid");
      return;
    }
    dirty.current = true;
    statusRef.current("pending");
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => void run(), delay);
  }, [value, valid, enabled, delay, run]);

  // Leaving the editor sends what is pending.
  useEffect(
    () => () => {
      if (timer.current !== undefined) void run();
    },
    [run],
  );

  return {
    flush: run,
    /** After Reload/Overwrite: allow saving again (optionally sending the current value). */
    resume: (sendNow: boolean) => {
      blocked.current = false;
      if (sendNow) {
        dirty.current = true;
        void run();
      }
    },
    /** Forget the pending change (value was replaced from the server). */
    reset: () => {
      window.clearTimeout(timer.current);
      timer.current = undefined;
      dirty.current = false;
      skipFirst.current = true;
    },
  };
}
