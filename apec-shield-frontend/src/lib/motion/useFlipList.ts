/**
 * Layout changes without jumps (Flip): filters in the question bank, sorting tables of cards,
 * a card expanding into its detail view. Elements need a stable `data-flip-id`.
 *
 *   const { capture } = useFlipList(gridRef, "[data-flip-id]");
 *   const onFilter = (next) => { capture(); setFilter(next); };   // capture BEFORE the state change
 *
 * The flip runs after React commits the new layout (layout effect on `deps`).
 */
import { type RefObject, useLayoutEffect, useRef } from "react";
import gsap from "gsap";
import { Flip } from "gsap/Flip";

import { prefersReducedMotion } from "./setup";

gsap.registerPlugin(Flip);
import { duration, ease, stagger } from "./tokens";

export function useFlipList(scope: RefObject<HTMLElement | null>, selector: string, deps: unknown[]) {
  const state = useRef<Flip.FlipState | null>(null);

  const capture = () => {
    const root = scope.current;
    if (!root || prefersReducedMotion()) return;
    state.current = Flip.getState(root.querySelectorAll(selector));
  };

  useLayoutEffect(() => {
    const root = scope.current;
    const saved = state.current;
    state.current = null;
    if (!root || !saved) return;
    const timeline = Flip.from(saved, {
      targets: root.querySelectorAll(selector),
      duration: duration.medium,
      ease: ease.move,
      absolute: true,
      simple: true,
      stagger: { each: stagger.list / 2 },
      onEnter: (els) =>
        gsap.fromTo(els, { autoAlpha: 0, scale: 0.98 }, { autoAlpha: 1, scale: 1, duration: duration.fast }),
      onLeave: (els) => gsap.to(els, { autoAlpha: 0, scale: 0.98, duration: duration.exit, ease: ease.exit }),
    });
    return () => {
      timeline.kill();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- the caller decides when the layout changed
  }, deps);

  return { capture };
}
