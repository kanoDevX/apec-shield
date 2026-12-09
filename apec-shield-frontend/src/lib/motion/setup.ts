/**
 * Registers the GSAP core helpers once (call `setupMotion()` in `src/main.tsx` before rendering).
 * Heavier plugins (DrawSVG, Flip, ScrollTrigger, SplitText, ScrambleText, ScrollTo) are registered
 * by the module that uses them, so they land only in the chunk that needs them — the exam and
 * login chunks stay small. Registering explicitly keeps bundlers from tree-shaking them away.
 */
import gsap from "gsap";
import { useGSAP } from "@gsap/react";
import { CustomEase } from "gsap/CustomEase";
import { CustomWiggle } from "gsap/CustomWiggle";

import { duration, easeCurves, ease } from "./tokens";

let ready = false;

export function setupMotion(): void {
  if (ready) return;
  gsap.registerPlugin(useGSAP, CustomEase, CustomWiggle);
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
