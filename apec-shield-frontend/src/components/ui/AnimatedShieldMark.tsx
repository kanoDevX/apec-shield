import { useGSAP } from "@gsap/react";
import gsap from "gsap";
import { DrawSVGPlugin } from "gsap/DrawSVGPlugin";
import { type ComponentProps, useRef } from "react";

import { motionConditions } from "@/lib/motion/setup";
import { duration, ease } from "@/lib/motion/tokens";

import { ShieldMark } from "./Logo";

gsap.registerPlugin(DrawSVGPlugin);

/** Sign-in screen only: the outlines draw one by one, then the fill appears (skipped with reduced motion). */
export function AnimatedShieldMark(props: Omit<ComponentProps<typeof ShieldMark>, "ref">) {
  const root = useRef<SVGSVGElement>(null);
  useGSAP(
    () => {
      const mm = gsap.matchMedia();
      mm.add(motionConditions.motionOk, () => {
        gsap
          .timeline()
          .from(".stripe-outline", { drawSVG: "0%", duration: duration.slowMin, ease: ease.move, stagger: 0.12 })
          .from(
            ".stripe-fill",
            { autoAlpha: 0, duration: duration.mediumMin, ease: ease.entrance, stagger: 0.06 },
            "-=0.2",
          );
      });
      return () => mm.revert();
    },
    { scope: root },
  );
  return <ShieldMark {...props} ref={root} />;
}
