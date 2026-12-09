/**
 * Registers GSAP plugins once (call `setupMotion()` in `src/main.tsx` before rendering).
 * Registering explicitly keeps bundlers from tree-shaking the plugins away.
 */
import gsap from "gsap";
import { useGSAP } from "@gsap/react";
import { CustomEase } from "gsap/CustomEase";
import { CustomWiggle } from "gsap/CustomWiggle";
import { DrawSVGPlugin } from "gsap/DrawSVGPlugin";
import { Flip } from "gsap/Flip";
import { ScrambleTextPlugin } from "gsap/ScrambleTextPlugin";
import { ScrollToPlugin } from "gsap/ScrollToPlugin";
import { ScrollTrigger } from "gsap/ScrollTrigger";
import { SplitText } from "gsap/SplitText";

import { duration, easeCurves, ease } from "./tokens";

let ready = false;

export function setupMotion(): void {
  if (ready) return;
  gsap.registerPlugin(
    useGSAP,
    CustomEase,
    CustomWiggle,
    DrawSVGPlugin,
    Flip,
    ScrambleTextPlugin,
    ScrollToPlugin,
    ScrollTrigger,
    SplitText,
  );
  CustomEase.create("as-standard", easeCurves.standard);
  CustomEase.create("as-exit", easeCurves.exit);
  CustomWiggle.create("as-shake", { wiggles: 3, type: "easeOut" });
  gsap.defaults({ duration: duration.medium, ease: ease.standard });
  gsap.config({ nullTargetWarn: import.meta.env.DEV });
  ready = true;
}

/** Media conditions every recipe uses with `gsap.matchMedia()`. */
export const motionConditions = {
  motionOk: "(prefers-reduced-motion: no-preference)",
  reduceMotion: "(prefers-reduced-motion: reduce)",
} as const;

export function prefersReducedMotion(): boolean {
  return typeof window !== "undefined" && window.matchMedia(motionConditions.reduceMotion).matches;
}
