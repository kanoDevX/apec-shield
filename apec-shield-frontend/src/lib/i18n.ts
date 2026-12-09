import i18n from "i18next";
import { initReactI18next } from "react-i18next";

import { getStoredLanguage, setStoredLanguage, type Language } from "./preferences";

export const LANGUAGES: readonly Language[] = ["en", "ru", "kk"];
export const NAMESPACES = ["common", "auth", "admin", "teacher", "student", "exam", "errors"] as const;
/** Bundled with the entry chunk; `admin`, `teacher` and `ai` are registered by their own chunks (locales.ts). */
export const BUNDLED_NAMESPACES = ["common", "auth", "student", "exam", "errors"] as const;

/** BCP 47 tags for Intl (dates, numbers, plurals). */
export const LOCALE_TAGS: Record<Language, string> = { en: "en-GB", ru: "ru-RU", kk: "kk-KZ" };

/**
 * Core texts (common, auth, student, exam, errors) load per language as a small chunk: only the user's language is
 * fetched at start-up (prompt 08 budget), before the first render, and the test's language is fetched on the pre-exam
 * page, so the exam itself never waits for a translation. `admin`, `teacher` and `ai` are registered by
 * `features/{admin,teacher,ai}/locales.ts` inside their own chunks.
 */
export type CoreBundle = (typeof import("@/locales/en/index"))["default"];

const LOADERS: Record<Language, () => Promise<{ default: CoreBundle }>> = {
  en: () => import("@/locales/en/index"),
  ru: () => import("@/locales/ru/index"),
  kk: () => import("@/locales/kk/index"),
};

export function registerLanguage(lang: Language, bundle: CoreBundle): void {
  for (const [ns, texts] of Object.entries(bundle)) {
    if (!i18n.hasResourceBundle(lang, ns)) i18n.addResourceBundle(lang, ns, texts, true, true);
  }
}

/** Fetches the core texts of a language once (no-op when they are already there). */
export async function ensureLanguage(lang: Language): Promise<void> {
  if (i18n.hasResourceBundle(lang, "common")) return;
  registerLanguage(lang, (await LOADERS[lang]()).default);
}

/** Language source order (prompt 02 §1): profile (applied after login) → stored choice → `en`. */
export function initI18n(lang: Language = getStoredLanguage() ?? "en") {
  if (i18n.isInitialized) return i18n;
  void i18n.use(initReactI18next).init({
    resources: {},
    partialBundledLanguages: true,
    lng: lang,
    fallbackLng: "en",
    supportedLngs: [...LANGUAGES],
    defaultNS: "common",
    ns: [...BUNDLED_NAMESPACES],
    interpolation: { escapeValue: false }, // React escapes
    returnNull: false,
  });
  document.documentElement.lang = lang;
  i18n.on("languageChanged", (next) => {
    document.documentElement.lang = next;
  });
  return i18n;
}

export function currentLanguage(): Language {
  return (i18n.resolvedLanguage ?? "en") as Language;
}

export function currentLocaleTag(): string {
  return LOCALE_TAGS[currentLanguage()] ?? "en-GB";
}

/** Switches the UI language and remembers it on this device. */
export async function setLanguage(lang: Language): Promise<void> {
  setStoredLanguage(lang);
  await ensureLanguage(lang);
  if (currentLanguage() !== lang) await i18n.changeLanguage(lang);
}

export { i18n };
