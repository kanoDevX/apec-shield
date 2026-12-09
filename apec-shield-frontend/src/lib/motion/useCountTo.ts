/**
 * Counts a number up into a text node without React re-renders (results score, dashboard KPIs).
 * The final value is set immediately for screen readers (`aria-label`), so the animation is visual only.
 *
 *   const ref = useCountTo<HTMLSpanElement>(87.5, { decimals: 1, suffix: " %" });
 *   <span ref={ref} className="tabular-nums" />
 */
import { useRef } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";

import { prefersReducedMotion } from "./setup";
import { duration, ease } from "./tokens";

type Options = { decimals?: number; suffix?: string; locale?: string };

export function useCountTo<T extends HTMLElement>(
  value: number,
  { decimals = 0, suffix = "", locale = "ru-RU" }: Options = {},
) {
  const ref = useRef<T>(null);
  const shown = useRef({ n: 0 });

  useGSAP(
    () => {
      const element = ref.current;
      if (!element) return;
      const format = new Intl.NumberFormat(locale, {
        minimumFractionDigits: decimals,
        maximumFractionDigits: decimals,
      });
      const render = () => {
        element.textContent = format.format(shown.current.n) + suffix;
      };
      element.setAttribute("aria-label", format.format(value) + suffix);
      if (prefersReducedMotion()) {
        shown.current.n = value;
        render();
        return;
      }
      gsap.to(shown.current, {
        n: value,
        duration: duration.slow,
        ease: ease.standard,
        snap: { n: 1 / 10 ** decimals },
        onUpdate: render,
      });
    },
    { scope: ref, dependencies: [value, decimals, suffix, locale] },
  );

  return ref;
}
