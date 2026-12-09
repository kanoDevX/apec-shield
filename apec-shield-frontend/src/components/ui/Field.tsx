import { type ReactNode, useId } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";

export type FieldA11y = {
  id: string;
  "aria-invalid": true | undefined;
  "aria-describedby": string | undefined;
  "aria-required": true | undefined;
};

type FieldProps = {
  label: ReactNode;
  hint?: ReactNode;
  error?: string | undefined;
  required?: boolean | undefined;
  optional?: boolean | undefined;
  id?: string | undefined;
  className?: string | undefined;
  hideLabel?: boolean | undefined;
  children: (a11y: FieldA11y) => ReactNode;
};

/** Label + control + hint + error, wired for screen readers (errors linked via aria-describedby). */
export function Field({ label, hint, error, required, optional, id, className, hideLabel, children }: FieldProps) {
  const { t } = useTranslation();
  const auto = useId();
  const controlId = id ?? `f${auto}`;
  const hintId = hint ? `${controlId}-hint` : undefined;
  const errorId = error ? `${controlId}-error` : undefined;
  const describedBy = [errorId, hintId].filter(Boolean).join(" ") || undefined;

  return (
    <div className={cn("flex flex-col gap-1.5", className)}>
      <label htmlFor={controlId} className={cn("text-sm font-medium text-fg", hideLabel && "sr-only")}>
        {label}
        {required ? (
          <span className="text-danger" aria-hidden="true">
            {" *"}
          </span>
        ) : null}
        {optional ? <span className="font-normal text-muted"> ({t("optional")})</span> : null}
      </label>
      {children({
        id: controlId,
        "aria-invalid": error ? true : undefined,
        "aria-describedby": describedBy,
        "aria-required": required ? true : undefined,
      })}
      {hint ? (
        <p id={hintId} className="text-xs text-muted">
          {hint}
        </p>
      ) : null}
      {error ? (
        <p id={errorId} className="text-xs font-medium text-danger">
          {error}
        </p>
      ) : null}
    </div>
  );
}

export const controlBase =
  "w-full rounded-[var(--radius-control)] border border-line-strong bg-surface px-3 text-sm text-fg " +
  "placeholder:text-muted transition-[border-color,box-shadow] duration-[var(--duration-fast-min)] " +
  "hover:border-ink-300 focus-visible:border-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/30 " +
  "disabled:cursor-not-allowed disabled:bg-sunken disabled:text-muted " +
  "aria-[invalid=true]:border-danger aria-[invalid=true]:ring-danger/20";
