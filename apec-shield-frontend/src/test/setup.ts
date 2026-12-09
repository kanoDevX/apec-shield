import "@testing-library/jest-dom/vitest";

import { cleanup } from "@testing-library/react";
import { afterEach, expect } from "vitest";
import * as axeMatchers from "vitest-axe/matchers";

import { initI18n } from "@/lib/i18n";
import { setupMotion } from "@/lib/motion/setup";

expect.extend(axeMatchers);

// jsdom gaps used by the components.
{
  // Always replace: jsdom's own matchMedia matches nothing, which would run every tween.
  window.matchMedia = (query: string) =>
    ({
      matches: query.includes("reduce"), // tests run with reduced motion: no tweens
      media: query,
      onchange: null,
      addEventListener: () => undefined,
      removeEventListener: () => undefined,
      addListener: () => undefined,
      removeListener: () => undefined,
      dispatchEvent: () => false,
    }) as MediaQueryList;
}

if (!HTMLDialogElement.prototype.showModal) {
  HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
    this.setAttribute("open", "");
  };
  HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
    this.removeAttribute("open");
  };
}

initI18n("en");
setupMotion();

afterEach(() => cleanup());
