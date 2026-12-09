/**
 * Swaps a heading's text with a brief scramble when the language changes (kk/ru/en) or when an AI
 * status line updates ("Разбор файла…" → "Проверка ответов…"). Headings and status lines only —
 * never body text, never inside the exam.
 *
 *   const ref = useScrambleSwap<HTMLHeadingElement>(t("dashboard.title"));
 *   <h1 ref={ref}>{t("dashboard.title")}</h1>
 */
import { useRef } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";
import { ScrambleTextPlugin } from "gsap/ScrambleTextPlugin";

import { prefersReducedMotion } from "./setup";

gsap.registerPlugin(ScrambleTextPlugin);
import { duration } from "./tokens";

// Latin + Cyrillic + Kazakh letters so the scramble looks native in all three languages.
const CHARS = "ABCDEFGHKMNPRSTXYZАБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЭЮЯӘҒҚҢӨҰҮҺІ0123456789";

export function useScrambleSwap<T extends HTMLElement>(text: string) {
  const ref = useRef<T>(null);
  const first = useRef(true);

  useGSAP(
    () => {
      const element = ref.current;
      if (!element) return;
      if (first.current || prefersReducedMotion()) {
        first.current = false;
        element.textContent = text;
        return;
      }
      gsap.to(element, {
        duration: Math.min(0.3, duration.mediumMin),
        scrambleText: { text, chars: CHARS, speed: 0.6, revealDelay: 0.05 },
        ease: "none",
      });
    },
    { scope: ref, dependencies: [text] },
  );

  return ref;
}
