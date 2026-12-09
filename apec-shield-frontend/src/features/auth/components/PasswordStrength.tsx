import { Check, Circle } from "lucide-react";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";

import { checkStrength, passwordRules, type StrengthResult } from "../strength";

const BAR_COLOURS = ["bg-danger-solid", "bg-danger-solid", "bg-warning", "bg-primary", "bg-primary"] as const;

/** Strength meter (zxcvbn-ts) + the rules list. Meaning is in text, the bar only repeats it. */
export function PasswordStrength({
  password,
  userName,
  fullName,
  current,
}: {
  password: string;
  userName?: string | undefined;
  fullName?: string | undefined;
  current?: string | undefined;
}) {
  const { t, i18n } = useTranslation("auth");
  const [result, setResult] = useState<StrengthResult | null>(null);

  useEffect(() => {
    if (!password) {
      setResult(null);
      return;
    }
    let cancelled = false;
    const timer = window.setTimeout(() => {
      void checkStrength(password, [userName ?? "", fullName ?? "", "apec", "shield"]).then((next) => {
        if (!cancelled) setResult(next);
      });
    }, 150);
    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [password, userName, fullName, i18n.resolvedLanguage]);

  const rules = passwordRules(password, {
    ...(userName ? { userName } : {}),
    ...(fullName ? { fullName } : {}),
    ...(current !== undefined ? { current } : {}),
  });
  const ruleKeys = (
    current === undefined ? ["length", "classes", "notLogin"] : ["length", "classes", "notLogin", "different"]
  ) as ("length" | "classes" | "notLogin" | "different")[];
  const levels = t("strength.levels", { returnObjects: true }) as string[];
  const score = result?.score ?? 0;

  return (
    <div className="flex flex-col gap-3">
      {password ? (
        <div className="flex flex-col gap-1.5">
          <div className="flex items-center justify-between text-xs">
            <span className="text-muted">{t("strength.label")}</span>
            <span className="font-semibold text-fg" aria-live="polite">
              {result ? levels[score] : "…"}
            </span>
          </div>
          <div className="grid grid-cols-5 gap-1" aria-hidden="true">
            {[0, 1, 2, 3, 4].map((i) => (
              <span
                key={i}
                className={cn(
                  "h-1.5 rounded-full transition-colors duration-[var(--duration-fast)]",
                  result && i <= score ? BAR_COLOURS[score] : "bg-sunken",
                )}
              />
            ))}
          </div>
          {result?.warning ? <p className="text-xs text-warning">{result.warning}</p> : null}
          {result?.suggestions[0] ? <p className="text-xs text-muted">{result.suggestions[0]}</p> : null}
        </div>
      ) : null}
      <div>
        <p className="mb-1 text-xs font-medium text-muted">{t("changePassword.rulesTitle")}</p>
        <ul className="flex flex-col gap-1">
          {ruleKeys.map((key) => {
            const ok = password.length > 0 && rules[key];
            const Icon = ok ? Check : Circle;
            return (
              <li key={key} className={cn("flex items-center gap-2 text-xs", ok ? "text-success" : "text-muted")}>
                <Icon className="size-3.5 shrink-0" aria-hidden="true" />
                <span>{t(`changePassword.rules.${key}`)}</span>
              </li>
            );
          })}
        </ul>
      </div>
    </div>
  );
}
