/**
 * Result ring: the arc draws up to the student's percentage (DrawSVG), the number counts up.
 * Colour follows the pass mark but the meaning is always also in text (WCAG: never colour only).
 */
import { useRef } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";

import { prefersReducedMotion } from "./setup";
import { duration, ease } from "./tokens";
import { useCountTo } from "./useCountTo";

type Props = { percent: number; passed: boolean; label: string; size?: number };

export function ScoreRing({ percent, passed, label, size = 160 }: Props) {
  const root = useRef<SVGSVGElement>(null);
  const number = useCountTo<HTMLSpanElement>(percent, { decimals: 0, suffix: "%" });
  const clamped = Math.max(0, Math.min(100, percent));

  useGSAP(
    () => {
      const arc = `0% ${clamped}%`;
      if (prefersReducedMotion()) {
        gsap.set(".ring-arc", { drawSVG: arc });
        return;
      }
      gsap.fromTo(".ring-arc", { drawSVG: "0% 0%" }, { drawSVG: arc, duration: duration.slow, ease: ease.standard });
    },
    { scope: root, dependencies: [clamped] },
  );

  return (
    <figure className="relative inline-grid place-items-center" style={{ width: size, height: size }}>
      <svg ref={root} viewBox="0 0 100 100" width={size} height={size} aria-hidden="true" className="-rotate-90">
        <circle cx="50" cy="50" r="44" fill="none" stroke="var(--color-slate-200)" strokeWidth="8" />
        <circle
          className="ring-arc"
          cx="50"
          cy="50"
          r="44"
          fill="none"
          stroke={passed ? "var(--color-petro-500)" : "var(--color-amber-500)"}
          strokeWidth="8"
          strokeLinecap="round"
        />
      </svg>
      <figcaption className="absolute text-center">
        <span ref={number} className="block text-3xl font-bold tabular-nums" />
        <span className="text-sm text-slate-600">{label}</span>
      </figcaption>
    </figure>
  );
}
