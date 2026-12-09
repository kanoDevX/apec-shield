import type { ZxcvbnFactory } from "@zxcvbn-ts/core";

import { i18n } from "@/lib/i18n";

export type StrengthResult = { score: 0 | 1 | 2 | 3 | 4; warning: string | null; suggestions: string[] };

let factory: Promise<{ instance: ZxcvbnFactory; lang: string }> | null = null;

/**
 * zxcvbn-ts with its dictionaries is large, so it loads on demand into its own chunk (only the
 * change-password and setup pages need it). Hints come from the `auth:strength` namespace, so they
 * follow the UI language.
 */
async function load(): Promise<ZxcvbnFactory> {
  const lang = i18n.resolvedLanguage ?? "en";
  if (factory) {
    const current = await factory;
    if (current.lang === lang) return current.instance;
  }
  factory = (async () => {
    const [{ ZxcvbnFactory }, common, en] = await Promise.all([
      import("@zxcvbn-ts/core"),
      import("@zxcvbn-ts/language-common"),
      import("@zxcvbn-ts/language-en"),
    ]);
    const t = (key: string) => i18n.t(key as never) as string;
    const pick = (group: Record<string, string>, prefix: string) =>
      Object.fromEntries(Object.keys(group).map((key) => [key, t(`${prefix}.${key}`)]));
    const translations = {
      warnings: pick(en.translations.warnings, "auth:strength.warnings") as typeof en.translations.warnings,
      suggestions: pick(en.translations.suggestions, "auth:strength.suggestions") as typeof en.translations.suggestions,
      timeEstimation: en.translations.timeEstimation, // never shown
    };
    const instance = new ZxcvbnFactory({
      translations,
      graphs: common.adjacencyGraphs,
      dictionary: { ...common.dictionary, ...en.dictionary },
    });
    return { instance, lang };
  })();
  return (await factory).instance;
}

export async function checkStrength(password: string, userInputs: string[] = []): Promise<StrengthResult> {
  const instance = await load();
  const result = instance.check(password.slice(0, 128), userInputs.filter(Boolean));
  return {
    score: result.score as StrengthResult["score"],
    warning: result.feedback.warning || null,
    suggestions: result.feedback.suggestions,
  };
}

/** Local mirror of the backend rules (`CharacterClassesPasswordValidator`, min length 10). */
export function passwordRules(password: string, context: { userName?: string; fullName?: string; current?: string }) {
  const lower = password.toLowerCase();
  const classes = [/[a-zа-яәғқңөұүһі]/i, /\d/, /[^\p{L}\d]/u].filter((re) => re.test(password)).length;
  const personal = [context.userName, ...(context.fullName?.split(/\s+/) ?? [])]
    .filter((part): part is string => !!part && part.length >= 3)
    .some((part) => lower.includes(part.toLowerCase()));
  return {
    length: password.length >= 10,
    classes: classes >= 2,
    notLogin: !personal,
    different: context.current === undefined ? true : password !== context.current || password === "",
  };
}
