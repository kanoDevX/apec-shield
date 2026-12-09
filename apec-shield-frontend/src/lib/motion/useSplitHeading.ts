/**
 * Landing / sign-in heading that rises word by word from masked lines (SplitText 3.13+).
 * `autoSplit` re-splits after Noto Sans finishes loading or the width changes, and the animation
 * returned from `onSplit` is cleaned up and synced on every re-split. `aria: "auto"` keeps the
 * sentence readable for screen readers.
 *
 *   const ref = useRef<HTMLHeadingElement>(null);
 *   useSplitHeading(ref);
 *   <h1 ref={ref}>Тестирование без компромиссов</h1>
 */
import { type RefObject } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";
import { SplitText } from "gsap/SplitText";

import { motionConditions } from "./setup";

gsap.registerPlugin(SplitText);
import { duration, ease, stagger } from "./tokens";

export function useSplitHeading(target: RefObject<HTMLElement | null>): void {
  useGSAP(
    () => {
      const element = target.current;
      if (!element) return;
      const mm = gsap.matchMedia();
      mm.add(motionConditions.motionOk, () => {
        const split = SplitText.create(element, {
          type: "lines, words",
          mask: "lines",
          autoSplit: true,
          aria: "auto",
          onSplit: (self) =>
            gsap.from(self.words, {
              yPercent: 110,
              autoAlpha: 0,
              duration: duration.slowMin,
              ease: ease.entrance,
              stagger: stagger.words,
            }),
        });
        return () => split.revert();
      });
      return () => mm.revert();
    },
    { scope: target },
  );
}
