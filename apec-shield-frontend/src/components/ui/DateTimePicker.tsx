import type { ReactNode } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";
import { DEFAULT_TIME_ZONE, utcIsoToZonedInput, zonedInputToUtcIso } from "@/lib/time";

import { controlBase, Field } from "./Field";

type Props = {
  label: ReactNode;
  /** UTC ISO 8601 string (what the API stores) or null. */
  value: string | null;
  onChange: (utcIso: string | null) => void;
  /** Zone the user thinks in; the college zone by default. */
  timeZone?: string;
  minUtc?: string;
  maxUtc?: string;
  hint?: ReactNode;
  error?: string | undefined;
  required?: boolean;
  disabled?: boolean;
  id?: string;
  /** `false` when the zone is stated once for several fields. */
  showZone?: boolean;
};

/** Shows and edits a moment in the college time zone; always emits UTC ISO for the API. */
export function DateTimePicker({
  label,
  value,
  onChange,
  timeZone = DEFAULT_TIME_ZONE,
  minUtc,
  maxUtc,
  hint,
  error,
  required,
  disabled,
  id,
  showZone = true,
}: Props) {
  const { t } = useTranslation();
  return (
    <Field
      label={label}
      hint={
        showZone ? (
          <>
            {hint ? <>{hint} · </> : null}
            {t("dateTime.timeZoneHint", { zone: timeZone })}
          </>
        ) : (
          hint
        )
      }
      error={error}
      required={required ?? false}
      {...(id ? { id } : {})}
    >
      {(a11y) => (
        <input
          type="datetime-local"
          value={utcIsoToZonedInput(value, timeZone)}
          min={minUtc ? utcIsoToZonedInput(minUtc, timeZone) : undefined}
          max={maxUtc ? utcIsoToZonedInput(maxUtc, timeZone) : undefined}
          onChange={(e) => onChange(e.target.value ? zonedInputToUtcIso(e.target.value, timeZone) : null)}
          disabled={disabled}
          required={required}
          className={cn(controlBase, "h-10 tabular-nums")}
          {...a11y}
        />
      )}
    </Field>
  );
}
