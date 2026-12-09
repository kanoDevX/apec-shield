import "@/features/teacher/locales";
import en from "@/locales/en/ai.json";
import kk from "@/locales/kk/ai.json";
import ru from "@/locales/ru/ai.json";
import { i18n } from "@/lib/i18n";

/**
 * The `ai` namespace ships with the AI chunks only (ТЗ 05: nothing AI-related in the student bundles).
 * Every AI entry module imports this file, which registers the texts before the first render.
 */
export const aiResources = { en, ru, kk } as const;

for (const [lang, bundle] of Object.entries(aiResources)) {
  if (!i18n.hasResourceBundle(lang, "ai")) i18n.addResourceBundle(lang, "ai", bundle, true, true);
}
