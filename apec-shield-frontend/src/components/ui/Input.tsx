import type { InputHTMLAttributes, ReactNode, Ref, SelectHTMLAttributes, TextareaHTMLAttributes } from "react";

import { cn } from "@/lib/cn";

import { controlBase, Field } from "./Field";

type Labelled = {
  label: ReactNode;
  hint?: ReactNode;
  error?: string | undefined;
  optional?: boolean;
  hideLabel?: boolean;
  containerClassName?: string;
};

export type InputProps = Omit<InputHTMLAttributes<HTMLInputElement>, "size"> &
  Labelled & { leftIcon?: ReactNode; rightSlot?: ReactNode; ref?: Ref<HTMLInputElement> };

export function Input({
  label,
  hint,
  error,
  optional,
  hideLabel,
  containerClassName,
  leftIcon,
  rightSlot,
  className,
  id,
  required,
  ref,
  ...rest
}: InputProps) {
  return (
    <Field
      label={label}
      hint={hint}
      error={error}
      required={required ?? false}
      optional={optional ?? false}
      hideLabel={hideLabel ?? false}
      className={containerClassName}
      {...(id ? { id } : {})}
    >
      {(a11y) => (
        <div className="relative flex items-center">
          {leftIcon ? (
            <span className="pointer-events-none absolute left-3 text-muted [&>svg]:size-4" aria-hidden="true">
              {leftIcon}
            </span>
          ) : null}
          <input
            ref={ref}
            required={required}
            className={cn(controlBase, "h-10", leftIcon && "pl-9", rightSlot && "pr-10", className)}
            {...a11y}
            {...rest}
          />
          {rightSlot ? <span className="absolute right-1.5 flex items-center">{rightSlot}</span> : null}
        </div>
      )}
    </Field>
  );
}

export type TextareaProps = TextareaHTMLAttributes<HTMLTextAreaElement> & Labelled & { ref?: Ref<HTMLTextAreaElement> };

export function Textarea({
  label,
  hint,
  error,
  optional,
  hideLabel,
  containerClassName,
  className,
  id,
  required,
  rows = 4,
  ref,
  ...rest
}: TextareaProps) {
  return (
    <Field
      label={label}
      hint={hint}
      error={error}
      required={required ?? false}
      optional={optional ?? false}
      hideLabel={hideLabel ?? false}
      className={containerClassName}
      {...(id ? { id } : {})}
    >
      {(a11y) => (
        <textarea
          ref={ref}
          rows={rows}
          required={required}
          className={cn(controlBase, "min-h-20 py-2 leading-relaxed", className)}
          {...a11y}
          {...rest}
        />
      )}
    </Field>
  );
}

export type SelectOption = { value: string; label: string; disabled?: boolean };

export type SelectProps = Omit<SelectHTMLAttributes<HTMLSelectElement>, "children"> &
  Labelled & { options: readonly SelectOption[]; placeholder?: string; ref?: Ref<HTMLSelectElement> };

/** Native select: best keyboard and screen-reader support, styled with tokens. */
export function Select({
  label,
  hint,
  error,
  optional,
  hideLabel,
  containerClassName,
  className,
  id,
  required,
  options,
  placeholder,
  ref,
  ...rest
}: SelectProps) {
  return (
    <Field
      label={label}
      hint={hint}
      error={error}
      required={required ?? false}
      optional={optional ?? false}
      hideLabel={hideLabel ?? false}
      className={containerClassName}
      {...(id ? { id } : {})}
    >
      {(a11y) => (
        <select
          ref={ref}
          required={required}
          className={cn(
            controlBase,
            "h-10 appearance-none bg-[length:16px] bg-[right_0.75rem_center] bg-no-repeat pr-9",
            "bg-[url(\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%235c6660' stroke-width='2'%3E%3Cpath d='m6 9 6 6 6-6'/%3E%3C/svg%3E\")]",
            className,
          )}
          {...a11y}
          {...rest}
        >
          {placeholder !== undefined ? (
            <option value="" disabled={required}>
              {placeholder}
            </option>
          ) : null}
          {options.map((o) => (
            <option key={o.value} value={o.value} disabled={o.disabled}>
              {o.label}
            </option>
          ))}
        </select>
      )}
    </Field>
  );
}
