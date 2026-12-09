import { Check, Copy } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { IconButton } from "@/components/ui/IconButton";
import { useCurrentUser } from "@/features/auth/guards";
import { currentLocaleTag } from "@/lib/i18n";
import { DEFAULT_TIME_ZONE } from "@/lib/time";

/** Date and time in the college time zone and the interface language. */
export function useFormatDateTime() {
  const me = useCurrentUser();
  const { i18n } = useTranslation();
  const timeZone = me.college.timeZone || DEFAULT_TIME_ZONE;
  // i18n.language is read so the formatter follows a language switch.
  const locale = i18n.language ? currentLocaleTag() : "en-GB";
  const dateTime = new Intl.DateTimeFormat(locale, { timeZone, dateStyle: "medium", timeStyle: "short" });
  const date = new Intl.DateTimeFormat(locale, { timeZone, dateStyle: "medium" });
  const time = new Intl.DateTimeFormat(locale, { timeZone, timeStyle: "short" });
  return {
    dateTime: (iso: string) => dateTime.format(new Date(iso)),
    date: (iso: string) => date.format(new Date(iso)),
    time: (iso: string) => time.format(new Date(iso)),
    timeZone,
  };
}

/** Copy-to-clipboard icon button with a short "copied" state. */
export function CopyButton({ value, label }: { value: string; label: string }) {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);
  const timer = useRef<number | undefined>(undefined);
  useEffect(() => () => window.clearTimeout(timer.current), []);
  return (
    <IconButton
      label={copied ? t("actions.copied") : label}
      icon={copied ? <Check className="size-4" aria-hidden="true" /> : <Copy className="size-4" aria-hidden="true" />}
      onClick={() => {
        void navigator.clipboard.writeText(value).then(() => {
          setCopied(true);
          window.clearTimeout(timer.current);
          timer.current = window.setTimeout(() => setCopied(false), 1500);
        });
      }}
    />
  );
}

/** Debounced copy of a value (search boxes). */
export function useDebounced<T>(value: T, delayMs = 300): T {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const id = window.setTimeout(() => setDebounced(value), delayMs);
    return () => window.clearTimeout(id);
  }, [value, delayMs]);
  return debounced;
}

/** Lowercase Latin login rule shared with the backend (USERNAME_FORMAT). */
export const USERNAME_PATTERN = /^[a-z0-9._-]{3,64}$/;
