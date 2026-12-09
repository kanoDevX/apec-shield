/**
 * APEC Shield logo: the college three-stripe shield (design-factor/reference/README.md, "Логотипы").
 *
 * The paths are a hand tracing of the logo image; replace STRIPES with the official vector when the
 * college provides it (keep the viewBox). Two looks:
 *  - on light backgrounds: solid green stripes;
 *  - on dark backgrounds (`tone="onDark"`): white stripes with a green outline, as in the logo.
 * The drawing animation lives in `AnimatedShieldMark.tsx` (sign-in only), so this file has no GSAP and the
 * student/exam chunks stay free of it (prompt 08 bundle check).
 */
import { type Ref, useId } from "react";

import { cn } from "@/lib/cn";

const VIEWBOX = "400 390 410 420";

const STRIPES = [
  "M418 405H477C477 520 505 600 562 672L517 705C455 625 418 525 418 405Z",
  "M537 405H598C598 480 612 530 637 573L606 625C565 560 537 490 537 405Z",
  "M660 405H790C790 570 720 700 603 790L560 748C665 665 727 560 727 463H660Z",
] as const;

type MarkProps = {
  size?: number;
  tone?: "onLight" | "onDark";
  title?: string | undefined;
  className?: string | undefined;
  ref?: Ref<SVGSVGElement>;
};

export function ShieldMark({ size = 32, tone = "onLight", title, className, ref }: MarkProps) {
  const titleId = useId();
  const onDark = tone === "onDark";

  return (
    <svg
      ref={ref}
      width={size}
      height={size}
      viewBox={VIEWBOX}
      className={cn("shrink-0", className)}
      role={title ? "img" : undefined}
      aria-hidden={title ? undefined : true}
      aria-labelledby={title ? titleId : undefined}
    >
      {title ? <title id={titleId}>{title}</title> : null}
      {STRIPES.map((d) => (
        <path key={`f${d}`} className="stripe-fill" d={d} fill={onDark ? "#ffffff" : "var(--color-brand-600)"} />
      ))}
      {STRIPES.map((d) => (
        <path
          key={`o${d}`}
          className="stripe-outline"
          d={d}
          fill="none"
          stroke={onDark ? "var(--color-brand-600)" : "var(--color-brand-700)"}
          strokeWidth={onDark ? 14 : 4}
          strokeLinejoin="miter"
        />
      ))}
    </svg>
  );
}

type LogoProps = { size?: "sm" | "md" | "lg"; tone?: "onLight" | "onDark"; showText?: boolean };

const SIZES = { sm: 28, md: 36, lg: 56 } as const;

/** Shield + "APEC Shield" wordmark. The wordmark uses Noto Sans like the rest of the UI. */
export function Logo({ size = "md", tone = "onLight", showText = true }: LogoProps) {
  const px = SIZES[size];
  return (
    <span className="inline-flex items-center gap-2.5">
      <ShieldMark size={px} tone={tone} title={showText ? undefined : "APEC Shield"} />
      {showText ? (
        <span
          className={cn(
            "font-bold tracking-tight",
            size === "lg" ? "text-2xl" : size === "md" ? "text-lg" : "text-base",
            tone === "onDark" ? "text-white" : "text-fg",
          )}
        >
          APEC <span className={tone === "onDark" ? "text-brand-300" : "text-primary"}>Shield</span>
        </span>
      ) : null}
    </span>
  );
}
