import en from "@/locales/en/admin.json";
import kk from "@/locales/kk/admin.json";
import ru from "@/locales/ru/admin.json";
import { i18n } from "@/lib/i18n";

/**
 * The `admin` namespace ships with the admin chunks only (prompt 08 bundle budget: the login, student and exam
 * paths do not download these texts). Every admin entry module imports this file before its first render.
 */
export const adminResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(adminResources)) {
  if (!i18n.hasResourceBundle(lang, "admin")) i18n.addResourceBundle(lang, "admin", bundle, true, true);
}
