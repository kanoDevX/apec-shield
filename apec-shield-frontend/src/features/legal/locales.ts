import en from "@/locales/en/legal.json";
import kk from "@/locales/kk/legal.json";
import ru from "@/locales/ru/legal.json";
import { i18n } from "@/lib/i18n";

/** The `legal` namespace (ТЗ 12): public legal pages, privacy self-service, guardian consents. */
export const legalResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(legalResources)) {
  if (!i18n.hasResourceBundle(lang, "legal")) i18n.addResourceBundle(lang, "legal", bundle, true, true);
}
