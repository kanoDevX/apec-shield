import type { PointerEvent, ReactNode } from "react";

import { cn } from "@/lib/cn";

/**
 * Card with a very faint brand-tinted light that follows the pointer (React Bits "Spotlight Card", calm
 * version). The position is written as CSS variables through the CSSOM, so it works under a strict CSP.
 * Touch and keyboard users simply see the normal card.
 */
export function SpotlightCard({ children, className }: { children: ReactNode; className?: string | undefined }) {
  const onMove = (e: PointerEvent<HTMLDivElement>) => {
    if (e.pointerType !== "mouse") return;
    const rect = e.currentTarget.getBoundingClientRect();
    e.currentTarget.style.setProperty("--spot-x", `${e.clientX - rect.left}px`);
    e.currentTarget.style.setProperty("--spot-y", `${e.clientY - rect.top}px`);
  };
  return (
    <div
      onPointerMove={onMove}
      className={cn(
        "card group relative overflow-hidden transition-[border-color,box-shadow] duration-[var(--duration-fast)] hover:border-line-strong hover:shadow-med",
        "before:pointer-events-none before:absolute before:inset-0 before:opacity-0 before:transition-opacity before:duration-[var(--duration-medium)] hover:before:opacity-100",
        "before:bg-[radial-gradient(260px_circle_at_var(--spot-x,50%)_var(--spot-y,0%),color-mix(in_srgb,var(--color-primary)_7%,transparent),transparent_70%)]",
        className,
      )}
    >
      {children}
    </div>
  );
}
