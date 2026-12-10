import en from "@/locales/en/settings.json";
import kk from "@/locales/kk/settings.json";
import ru from "@/locales/ru/settings.json";
import { i18n } from "@/lib/i18n";

/** The `settings` namespace (ТЗ 11: admin settings, privacy admin and consent). */
export const settingsResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(settingsResources)) {
  if (!i18n.hasResourceBundle(lang, "settings")) i18n.addResourceBundle(lang, "settings", bundle, true, true);
}
