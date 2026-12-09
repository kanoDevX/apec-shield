import { type KeyboardEvent, type ReactNode, useId, useRef } from "react";

import { cn } from "@/lib/cn";

export type TabItem<T extends string> = { value: T; label: ReactNode; count?: number; disabled?: boolean };

type Props<T extends string> = {
  label: string;
  items: readonly TabItem<T>[];
  value: T;
  onChange: (value: T) => void;
  children: (value: T) => ReactNode;
};

/** WAI-ARIA tabs with automatic activation; arrows/Home/End move between tabs. */
export function Tabs<T extends string>({ label, items, value, onChange, children }: Props<T>) {
  const base = useId();
  const refs = useRef(new Map<T, HTMLButtonElement>());
  const enabled = items.filter((i) => !i.disabled);

  const onKeyDown = (e: KeyboardEvent<HTMLButtonElement>) => {
    const index = enabled.findIndex((i) => i.value === value);
    let next: TabItem<T> | undefined;
    if (e.key === "ArrowRight") next = enabled[(index + 1) % enabled.length];
    else if (e.key === "ArrowLeft") next = enabled[(index - 1 + enabled.length) % enabled.length];
    else if (e.key === "Home") next = enabled[0];
    else if (e.key === "End") next = enabled[enabled.length - 1];
    if (!next) return;
    e.preventDefault();
    onChange(next.value);
    refs.current.get(next.value)?.focus();
  };

  return (
    <div className="flex flex-col gap-4">
      <div
        role="tablist"
        aria-label={label}
        className="flex gap-1 overflow-x-auto overflow-y-hidden border-b border-line"
      >
        {items.map((item) => {
          const selected = item.value === value;
          return (
            <button
              key={item.value}
              ref={(el) => {
                if (el) refs.current.set(item.value, el);
                else refs.current.delete(item.value);
              }}
              id={`${base}-tab-${item.value}`}
              type="button"
              role="tab"
              aria-selected={selected}
              aria-controls={`${base}-panel-${item.value}`}
              tabIndex={selected ? 0 : -1}
              disabled={item.disabled}
              onClick={() => onChange(item.value)}
              onKeyDown={onKeyDown}
              className={cn(
                "-mb-px inline-flex items-center gap-2 border-b-2 px-3 py-2.5 text-sm font-medium whitespace-nowrap transition-colors",
                "duration-[var(--duration-fast-min)] disabled:opacity-50",
                selected ? "border-primary text-fg" : "border-transparent text-muted hover:text-fg",
              )}
            >
              {item.label}
              {item.count !== undefined ? (
                <span className="rounded-full bg-sunken px-1.5 text-xs text-muted tabular-nums">{item.count}</span>
              ) : null}
            </button>
          );
        })}
      </div>
      <div
        role="tabpanel"
        id={`${base}-panel-${value}`}
        aria-labelledby={`${base}-tab-${value}`}
        tabIndex={0}
        className="focus-visible:outline-offset-4"
      >
        {children(value)}
      </div>
    </div>
  );
}
