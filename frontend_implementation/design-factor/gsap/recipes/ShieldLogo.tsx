/**
 * APEC Shield logo: the shield outline draws itself, then the "AS" monogram fades in (DrawSVG).
 * Used on the splash/sign-in screen only (`animated`); everywhere else render it static.
 */
import { useRef } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";

import { motionConditions } from "./setup";
import { duration, ease } from "./tokens";

type Props = { size?: number; animated?: boolean; title?: string };

export function ShieldLogo({ size = 40, animated = false, title = "APEC Shield" }: Props) {
  const root = useRef<SVGSVGElement>(null);

  useGSAP(
    () => {
      if (!animated) return;
      const mm = gsap.matchMedia();
      mm.add(motionConditions.motionOk, () => {
        gsap
          .timeline()
          .from(".shield-outline", { drawSVG: "0%", duration: duration.slow, ease: ease.move })
          .from(".shield-fill", { autoAlpha: 0, duration: duration.mediumMin }, "-=0.25")
          .from(".shield-mono", { autoAlpha: 0, y: 4, duration: duration.mediumMin, ease: ease.entrance }, "<0.1");
      });
      return () => mm.revert();
    },
    { scope: root, dependencies: [animated] },
  );

  return (
    <svg ref={root} width={size} height={size} viewBox="0 0 48 48" role="img" aria-label={title}>
      <path
        className="shield-fill"
        d="M24 3 6 9v13c0 11.4 7.7 20.4 18 23 10.3-2.6 18-11.6 18-23V9L24 3Z"
        fill="var(--color-brand-900)"
      />
      <path
        className="shield-outline"
        d="M24 3 6 9v13c0 11.4 7.7 20.4 18 23 10.3-2.6 18-11.6 18-23V9L24 3Z"
        fill="none"
        stroke="var(--color-brand-600)"
        strokeWidth={2}
        strokeLinejoin="round"
      />
      <text
        className="shield-mono"
        x="24"
        y="29"
        textAnchor="middle"
        fontSize="14"
        fontWeight={700}
        fill="#fff"
        fontFamily="Noto Sans, sans-serif"
      >
        AS
      </text>
    </svg>
  );
}
