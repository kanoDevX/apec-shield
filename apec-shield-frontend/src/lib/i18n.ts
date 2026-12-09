import i18n from "i18next";
import { initReactI18next } from "react-i18next";

import enAdmin from "@/locales/en/admin.json";
import enAi from "@/locales/en/ai.json";
import enAuth from "@/locales/en/auth.json";
import enCommon from "@/locales/en/common.json";
import enErrors from "@/locales/en/errors.json";
import enExam from "@/locales/en/exam.json";
import enStudent from "@/locales/en/student.json";
import enTeacher from "@/locales/en/teacher.json";
import kkAdmin from "@/locales/kk/admin.json";
import kkAi from "@/locales/kk/ai.json";
import kkAuth from "@/locales/kk/auth.json";
import kkCommon from "@/locales/kk/common.json";
import kkErrors from "@/locales/kk/errors.json";
import kkExam from "@/locales/kk/exam.json";
import kkStudent from "@/locales/kk/student.json";
import kkTeacher from "@/locales/kk/teacher.json";
import ruAdmin from "@/locales/ru/admin.json";
import ruAi from "@/locales/ru/ai.json";
import ruAuth from "@/locales/ru/auth.json";
import ruCommon from "@/locales/ru/common.json";
import ruErrors from "@/locales/ru/errors.json";
import ruExam from "@/locales/ru/exam.json";
import ruStudent from "@/locales/ru/student.json";
import ruTeacher from "@/locales/ru/teacher.json";

import { getStoredLanguage, setStoredLanguage, type Language } from "./preferences";

export const LANGUAGES: readonly Language[] = ["en", "ru", "kk"];
export const NAMESPACES = ["common", "auth", "admin", "teacher", "student", "exam", "errors", "ai"] as const;

/** BCP 47 tags for Intl (dates, numbers, plurals). */
export const LOCALE_TAGS: Record<Language, string> = { en: "en-GB", ru: "ru-RU", kk: "kk-KZ" };

/**
 * All namespaces are bundled: together they are ~60 KB of JSON before gzip, and the exam page
 * must never wait for a translation request on a weak college network.
 */
export const resources = {
  en: {
    common: enCommon,
    auth: enAuth,
    admin: enAdmin,
    teacher: enTeacher,
    student: enStudent,
    exam: enExam,
    errors: enErrors,
    ai: enAi,
  },
  ru: {
    common: ruCommon,
    auth: ruAuth,
    admin: ruAdmin,
    teacher: ruTeacher,
    student: ruStudent,
    exam: ruExam,
    errors: ruErrors,
    ai: ruAi,
  },
  kk: {
    common: kkCommon,
    auth: kkAuth,
    admin: kkAdmin,
    teacher: kkTeacher,
    student: kkStudent,
    exam: kkExam,
    errors: kkErrors,
    ai: kkAi,
  },
} as const;

/** Language source order (prompt 02 §1): profile (applied after login) → stored choice → `en`. */
export function initI18n(lang: Language = getStoredLanguage() ?? "en") {
  if (i18n.isInitialized) return i18n;
  void i18n.use(initReactI18next).init({
    resources,
    lng: lang,
    fallbackLng: "en",
    supportedLngs: [...LANGUAGES],
    defaultNS: "common",
    ns: [...NAMESPACES],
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
  if (currentLanguage() !== lang) await i18n.changeLanguage(lang);
}

export { i18n };
