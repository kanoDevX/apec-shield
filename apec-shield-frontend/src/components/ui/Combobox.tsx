import { Check, Search, X } from "lucide-react";
import { type ReactNode, useEffect, useId, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";

import { controlBase, Field } from "./Field";
import { Spinner } from "./Button";

export type ComboOption = { value: string; label: string; description?: string };

type BaseProps = {
  label: ReactNode;
  /** Async search; called debounced with the typed text. */
  search: (query: string, signal: AbortSignal) => Promise<ComboOption[]>;
  placeholder?: string;
  hint?: ReactNode;
  error?: string | undefined;
  required?: boolean;
  disabled?: boolean;
  minChars?: number;
  debounceMs?: number;
};

type SingleProps = BaseProps & {
  multiple?: false;
  value: ComboOption | null;
  onChange: (value: ComboOption | null) => void;
};
type MultiProps = BaseProps & { multiple: true; value: ComboOption[]; onChange: (value: ComboOption[]) => void };

/** WAI-ARIA combobox with an async listbox (users, groups, students). Single or multi-select. */
export function Combobox(props: SingleProps | MultiProps) {
  const { label, search, placeholder, hint, error, required, disabled, minChars = 1, debounceMs = 250 } = props;
  const { t } = useTranslation();
  const listId = useId();
  const [query, setQuery] = useState("");
  const [open, setOpen] = useState(false);
  const [loading, setLoading] = useState(false);
  const [options, setOptions] = useState<ComboOption[]>([]);
  const [active, setActive] = useState(-1);
  const inputRef = useRef<HTMLInputElement>(null);

  const selected = props.multiple ? props.value : props.value ? [props.value] : [];
  const isSelected = (o: ComboOption) => selected.some((s) => s.value === o.value);

  useEffect(() => {
    if (!open || query.trim().length < minChars) {
      setOptions([]);
      setLoading(false);
      return;
    }
    const controller = new AbortController();
    setLoading(true);
    const timer = window.setTimeout(() => {
      search(query.trim(), controller.signal)
        .then((result) => {
          setOptions(result);
          setActive(result.length ? 0 : -1);
        })
        .catch(() => setOptions([]))
        .finally(() => {
          if (!controller.signal.aborted) setLoading(false);
        });
    }, debounceMs);
    return () => {
      controller.abort();
      window.clearTimeout(timer);
    };
  }, [query, open, minChars, debounceMs, search]);

  const choose = (o: ComboOption) => {
    if (props.multiple) {
      props.onChange(isSelected(o) ? props.value.filter((v) => v.value !== o.value) : [...props.value, o]);
      setQuery("");
      inputRef.current?.focus();
    } else {
      props.onChange(o);
      setQuery("");
      setOpen(false);
    }
  };

  const removeChip = (o: ComboOption) => {
    if (props.multiple) props.onChange(props.value.filter((v) => v.value !== o.value));
    else props.onChange(null);
  };

  const status = loading
    ? t("combobox.searching")
    : query.trim().length < minChars
      ? t("combobox.typeToSearch")
      : options.length === 0
        ? t("combobox.noResults")
        : null;

  return (
    <Field label={label} hint={hint} error={error} required={required ?? false}>
      {(a11y) => (
        <div className="relative">
          {selected.length > 0 ? (
            <ul className="mb-2 flex flex-wrap gap-1.5" aria-label={typeof label === "string" ? label : undefined}>
              {selected.map((o) => (
                <li
                  key={o.value}
                  className="inline-flex items-center gap-1 rounded-full bg-primary-tint py-0.5 pr-1 pl-2.5 text-sm text-fg"
                >
                  {o.label}
                  <button
                    type="button"
                    className="rounded-full p-0.5 text-muted hover:bg-surface hover:text-fg"
                    onClick={() => removeChip(o)}
                    aria-label={`${t("actions.remove")}: ${o.label}`}
                    disabled={disabled}
                  >
                    <X className="size-3.5" aria-hidden="true" />
                  </button>
                </li>
              ))}
            </ul>
          ) : null}
          <div className="relative flex items-center">
            <Search className="pointer-events-none absolute left-3 size-4 text-muted" aria-hidden="true" />
            <input
              ref={inputRef}
              type="text"
              role="combobox"
              aria-expanded={open}
              aria-controls={listId}
              aria-autocomplete="list"
              aria-activedescendant={open && active >= 0 ? `${listId}-${active}` : undefined}
              autoComplete="off"
              value={query}
              placeholder={placeholder}
              disabled={disabled}
              onChange={(e) => {
                setQuery(e.target.value);
                setOpen(true);
              }}
              onFocus={() => setOpen(true)}
              onBlur={() => window.setTimeout(() => setOpen(false), 120)}
              onKeyDown={(e) => {
                if (e.key === "ArrowDown") {
                  e.preventDefault();
                  setOpen(true);
                  setActive((i) => Math.min(options.length - 1, i + 1));
                } else if (e.key === "ArrowUp") {
                  e.preventDefault();
                  setActive((i) => Math.max(0, i - 1));
                } else if (e.key === "Enter" && open && active >= 0 && options[active]) {
                  e.preventDefault();
                  choose(options[active]);
                } else if (e.key === "Escape") {
                  setOpen(false);
                } else if (e.key === "Backspace" && query === "" && selected.length > 0) {
                  const last = selected[selected.length - 1];
                  if (last) removeChip(last);
                }
              }}
              className={cn(controlBase, "h-10 pl-9")}
              {...a11y}
            />
            {loading ? <Spinner className="absolute right-3 text-muted" /> : null}
          </div>
          {open ? (
            <ul
              id={listId}
              role="listbox"
              aria-multiselectable={props.multiple || undefined}
              className="absolute z-30 mt-1 max-h-64 w-full overflow-auto rounded-[var(--radius-control)] border border-line bg-raised p-1 shadow-med"
            >
              {status ? (
                <li className="px-3 py-2 text-sm text-muted" role="presentation">
                  {status}
                </li>
              ) : (
                options.map((o, i) => (
                  // Options are not focusable: keyboard selection goes through the input (aria-activedescendant).
                  // eslint-disable-next-line jsx-a11y/click-events-have-key-events
                  <li
                    key={o.value}
                    id={`${listId}-${i}`}
                    role="option"
                    aria-selected={isSelected(o)}
                    onMouseDown={(e) => e.preventDefault()}
                    onClick={() => choose(o)}
                    onMouseEnter={() => setActive(i)}
                    className={cn(
                      "flex cursor-pointer items-center justify-between gap-3 rounded-lg px-3 py-2 text-sm",
                      i === active && "bg-sunken",
                    )}
                  >
                    <span className="flex flex-col">
                      <span className="text-fg">{o.label}</span>
                      {o.description ? <span className="text-xs text-muted">{o.description}</span> : null}
                    </span>
                    {isSelected(o) ? <Check className="size-4 text-primary" aria-hidden="true" /> : null}
                  </li>
                ))
              )}
            </ul>
          ) : null}
        </div>
      )}
    </Field>
  );
}
