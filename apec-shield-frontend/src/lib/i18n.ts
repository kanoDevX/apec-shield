import i18n from "i18next";
import { initReactI18next } from "react-i18next";

import enCommon from "@/locales/en/common.json";
import kkCommon from "@/locales/kk/common.json";
import ruCommon from "@/locales/ru/common.json";

import { getStoredLanguage, type Language } from "./preferences";

export const LANGUAGES: readonly Language[] = ["en", "ru", "kk"];

/** BCP 47 tags for Intl (dates, numbers, plurals). */
export const LOCALE_TAGS: Record<Language, string> = { en: "en-GB", ru: "ru-RU", kk: "kk-KZ" };

export const resources = {
  en: { common: enCommon },
  ru: { common: ruCommon },
  kk: { common: kkCommon },
} as const;

export function initI18n(lang: Language = getStoredLanguage() ?? "en") {
  if (i18n.isInitialized) return i18n;
  void i18n.use(initReactI18next).init({
    resources,
    lng: lang,
    fallbackLng: "en",
    supportedLngs: [...LANGUAGES],
    defaultNS: "common",
    ns: ["common"],
    interpolation: { escapeValue: false }, // React escapes
    returnNull: false,
  });
  document.documentElement.lang = lang;
  i18n.on("languageChanged", (next) => {
    document.documentElement.lang = next;
  });
  return i18n;
}

export function currentLocaleTag(): string {
  const lang = (i18n.resolvedLanguage ?? "en") as Language;
  return LOCALE_TAGS[lang] ?? "en-GB";
}

export { i18n };
