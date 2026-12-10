import type { ButtonHTMLAttributes, ReactNode, Ref } from "react";

import { cn } from "@/lib/cn";

import { Tooltip } from "./Tooltip";

type Props = Omit<ButtonHTMLAttributes<HTMLButtonElement>, "aria-label" | "children"> & {
  /** Accessible name; also shown as a tooltip. Required: icon-only buttons need a name (#13). */
  label: string;
  icon: ReactNode;
  size?: "sm" | "md";
  variant?: "ghost" | "secondary" | "danger";
  tooltip?: boolean;
  tooltipSide?: "top" | "bottom";
  ref?: Ref<HTMLButtonElement>;
};

export function IconButton({
  label,
  icon,
  size = "md",
  variant = "ghost",
  tooltip = true,
  tooltipSide = "top",
  className,
  type = "button",
  ref,
  ...rest
}: Props) {
  const button = (
    <button
      ref={ref}
      type={type}
      aria-label={label}
      className={cn(
        "inline-flex items-center justify-center rounded-[var(--radius-control)] transition-colors",
        "duration-[var(--duration-fast-min)] disabled:cursor-not-allowed disabled:opacity-55",
        size === "sm" ? "size-8" : "size-10",
        variant === "ghost" && "text-muted hover:bg-sunken hover:text-fg",
        variant === "secondary" && "border border-line-strong bg-surface text-fg hover:bg-sunken",
        variant === "danger" && "text-danger hover:bg-danger-tint",
        className,
      )}
      {...rest}
    >
      <span aria-hidden="true" className="inline-flex [&>svg]:size-[18px]">
        {icon}
      </span>
    </button>
  );
  return tooltip ? (
    <Tooltip content={label} side={tooltipSide}>
      {button}
    </Tooltip>
  ) : (
    button
  );
}
