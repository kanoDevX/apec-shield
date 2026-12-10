import { describe, expect, it } from "vitest";

import { notificationLink } from "@/features/notifications/api";
import { isBin, isCidr, missingCollegeDetails, parseCidrs, type Setting } from "@/features/settings/api";
import { KZ_BANDS } from "@/features/settings/SettingsPage";

import { appealDaysLeft, bandFor, bandRanges, validateBands, weightSum } from "./api";
import { documentsFor } from "./DocumentsMenu";
import { stepQueue } from "./EssayQueuePage";

describe("gradebook helpers", () => {
  it("sums weights without floating-point noise", () => {
    expect(weightSum([{ weight: 33.33 }, { weight: 33.33 }, { weight: 33.34 }])).toBe(100);
    expect(weightSum([])).toBe(0);
  });

  it("finds the band a percentage falls in", () => {
    expect(bandFor(KZ_BANDS, 100)?.letter).toBe("A");
    expect(bandFor(KZ_BANDS, 94.99)?.letter).toBe("A-");
    expect(bandFor(KZ_BANDS, 50)?.letter).toBe("D");
    expect(bandFor(KZ_BANDS, 0)?.letter).toBe("F");
    expect(bandFor([], 80)).toBeNull();
  });

  it("accepts the Kazakhstan scale and reports broken ones", () => {
    expect(validateBands(KZ_BANDS)).toEqual([]);
    const problems = validateBands([
      { minPercent: 50, letter: "A", gpa: 1, traditional: 5 },
      { minPercent: 50, letter: "", gpa: 4, traditional: 2 },
    ]).map((p) => p.problem);
    expect(problems).toEqual(expect.arrayContaining(["noZero", "duplicate", "letter"]));
    expect(validateBands([{ minPercent: 0, letter: "F", gpa: 0, traditional: 2 }]).map((p) => p.problem)).toContain(
      "count",
    );
    expect(
      validateBands([
        { minPercent: 0, letter: "F", gpa: 2, traditional: 2 },
        { minPercent: 50, letter: "A", gpa: 1, traditional: 5 },
      ]).map((p) => p.problem),
    ).toContain("order");
  });

  it("gives each band its upper bound", () => {
    const ranges = bandRanges([
      { minPercent: 50, letter: "P", gpa: 1, traditional: 3 },
      { minPercent: 0, letter: "F", gpa: 0, traditional: 2 },
    ]);
    expect(ranges.map((r) => [r.band.letter, r.to])).toEqual([
      ["F", 50],
      ["P", 100],
    ]);
  });

  it("counts appeal days up and never below zero", () => {
    const now = Date.parse("2026-12-10T12:00:00Z");
    expect(appealDaysLeft("2026-12-12T11:00:00Z", now)).toBe(2);
    expect(appealDaysLeft("2026-12-10T12:00:01Z", now)).toBe(1);
    expect(appealDaysLeft("2026-12-01T00:00:00Z", now)).toBe(0);
  });
});

describe("documents", () => {
  it("offers the incident report only for a terminated attempt", () => {
    expect(documentsFor({ kind: "test", testId: "t" })).toEqual(["ExamRecordSheet"]);
    expect(documentsFor({ kind: "test", testId: "t", attemptId: "a", terminated: true })).toEqual([
      "ExamRecordSheet",
      "IncidentReport",
    ]);
    expect(documentsFor({ kind: "student", moduleId: "m", studentId: "s", name: "N" })).toEqual(["StudentResultSheet"]);
  });
});

describe("essay queue", () => {
  it("moves with J and K inside the queue", () => {
    expect(stepQueue(0, 3, "j")).toBe(1);
    expect(stepQueue(2, 3, "J")).toBe(2);
    expect(stepQueue(0, 3, "k")).toBe(0);
    expect(stepQueue(2, 3, "x")).toBe(2);
    expect(stepQueue(0, 0, "j")).toBe(0);
  });
});

describe("settings validation", () => {
  it("checks the BIN", () => {
    expect(isBin("123456789012")).toBe(true);
    expect(isBin(" 123456789012 ")).toBe(true);
    expect(isBin("12345678901")).toBe(false);
    expect(isBin("12345678901a")).toBe(false);
  });

  it("checks CIDRs", () => {
    for (const ok of ["10.0.0.0/8", "192.168.1.15", "0.0.0.0/0", "2001:db8::/32", "::1"]) expect(isCidr(ok)).toBe(true);
    for (const bad of ["256.1.1.1", "10.0.0.0/33", "10.0.0/24", "2001:db8::/129", "1::2::3", "a/b/c", ""])
      expect(isCidr(bad)).toBe(false);
  });

  it("splits a CIDR list and reports the bad entries", () => {
    expect(parseCidrs("10.0.0.0/24, 10.0.0.0/24\nbad 192.168.0.1")).toEqual({
      cidrs: ["10.0.0.0/24", "192.168.0.1"],
      invalid: ["bad"],
    });
  });

  it("lists the missing college details", () => {
    const row = (key: string, value: string): Setting => ({
      key,
      kind: "Text",
      value,
      default: "",
      isDefault: false,
      isPublic: true,
      updatedAt: null,
    });
    expect(missingCollegeDetails([row("College.Name", "APEC"), row("College.Bin", " ")])).toEqual([
      "College.LegalName",
      "College.Address",
      "College.Bin",
      "College.ContactEmail",
    ]);
  });
});

describe("notification links", () => {
  it("leads each role to its own page", () => {
    const graded = { type: "GradesPublished", payload: { moduleId: "m" } };
    expect(notificationLink(graded, "Student")).toBe("/student/grades");
    expect(notificationLink(graded, "Teacher")).toBe("/teacher/modules/m/gradebook");
    const resolved = { type: "AppealResolved", payload: { attemptId: "a" } };
    expect(notificationLink(resolved, "Student")).toBe("/student/attempts/a/result");
    expect(notificationLink({ type: "ViolationAlert", payload: { testId: "t" } }, "Teacher")).toBe(
      "/teacher/tests/t/live",
    );
    expect(notificationLink({ type: "Unknown", payload: {} }, "Admin")).toBeNull();
  });
});
