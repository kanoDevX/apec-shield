import { useImperativeHandle, useId, useRef, useState, type ClipboardEvent, type KeyboardEvent, type Ref } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";
import { motionConditions } from "@/lib/motion/setup";
import { duration, ease } from "@/lib/motion/tokens";
import { useShake } from "@/lib/motion/useShake";

export type CodeInputHandle = { shake: () => void; focusFirst: () => void };

const LENGTH = 6;

/**
 * Six one-digit cells for a TOTP code (Noto Sans Mono). Paste fills all cells; the sixth digit
 * calls `onComplete` (auto-submit). Cells fade in one by one on first render; a wrong code →
 * `handle.shake()` then `handle.focusFirst()`.
 */
export function CodeInput({
  value,
  onChange,
  onComplete,
  label,
  error,
  disabled,
  focusOnMount,
  ref,
}: {
  value: string;
  onChange: (value: string) => void;
  onComplete?: (value: string) => void;
  label: string;
  error?: string | undefined;
  disabled?: boolean;
  focusOnMount?: boolean;
  ref?: Ref<CodeInputHandle>;
}) {
  const { t } = useTranslation("auth");
  const id = useId();
  const cells = useRef<(HTMLInputElement | null)[]>([]);
  const { ref: rowRef, shake } = useShake<HTMLDivElement>();
  const split = (text: string) => Array.from({ length: LENGTH }, (_, i) => text[i] ?? "");
  // Positional cells live here, not in `value`: a joined string loses gaps, and handlers must not read
  // a stale prop when two keys arrive before React re-renders (fast typing, autofill).
  const [digits, setDigits] = useState(() => split(value));
  const latest = useRef(digits);
  if (value !== latest.current.join("")) {
    // Changed from outside (cleared after a wrong code): adopt it.
    latest.current = split(value);
    setDigits(latest.current);
  }

  useImperativeHandle(ref, () => ({ shake, focusFirst: () => cells.current[0]?.focus() }), [shake]);

  useGSAP(
    () => {
      const mm = gsap.matchMedia();
      mm.add(motionConditions.motionOk, () => {
        gsap.from("input", {
          // opacity only: a visibility:hidden cell could not take focus (autoFocus, paste)
          opacity: 0,
          y: 6,
          duration: duration.fast,
          ease: ease.entrance,
          stagger: 0.05,
          clearProps: "all",
        });
      });
      return () => mm.revert();
    },
    { scope: rowRef },
  );

  /** Applies new cells; returns true when all six are filled (and reports the code). */
  const commit = (next: string[]): boolean => {
    latest.current = next;
    setDigits(next);
    const joined = next.join("");
    onChange(joined);
    const full = next.every((d) => d !== "");
    if (full) onComplete?.(joined);
    return full;
  };

  /**
   * Writes typed digits starting at `index`. One digit is normal typing; several arrive from an OS
   * one-time-code autofill or a fast insert into one cell, and spread over the following cells.
   */
  const fill = (index: number, typed: string) => {
    const next = latest.current.slice();
    if (!typed) next[index] = "";
    [...typed].slice(0, LENGTH - index).forEach((d, i) => (next[index + i] = d));
    const full = commit(next);
    if (typed && !full) cells.current[Math.min(index + typed.length, LENGTH - 1)]?.focus();
  };

  const onKeyDown = (index: number, event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === "Backspace" && !latest.current[index] && index > 0) {
      event.preventDefault();
      const next = latest.current.slice();
      next[index - 1] = "";
      commit(next);
      cells.current[index - 1]?.focus();
    } else if (event.key === "ArrowLeft" && index > 0) {
      event.preventDefault();
      cells.current[index - 1]?.focus();
    } else if (event.key === "ArrowRight" && index < LENGTH - 1) {
      event.preventDefault();
      cells.current[index + 1]?.focus();
    }
  };

  const onPaste = (event: ClipboardEvent<HTMLInputElement>) => {
    const text = event.clipboardData.getData("text").replace(/\D/g, "");
    if (!text) return;
    event.preventDefault();
    const next = split(text.slice(0, LENGTH));
    commit(next);
    cells.current[Math.min(text.length, LENGTH - 1)]?.focus();
  };

  return (
    <div className="flex flex-col gap-1.5">
      <span id={`${id}-label`} className="text-sm font-medium text-fg">
        {label}
      </span>
      <div
        ref={rowRef}
        role="group"
        aria-labelledby={`${id}-label`}
        aria-describedby={error ? `${id}-error` : undefined}
        className="grid grid-cols-6 gap-2 sm:gap-3"
      >
        {digits.map((digit, index) => (
          <input
            // Cells are positional and never reordered.
            key={index}
            ref={(el) => {
              cells.current[index] = el;
            }}
            value={digit}
            disabled={disabled}
            // eslint-disable-next-line jsx-a11y/no-autofocus -- the code is the only task on this screen
            autoFocus={focusOnMount && index === 0}
            inputMode="numeric"
            pattern="[0-9]*"
            autoComplete={index === 0 ? "one-time-code" : "off"}
            aria-label={t("mfa.digit", { n: index + 1 })}
            aria-invalid={error ? true : undefined}
            onChange={(event) => {
              // The cell held one digit (selected on focus, so normally replaced); drop it if it is
              // still in front of what was typed.
              const raw = event.target.value.replace(/\D/g, "");
              const typed = digit && raw.length > 1 && raw.startsWith(digit) ? raw.slice(1) : raw;
              fill(index, typed);
            }}
            onKeyDown={(event) => onKeyDown(index, event)}
            onPaste={onPaste}
            onFocus={(event) => event.target.select()}
            className={cn(
              "h-14 w-full min-w-0 rounded-[var(--radius-control)] border bg-surface text-center font-mono text-2xl font-semibold text-fg tabular",
              "transition-colors duration-[var(--duration-fast-min)] focus-visible:border-primary",
              error ? "border-danger" : "border-line-strong",
              "disabled:opacity-55",
            )}
          />
        ))}
      </div>
      {error ? (
        <p id={`${id}-error`} role="alert" className="text-sm text-danger">
          {error}
        </p>
      ) : null}
    </div>
  );
}
