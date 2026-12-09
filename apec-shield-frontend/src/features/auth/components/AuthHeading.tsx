import { useRef } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";
import { SplitText } from "gsap/SplitText";

import { useScrambleSwap } from "@/lib/motion/useScrambleSwap";
import { motionConditions } from "@/lib/motion/setup";
import { duration, ease, stagger } from "@/lib/motion/tokens";

gsap.registerPlugin(SplitText);

/**
 * Auth page heading. Language switches swap the text with a short scramble (≤ 300 ms, instant under
 * reduced motion). With `intro`, the words also rise once on first render (login only — one
 * expressive effect per screen); the split is reverted right after so the scramble works on plain
 * text and re-splits never bring back the old language.
 */
export function AuthHeading({ text, intro = false }: { text: string; intro?: boolean }) {
  const ref = useScrambleSwap<HTMLHeadingElement>(text);
  const played = useRef(false);

  useGSAP(
    () => {
      const element = ref.current;
      if (!intro || played.current || !element) return;
      played.current = true;
      const mm = gsap.matchMedia();
      mm.add(motionConditions.motionOk, () => {
        const split = SplitText.create(element, { type: "lines, words", mask: "lines", aria: "auto" });
        gsap.from(split.words, {
          yPercent: 110,
          autoAlpha: 0,
          duration: duration.slowMin,
          ease: ease.entrance,
          stagger: stagger.words,
          onComplete: () => split.revert(),
        });
        return () => split.revert();
      });
      return () => mm.revert();
    },
    { scope: ref },
  );

  return (
    <h1 ref={ref} className="text-2xl font-bold tracking-tight text-fg">
      {text}
    </h1>
  );
}
