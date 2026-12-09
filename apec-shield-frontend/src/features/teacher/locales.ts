import en from "@/locales/en/teacher.json";
import kk from "@/locales/kk/teacher.json";
import ru from "@/locales/ru/teacher.json";
import { i18n } from "@/lib/i18n";

/**
 * The `teacher` namespace ships with the teacher chunks only (prompt 08 bundle budget: the login, student and exam
 * paths do not download these texts). Every teacher entry module imports this file before its first render.
 */
export const teacherResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(teacherResources)) {
  if (!i18n.hasResourceBundle(lang, "teacher")) i18n.addResourceBundle(lang, "teacher", bundle, true, true);
}
