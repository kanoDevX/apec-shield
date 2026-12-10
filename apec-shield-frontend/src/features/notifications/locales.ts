import en from "@/locales/en/notifications.json";
import kk from "@/locales/kk/notifications.json";
import ru from "@/locales/ru/notifications.json";
import { i18n } from "@/lib/i18n";

/** The `notifications` namespace (ТЗ 11: notification bell, list and preferences). */
export const notificationsResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(notificationsResources)) {
  if (!i18n.hasResourceBundle(lang, "notifications")) i18n.addResourceBundle(lang, "notifications", bundle, true, true);
}
