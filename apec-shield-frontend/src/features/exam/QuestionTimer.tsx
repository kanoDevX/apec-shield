import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";
import { serverNow } from "@/lib/server-clock";

/** Seconds left until `deadline` (ms), never negative. */
export function secondsLeft(deadline: number, now: number): number {
  return Math.max(0, Math.ceil((deadline - now) / 1000));
}

/**
 * Small ring timer for a per-question time limit (ТЗ 10 §6): progress only, red with text from 10 s; no pulsing.
 * `total` is the limit in seconds when known (the ring shows the share left), else the ring is full until 10 s.
 */
export function QuestionTimer({
  deadline,
  total,
  onExpire,
}: {
  deadline: number;
  total?: number | undefined;
  onExpire?: () => void;
}) {
  const { t } = useTranslation("exam");
  const [now, setNow] = useState(serverNow);
  useEffect(() => {
    const id = window.setInterval(() => setNow(serverNow()), 250);
    return () => window.clearInterval(id);
  }, []);
  const left = secondsLeft(deadline, now);
  useEffect(() => {
    if (left === 0) onExpire?.();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- fire once when the time runs out
  }, [left === 0]);

  const urgent = left <= 10;
  const share = total && total > 0 ? Math.min(1, left / total) : 1;
  const r = 15;
  const c = 2 * Math.PI * r;
  const mm = Math.floor(left / 60);
  const ss = String(left % 60).padStart(2, "0");

  return (
    <div
      role="timer"
      aria-label={t("questionTimer.label", { count: left })}
      className={cn(
        "inline-flex items-center gap-2 text-sm font-semibold tabular-nums",
        urgent ? "text-danger" : "text-muted",
      )}
    >
      <svg viewBox="0 0 36 36" className="size-8 -rotate-90" aria-hidden="true">
        <circle cx="18" cy="18" r={r} fill="none" stroke="currentColor" strokeOpacity="0.18" strokeWidth="4" />
        <circle
          cx="18"
          cy="18"
          r={r}
          fill="none"
          stroke="currentColor"
          strokeWidth="4"
          strokeLinecap="round"
          strokeDasharray={c}
          strokeDashoffset={c * (1 - share)}
          className={urgent ? "text-danger" : "text-primary"}
          style={{ transition: "stroke-dashoffset 250ms linear" }}
        />
      </svg>
      <span aria-hidden="true">
        {mm}:{ss}
      </span>
      {urgent ? <span>{left === 0 ? t("questionTimer.over") : t("questionTimer.hurry")}</span> : null}
    </div>
  );
}
