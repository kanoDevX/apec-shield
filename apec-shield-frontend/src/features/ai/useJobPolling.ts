import { useCallback, useEffect, useRef, useState } from "react";

import { type AiJob, aiApi } from "./api";

export const POLL_START_MS = 2000;
export const POLL_MAX_MS = 10_000;
export const POLL_GIVE_UP_MS = 12 * 60 * 1000;

export type PollState =
  | { kind: "idle" }
  | { kind: "waiting"; job: AiJob | null }
  | { kind: "done"; job: AiJob }
  | { kind: "failed"; job: AiJob }
  | { kind: "timeout" }
  | { kind: "error"; error: unknown };

/** Next delay: 2 s, then ×1.5 up to 10 s. */
export const nextDelay = (current: number) => Math.min(POLL_MAX_MS, Math.round(current * 1.5));

/**
 * Polls `GET /ai/jobs/{id}` until it completes or fails; gives up after 12 minutes (the job keeps running on the
 * server, `retry()` waits again). `stop()` only stops waiting.
 */
export function useJobPolling(jobId: string | null) {
  const [state, setState] = useState<PollState>({ kind: "idle" });
  const [round, setRound] = useState(0);
  const stopped = useRef(false);

  useEffect(() => {
    if (!jobId) return;
    stopped.current = false;
    const controller = new AbortController();
    const started = Date.now();
    let delay = POLL_START_MS;
    let timer: number | undefined;
    setState({ kind: "waiting", job: null });

    const tick = async () => {
      try {
        const job = await aiApi.job(jobId, controller.signal);
        if (stopped.current) return;
        if (job.status === "Completed") return setState({ kind: "done", job });
        if (job.status === "Failed") return setState({ kind: "failed", job });
        setState({ kind: "waiting", job });
      } catch (error) {
        if (controller.signal.aborted) return;
        return setState({ kind: "error", error });
      }
      if (Date.now() - started >= POLL_GIVE_UP_MS) return setState({ kind: "timeout" });
      timer = window.setTimeout(() => void tick(), delay);
      delay = nextDelay(delay);
    };
    void tick();
    return () => {
      controller.abort();
      window.clearTimeout(timer);
    };
  }, [jobId, round]);

  const retry = useCallback(() => setRound((r) => r + 1), []);
  const stop = useCallback(() => {
    stopped.current = true;
    setState({ kind: "idle" });
  }, []);
  return { state, retry, stop };
}
