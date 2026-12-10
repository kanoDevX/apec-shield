import en from "@/locales/en/records.json";
import kk from "@/locales/kk/records.json";
import ru from "@/locales/ru/records.json";
import { i18n } from "@/lib/i18n";

/** The `records` namespace (ТЗ 11: gradebook, documents, appeals, essays, co-teachers). */
export const recordsResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(recordsResources)) {
  if (!i18n.hasResourceBundle(lang, "records")) i18n.addResourceBundle(lang, "records", bundle, true, true);
}
