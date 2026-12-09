import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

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

/** Debounced copy of a value (search boxes). */
export function useDebounced<T>(value: T, delayMs = 300): T {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const id = window.setTimeout(() => setDebounced(value), delayMs);
    return () => window.clearTimeout(id);
  }, [value, delayMs]);
  return debounced;
}
