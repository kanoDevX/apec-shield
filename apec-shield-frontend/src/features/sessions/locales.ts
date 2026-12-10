import en from "@/locales/en/sessions.json";
import kk from "@/locales/kk/sessions.json";
import ru from "@/locales/ru/sessions.json";
import { i18n } from "@/lib/i18n";

/** The `sessions` namespace (ТЗ 10): classroom sessions, overrides, accommodations, practice, exam a11y. */
export const sessionsResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(sessionsResources)) {
  if (!i18n.hasResourceBundle(lang, "sessions")) i18n.addResourceBundle(lang, "sessions", bundle, true, true);
}
