import { describe, expect, it } from "vitest";

import en from "@/locales/en/common.json";
import kk from "@/locales/kk/common.json";
import ru from "@/locales/ru/common.json";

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
  it("en, ru and kk have the same keys", () => {
    const base = new Set(keys(en));
    for (const [name, locale] of Object.entries({ ru, kk })) {
      const other = new Set(keys(locale));
      const missing = [...base].filter((k) => !other.has(k));
      const extra = [...other].filter((k) => !base.has(k));
      expect({ name, missing, extra }).toEqual({ name, missing: [], extra: [] });
    }
  });

  it("Kazakh strings use Kazakh letters", () => {
    expect(JSON.stringify(kk)).toMatch(/[ӘәҒғҚқҢңӨөҰұҮүҺһІі]/);
  });
});
