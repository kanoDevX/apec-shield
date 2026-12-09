import { Check } from "lucide-react";
import { type ReactNode, useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";
import { formatClock } from "@/lib/time";

export type StepItem = { label: ReactNode; description?: ReactNode };

/** Step indicator (wizards, AI import). Restyled take on React Bits Stepper with lucide icons. */
export function Stepper({
  steps,
  current,
  className,
}: {
  steps: readonly StepItem[];
  current: number;
  className?: string;
}) {
  const { t } = useTranslation();
  return (
    <ol aria-label={t("stepper.label")} className={cn("flex w-full items-start gap-2", className)}>
      {steps.map((step, i) => {
        const index = i + 1;
        const done = index < current;
        const active = index === current;
        return (
          <li key={i} className="flex min-w-0 flex-1 flex-col gap-2" aria-current={active ? "step" : undefined}>
            <div className="flex items-center gap-2">
              <span
                className={cn(
                  "flex size-7 shrink-0 items-center justify-center rounded-full border text-xs font-semibold tabular-nums",
                  "transition-colors duration-[var(--duration-medium)] ease-standard",
                  done && "border-primary bg-primary text-on-primary",
                  active && "border-primary bg-primary-tint text-primary",
                  !done && !active && "border-line-strong bg-surface text-muted",
                )}
              >
                {done ? <Check className="size-4" aria-hidden="true" /> : index}
              </span>
              {i < steps.length - 1 ? (
                <span className="h-0.5 flex-1 overflow-hidden rounded bg-line" aria-hidden="true">
                  <span
                    className={cn(
                      "block h-full bg-primary transition-[width] duration-[var(--duration-medium)] ease-standard",
                      done ? "w-full" : "w-0",
                    )}
                  />
                </span>
              ) : null}
            </div>
            <div className="flex flex-col pr-2">
              <span className={cn("truncate text-sm", active ? "font-semibold text-fg" : "text-muted")}>
                <span className="sr-only">{t("stepper.step", { current: index, total: steps.length })}: </span>
                {step.label}
                {done ? <span className="sr-only"> — {t("stepper.completed")}</span> : null}
              </span>
              {step.description ? <span className="truncate text-xs text-muted">{step.description}</span> : null}
            </div>
          </li>
        );
      })}
    </ol>
  );
}

export function ProgressBar({
  value,
  max = 100,
  label,
  showValue = false,
  tone = "brand",
  className,
}: {
  value: number;
  max?: number;
  label: string;
  showValue?: boolean;
  tone?: "brand" | "warning" | "danger";
  className?: string;
}) {
  const pct = max > 0 ? Math.min(100, Math.max(0, (value / max) * 100)) : 0;
  return (
    <div className={cn("flex items-center gap-3", className)}>
      <div
        role="progressbar"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={max}
        aria-valuenow={value}
        className="h-2 flex-1 overflow-hidden rounded-full bg-sunken"
      >
        <div
          className={cn(
            "h-full rounded-full transition-[width] duration-[var(--duration-medium)] ease-standard",
            tone === "brand" && "bg-primary",
            tone === "warning" && "bg-warning",
            tone === "danger" && "bg-danger",
          )}
          style={{ width: `${pct}%` }}
        />
      </div>
      {showValue ? <span className="w-10 text-right text-xs text-muted tabular-nums">{Math.round(pct)}%</span> : null}
    </div>
  );
}

type CountdownProps = {
  /** Server deadline (epoch ms). */
  deadline: number;
  /** serverTime − clientTime, from the X-Server-Time header (prompt 02/06). */
  serverOffsetMs?: number;
  onExpire?: () => void;
  className?: string;
  /** Clock to count against (the exam passes the monotonic server clock). Default: `Date.now() + serverOffsetMs`. */
  now?: (() => number) | undefined;
};

/**
 * Display-only countdown synced to the server clock. No per-second animation: digits change,
 * colour turns amber at 5 min and danger at 1 min, always with text. Screen readers hear the
 * remaining minutes at most once per minute (and at 10/5/1 min), never every second.
 */
export function CountdownTimer({ deadline, serverOffsetMs = 0, onExpire, className, now }: CountdownProps) {
  const { t } = useTranslation();
  const clock = now ?? (() => Date.now() + serverOffsetMs);
  const remainingNow = () => deadline - clock();
  const [remaining, setRemaining] = useState(remainingNow);
  const expired = useRef(false);
  const lastAnnounced = useRef<number | null>(null);
  const [announcement, setAnnouncement] = useState("");

  useEffect(() => {
    expired.current = false;
    const tick = () => {
      const r = deadline - (now ? now() : Date.now() + serverOffsetMs);
      setRemaining(r);
      const minutes = Math.ceil(r / 60000);
      if ([10, 5, 1].includes(minutes) && lastAnnounced.current !== minutes && r > 0) {
        lastAnnounced.current = minutes;
        setAnnouncement(t("timer.minutesLeft", { count: minutes }));
      }
      if (r <= 0 && !expired.current) {
        expired.current = true;
        setAnnouncement(t("timer.timeUp"));
        onExpire?.();
      }
    };
    tick();
    const id = window.setInterval(tick, 250);
    return () => window.clearInterval(id);
  }, [deadline, serverOffsetMs, onExpire, t, now]);

  const level = remaining <= 60_000 ? "danger" : remaining <= 5 * 60_000 ? "warning" : "normal";

  return (
    <div className={cn("inline-flex items-center gap-2", className)}>
      <span className="sr-only">{t("timer.remaining")}</span>
      <span
        className={cn(
          "rounded-lg px-2.5 py-1 font-mono text-lg font-semibold tabular-nums transition-colors duration-[var(--duration-medium)]",
          level === "normal" && "bg-sunken text-fg",
          level === "warning" && "bg-warning-tint text-warning",
          level === "danger" && "bg-danger-tint text-danger",
        )}
      >
        {formatClock(remaining)}
      </span>
      <span className="sr-only" aria-live="polite" aria-atomic="true">
        {announcement}
      </span>
    </div>
  );
}
