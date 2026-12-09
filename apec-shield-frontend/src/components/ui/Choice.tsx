import { type InputHTMLAttributes, type ReactNode, type Ref, useId } from "react";

import { cn } from "@/lib/cn";

type ChoiceProps = Omit<InputHTMLAttributes<HTMLInputElement>, "type"> & {
  label: ReactNode;
  description?: ReactNode;
  ref?: Ref<HTMLInputElement>;
};

const boxBase =
  "peer mt-0.5 size-[18px] shrink-0 cursor-pointer appearance-none border border-line-strong bg-surface " +
  "transition-colors duration-[var(--duration-fast-min)] checked:border-primary checked:bg-primary " +
  "disabled:cursor-not-allowed disabled:opacity-55 aria-[invalid=true]:border-danger";

function ChoiceRow({
  id,
  label,
  description,
  children,
  disabled,
}: {
  id: string;
  label: ReactNode;
  description?: ReactNode;
  children: ReactNode;
  disabled?: boolean | undefined;
}) {
  return (
    <div className={cn("flex items-start gap-2.5", disabled && "opacity-70")}>
      <span className="relative inline-flex">{children}</span>
      <span className="flex flex-col">
        <label htmlFor={id} className="cursor-pointer text-sm text-fg">
          {label}
        </label>
        {description ? (
          <span id={`${id}-desc`} className="text-xs text-muted">
            {description}
          </span>
        ) : null}
      </span>
    </div>
  );
}

export function Checkbox({ label, description, id, className, disabled, ref, ...rest }: ChoiceProps) {
  const auto = useId();
  const controlId = id ?? `c${auto}`;
  return (
    <ChoiceRow id={controlId} label={label} description={description} disabled={disabled}>
      <input
        ref={ref}
        id={controlId}
        type="checkbox"
        disabled={disabled}
        aria-describedby={description ? `${controlId}-desc` : undefined}
        className={cn(boxBase, "rounded-[5px]", className)}
        {...rest}
      />
      <svg
        className="pointer-events-none absolute top-0.5 left-0 size-[18px] text-on-primary opacity-0 peer-checked:opacity-100"
        viewBox="0 0 18 18"
        aria-hidden="true"
      >
        <path
          d="m4.5 9.5 3 3 6-7"
          fill="none"
          stroke="currentColor"
          strokeWidth="2.2"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      </svg>
    </ChoiceRow>
  );
}

export function Radio({ label, description, id, className, disabled, ref, ...rest }: ChoiceProps) {
  const auto = useId();
  const controlId = id ?? `r${auto}`;
  return (
    <ChoiceRow id={controlId} label={label} description={description} disabled={disabled}>
      <input
        ref={ref}
        id={controlId}
        type="radio"
        disabled={disabled}
        aria-describedby={description ? `${controlId}-desc` : undefined}
        className={cn(boxBase, "rounded-full checked:bg-surface checked:border-[5px]", className)}
        {...rest}
      />
    </ChoiceRow>
  );
}

type RadioGroupProps<T extends string> = {
  legend: ReactNode;
  name: string;
  value: T | undefined;
  onChange: (value: T) => void;
  options: readonly { value: T; label: ReactNode; description?: ReactNode; disabled?: boolean }[];
  orientation?: "vertical" | "horizontal";
  error?: string | undefined;
};

/** Native radios inside a fieldset: arrow keys move the selection, as screen readers expect. */
export function RadioGroup<T extends string>({
  legend,
  name,
  value,
  onChange,
  options,
  orientation = "vertical",
  error,
}: RadioGroupProps<T>) {
  const errorId = useId();
  return (
    <fieldset aria-describedby={error ? errorId : undefined} className="flex flex-col gap-2">
      <legend className="mb-1 text-sm font-medium text-fg">{legend}</legend>
      <div className={cn("flex gap-3", orientation === "vertical" ? "flex-col" : "flex-row flex-wrap")}>
        {options.map((o) => (
          <Radio
            key={o.value}
            name={name}
            value={o.value}
            checked={value === o.value}
            onChange={() => onChange(o.value)}
            label={o.label}
            description={o.description}
            disabled={o.disabled}
          />
        ))}
      </div>
      {error ? (
        <p id={errorId} className="text-xs font-medium text-danger">
          {error}
        </p>
      ) : null}
    </fieldset>
  );
}

type SwitchProps = {
  checked: boolean;
  onChange: (checked: boolean) => void;
  label: ReactNode;
  description?: ReactNode;
  disabled?: boolean;
  id?: string;
};

export function Switch({ checked, onChange, label, description, disabled, id }: SwitchProps) {
  const auto = useId();
  const controlId = id ?? `s${auto}`;
  return (
    <div className="flex items-start justify-between gap-4">
      <span className="flex flex-col">
        <label htmlFor={controlId} className="cursor-pointer text-sm text-fg">
          {label}
        </label>
        {description ? (
          <span id={`${controlId}-desc`} className="text-xs text-muted">
            {description}
          </span>
        ) : null}
      </span>
      <button
        id={controlId}
        type="button"
        role="switch"
        aria-checked={checked}
        aria-describedby={description ? `${controlId}-desc` : undefined}
        disabled={disabled}
        onClick={() => onChange(!checked)}
        className={cn(
          "relative inline-flex h-6 w-11 shrink-0 cursor-pointer items-center rounded-full border transition-colors",
          "duration-[var(--duration-fast-min)] disabled:cursor-not-allowed disabled:opacity-55",
          checked ? "border-primary bg-primary" : "border-line-strong bg-sunken",
        )}
      >
        <span
          aria-hidden="true"
          className={cn(
            "inline-block size-[18px] rounded-full bg-white shadow-low transition-transform duration-[var(--duration-fast)] ease-standard",
            checked ? "translate-x-[22px]" : "translate-x-[2px]",
          )}
        />
      </button>
    </div>
  );
}
