/**
 * Cards or rows settle into view in small batches as they scroll in (ScrollTrigger.batch).
 * Used for: AI import draft questions, dashboard cards, quality-review findings, landing sections.
 *
 *   const ref = useRef<HTMLDivElement>(null);
 *   useReveal(ref, "[data-reveal]");
 *   <div ref={ref}>{items.map(i => <Card data-reveal key={i.id} … />)}</div>
 */
import { type RefObject } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";
import { ScrollTrigger } from "gsap/ScrollTrigger";

import { motionConditions } from "./setup";

gsap.registerPlugin(ScrollTrigger);
import { duration, ease, offset, stagger } from "./tokens";

export function useReveal(
  scope: RefObject<HTMLElement | null>,
  selector = "[data-reveal]",
  deps: unknown[] = [],
): void {
  useGSAP(
    () => {
      const mm = gsap.matchMedia();
      mm.add(motionConditions, (context) => {
        const { reduceMotion } = context.conditions as { reduceMotion: boolean };
        const items = gsap.utils.toArray<HTMLElement>(selector);
        if (reduceMotion) {
          gsap.set(items, { autoAlpha: 1, y: 0 });
          return;
        }
        gsap.set(items, { autoAlpha: 0, y: offset.y });
        ScrollTrigger.batch(items, {
          start: "top 92%",
          once: true,
          onEnter: (batch) =>
            gsap.to(batch, {
              autoAlpha: 1,
              y: 0,
              duration: duration.medium,
              ease: ease.entrance,
              stagger: stagger.list,
              overwrite: true,
            }),
        });
      });
      return () => mm.revert();
    },
    { scope, dependencies: deps, revertOnUpdate: true },
  );
}
