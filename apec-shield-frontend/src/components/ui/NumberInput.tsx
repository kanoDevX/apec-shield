import { Minus, Plus } from "lucide-react";
import { type ReactNode, useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

import { currentLocaleTag } from "@/lib/i18n";
import { cn } from "@/lib/cn";

import { controlBase, Field } from "./Field";

type Props = {
  label: ReactNode;
  value: number | null;
  onChange: (value: number | null) => void;
  min?: number;
  max?: number;
  step?: number;
  decimals?: number;
  unit?: string;
  hint?: ReactNode;
  error?: string | undefined;
  required?: boolean;
  disabled?: boolean;
  id?: string;
  /** Dense tables: label for screen readers only, no +/- buttons (arrow keys still step). */
  compact?: boolean;
};

/** Parses "3,5" and "3.5" (ru/kk use a comma decimal separator). */
export function parseLocaleNumber(text: string): number | null {
  const normalized = text.replace(/\s/g, "").replace(",", ".");
  if (normalized === "" || normalized === "-") return null;
  if (!/^-?\d*\.?\d*$/.test(normalized)) return Number.NaN;
  return Number(normalized);
}

export function NumberInput({
  label,
  value,
  onChange,
  min,
  max,
  step = 1,
  decimals = 0,
  unit,
  hint,
  error,
  required,
  disabled,
  id,
  compact = false,
}: Props) {
  const { t } = useTranslation();
  const format = (n: number | null) =>
    n === null || n === undefined || Number.isNaN(n)
      ? ""
      : new Intl.NumberFormat(currentLocaleTag(), { maximumFractionDigits: decimals, useGrouping: false }).format(n);
  const [text, setText] = useState(format(value));

  useEffect(() => {
    // Re-sync when the value changes from outside (not while the user types an equal number).
    const parsed = parseLocaleNumber(text);
    if (parsed !== value) setText(format(value));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [value]);

  const clamp = (n: number) => Math.min(max ?? Infinity, Math.max(min ?? -Infinity, n));
  const round = (n: number) => Number(n.toFixed(decimals));

  const commit = (raw: string) => {
    const parsed = parseLocaleNumber(raw);
    if (parsed === null) return onChange(null);
    if (Number.isNaN(parsed)) return;
    onChange(round(parsed));
  };

  const stepBy = (dir: 1 | -1) => {
    const next = round(clamp((value ?? min ?? 0) + dir * step));
    onChange(next);
    setText(format(next));
  };

  const parsedNow = parseLocaleNumber(text);
  const invalidText = parsedNow !== null && Number.isNaN(parsedNow);

  return (
    <Field
      label={label}
      hint={hint}
      error={error}
      required={required ?? false}
      hideLabel={compact}
      {...(id ? { id } : {})}
    >
      {(a11y) => (
        <div className="flex items-stretch">
          {compact ? null : (
            <button
              type="button"
              className="rounded-l-[var(--radius-control)] border border-r-0 border-line-strong px-2.5 text-muted hover:bg-sunken disabled:opacity-55"
              onClick={() => stepBy(-1)}
              disabled={disabled || (min !== undefined && value !== null && value <= min)}
              aria-label={t("actions.decrease")}
              tabIndex={-1}
            >
              <Minus className="size-4" aria-hidden="true" />
            </button>
          )}
          <input
            type="text"
            inputMode={decimals > 0 ? "decimal" : "numeric"}
            role="spinbutton"
            aria-valuemin={min}
            aria-valuemax={max}
            aria-valuenow={value ?? undefined}
            value={text}
            disabled={disabled}
            onChange={(e) => {
              setText(e.target.value);
              commit(e.target.value);
            }}
            onBlur={() => {
              if (value !== null) {
                const c = round(clamp(value));
                if (c !== value) onChange(c);
                setText(format(c));
              }
            }}
            onKeyDown={(e) => {
              if (e.key === "ArrowUp") {
                e.preventDefault();
                stepBy(1);
              } else if (e.key === "ArrowDown") {
                e.preventDefault();
                stepBy(-1);
              }
            }}
            className={cn(
              controlBase,
              "h-10 rounded-none text-right tabular-nums",
              compact && "rounded-[var(--radius-control)] min-w-0",
              compact && unit && "rounded-r-none",
              invalidText && "border-danger",
            )}
            {...a11y}
            aria-invalid={a11y["aria-invalid"] ?? (invalidText || undefined)}
          />
          {unit ? (
            <span className="flex items-center border-y border-line-strong bg-sunken px-2.5 text-sm text-muted">
              {unit}
            </span>
          ) : null}
          {compact ? null : (
            <button
              type="button"
              className="rounded-r-[var(--radius-control)] border border-l-0 border-line-strong px-2.5 text-muted hover:bg-sunken disabled:opacity-55"
              onClick={() => stepBy(1)}
              disabled={disabled || (max !== undefined && value !== null && value >= max)}
              aria-label={t("actions.increase")}
              tabIndex={-1}
            >
              <Plus className="size-4" aria-hidden="true" />
            </button>
          )}
        </div>
      )}
    </Field>
  );
}
