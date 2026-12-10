import "@/features/teacher/locales";
import en from "@/locales/en/bank.json";
import kk from "@/locales/kk/bank.json";
import ru from "@/locales/ru/bank.json";
import { i18n } from "@/lib/i18n";

/** The `bank` namespace ships with the bank and builder chunks only (ТЗ 09). */
export const bankResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(bankResources)) {
  if (!i18n.hasResourceBundle(lang, "bank")) i18n.addResourceBundle(lang, "bank", bundle, true, true);
}
