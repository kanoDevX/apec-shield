import "@testing-library/jest-dom/vitest";

import { cleanup } from "@testing-library/react";
import { afterEach, expect } from "vitest";
import * as axeMatchers from "vitest-axe/matchers";

import { initI18n, registerLanguage } from "@/lib/i18n";
import en from "@/locales/en/index";
import kk from "@/locales/kk/index";
import ru from "@/locales/ru/index";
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
registerLanguage("en", en);
registerLanguage("ru", ru);
registerLanguage("kk", kk);
// Chunk-registered namespaces (normally loaded with their routes).
await import("@/features/admin/locales");
await import("@/features/teacher/locales");
await import("@/features/ai/locales");
await import("@/features/bank/locales");
await import("@/features/sessions/locales");
await import("@/features/records/locales");
await import("@/features/notifications/locales");
await import("@/features/settings/locales");
await import("@/features/legal/locales");
setupMotion();

afterEach(() => cleanup());
