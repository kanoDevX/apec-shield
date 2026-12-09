import { cloneElement, type ReactElement, type ReactNode, useEffect, useId, useRef, useState } from "react";

import { cn } from "@/lib/cn";

type Props = {
  content: ReactNode;
  children: ReactElement<{ "aria-describedby"?: string | undefined }>;
  side?: "top" | "bottom";
  /**
   * `true`: the tooltip adds information, so it is linked with aria-describedby.
   * `false` (default): it repeats the accessible name (icon buttons) and is hidden from screen readers.
   */
  describe?: boolean;
};

/**
 * Hover/focus tooltip. Appears after a short delay, disappears instantly (attention already moved);
 * Esc hides it.
 */
export function Tooltip({ content, children, side = "top", describe = false }: Props) {
  const [open, setOpen] = useState(false);
  const id = useId();
  const timer = useRef<number | undefined>(undefined);

  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && setOpen(false);
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [open]);

  useEffect(() => () => window.clearTimeout(timer.current), []);

  const show = () => {
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => setOpen(true), 350);
  };
  const hide = () => {
    window.clearTimeout(timer.current);
    setOpen(false);
  };

  return (
    <span
      className="relative inline-flex"
      onPointerEnter={show}
      onPointerLeave={hide}
      onFocus={() => setOpen(true)}
      onBlur={hide}
    >
      {describe ? cloneElement(children, { "aria-describedby": open ? id : undefined }) : children}
      {open ? (
        <span
          id={id}
          role="tooltip"
          aria-hidden={describe ? undefined : true}
          className={cn(
            "pointer-events-none absolute left-1/2 z-50 -translate-x-1/2 rounded-md bg-ink-900 px-2 py-1 text-xs whitespace-nowrap text-white shadow-med",
            "animate-[toast-in_var(--duration-fast)_var(--ease-entrance)] dark:bg-ink-700",
            side === "top" ? "bottom-full mb-1.5" : "top-full mt-1.5",
          )}
        >
          {content}
        </span>
      ) : null}
    </span>
  );
}
