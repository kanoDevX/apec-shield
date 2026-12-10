import { describe, expect, it } from "vitest";

import backendActions from "@/locales/backend-audit-actions.json";
import backendCodes from "@/locales/backend-error-codes.json";

import { adminResources } from "@/features/admin/locales";
import { aiResources } from "@/features/ai/locales";
import { bankResources } from "@/features/bank/locales";
import { legalResources } from "@/features/legal/locales";
import { notificationsResources } from "@/features/notifications/locales";
import { recordsResources } from "@/features/records/locales";
import { sessionsResources } from "@/features/sessions/locales";
import { settingsResources } from "@/features/settings/locales";
import { teacherResources } from "@/features/teacher/locales";

import en from "@/locales/en/index";
import kk from "@/locales/kk/index";
import ru from "@/locales/ru/index";

import { NAMESPACES } from "./i18n";

const bundled = { en, ru, kk };

const resources = {
  en: {
    ...bundled.en,
    ai: aiResources.en,
    bank: bankResources.en,
    sessions: sessionsResources.en,
    records: recordsResources.en,
    notifications: notificationsResources.en,
    settings: settingsResources.en,
    legal: legalResources.en,
    admin: adminResources.en,
    teacher: teacherResources.en,
  },
  ru: {
    ...bundled.ru,
    ai: aiResources.ru,
    bank: bankResources.ru,
    sessions: sessionsResources.ru,
    records: recordsResources.ru,
    notifications: notificationsResources.ru,
    settings: settingsResources.ru,
    legal: legalResources.ru,
    admin: adminResources.ru,
    teacher: teacherResources.ru,
  },
  kk: {
    ...bundled.kk,
    ai: aiResources.kk,
    bank: bankResources.kk,
    sessions: sessionsResources.kk,
    records: recordsResources.kk,
    notifications: notificationsResources.kk,
    settings: settingsResources.kk,
    legal: legalResources.kk,
    admin: adminResources.kk,
    teacher: teacherResources.kk,
  },
};

import { formatClock, utcIsoToZonedInput, zonedInputToUtcIso } from "./time";

describe("time", () => {
  it("round-trips Almaty local input and UTC", () => {
    // Asia/Almaty is UTC+5 (no DST since 2024).
    expect(zonedInputToUtcIso("2026-12-09T10:00")).toBe("2026-12-09T05:00:00.000Z");
    expect(utcIsoToZonedInput("2026-12-09T05:00:00.000Z")).toBe("2026-12-09T10:00");
    expect(zonedInputToUtcIso("not a date")).toBeNull();
  });

  it("formats clocks", () => {
    expect(formatClock(0)).toBe("0:00");
    expect(formatClock(59_001)).toBe("1:00");
    expect(formatClock(3_725_000)).toBe("1:02:05");
    expect(formatClock(-5)).toBe("0:00");
  });
});

/** Base keys without plural suffixes, so ru's _few/_many don't count as extra. */
function keys(obj: object, prefix = ""): string[] {
  return Object.entries(obj).flatMap(([k, v]) =>
    typeof v === "object" && v !== null
      ? keys(v, `${prefix}${k}.`)
      : [`${prefix}${k.replace(/_(zero|one|two|few|many|other)$/, "")}`],
  );
}

describe("locales", () => {
  it.each([
    ...NAMESPACES,
    "ai" as const,
    "bank" as const,
    "sessions" as const,
    "records" as const,
    "notifications" as const,
    "settings" as const,
  ])("namespace %s has the same keys in en, ru and kk", (ns) => {
    const base = new Set(keys(resources.en[ns]));
    for (const lang of ["ru", "kk"] as const) {
      const other = new Set(keys(resources[lang][ns]));
      const missing = [...base].filter((k) => !other.has(k));
      const extra = [...other].filter((k) => !base.has(k));
      expect({ lang, missing, extra }).toEqual({ lang, missing: [], extra: [] });
    }
  });

  it("every backend error code has a message in en, ru and kk", () => {
    for (const lang of ["en", "ru", "kk"] as const) {
      const codes = resources[lang].errors.codes as Record<string, string>;
      const missing = (backendCodes as string[]).filter((code) => !codes[code]?.trim());
      expect({ lang, missing }).toEqual({ lang, missing: [] });
    }
  });

  it("every audit action has a label in en, ru and kk", () => {
    for (const lang of ["en", "ru", "kk"] as const) {
      const labels = resources[lang].admin.audit.actions as Record<string, string>;
      const missing = (backendActions as string[]).filter((code) => !labels[code]?.trim());
      expect({ lang, missing }).toEqual({ lang, missing: [] });
    }
  });

  it("placeholders match across languages", () => {
    const vars = (text: string) =>
      [...text.matchAll(/\{\{(\w+)\}\}/g)]
        .map((m) => m[1])
        .sort()
        .join(",");
    const flat = (obj: object, prefix = ""): [string, string][] =>
      Object.entries(obj).flatMap(([k, v]) =>
        typeof v === "object" && v !== null
          ? flat(v, `${prefix}${k}.`)
          : [[`${prefix}${k}`, String(v)] as [string, string]],
      );
    for (const ns of NAMESPACES) {
      const en = Object.fromEntries(flat(resources.en[ns]));
      for (const lang of ["ru", "kk"] as const) {
        for (const [key, text] of flat(resources[lang][ns])) {
          const base = en[key.replace(/_(few|many)$/, "_other")];
          if (base !== undefined) expect([ns, key, vars(text)]).toEqual([ns, key, vars(base)]);
        }
      }
    }
  });

  it("Kazakh strings use Kazakh letters", () => {
    // Natural Kazakh (Cyrillic), not transliterated Russian: the specific letters must appear.
    const text = JSON.stringify(resources.kk);
    expect(text.match(/[ӘәҒғҚқҢңӨөҰұҮүҺһІі]/g)?.length ?? 0).toBeGreaterThan(500);
  });
});
