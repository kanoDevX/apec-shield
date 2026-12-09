/**
 * A short horizontal shake that says "no" (wrong TOTP code, wrong confirmation word in ConfirmDialog).
 * Uses the `as-shake` CustomWiggle from setup.ts. Under reduced motion it does nothing: the error
 * text and `aria-invalid` carry the message anyway (never motion only).
 *
 *   const { ref, shake } = useShake<HTMLInputElement>();
 *   <input ref={ref} aria-invalid={error} />  …  if (wrong) shake();
 */
import { useRef } from "react";
import gsap from "gsap";
import { useGSAP } from "@gsap/react";

import { prefersReducedMotion } from "./setup";
import { duration } from "./tokens";

export function useShake<T extends HTMLElement>() {
  const ref = useRef<T>(null);
  const { contextSafe } = useGSAP({ scope: ref });

  const shake = contextSafe(() => {
    if (!ref.current || prefersReducedMotion()) return;
    gsap.fromTo(ref.current, { x: 0 }, { x: 6, duration: duration.fastMax, ease: "as-shake", clearProps: "x" });
  });

  return { ref, shake };
}
