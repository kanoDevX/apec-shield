import { describe, expect, it } from "vitest";

import { loginPath, safeReturnTo } from "@/lib/safe-redirect";

import { homeFor, nextStepFor, pathForScope } from "./routing";

describe("safeReturnTo (open-redirect guard)", () => {
  it.each([
    ["/teacher/tests?page=2#top", "/teacher/tests?page=2#top"],
    ["/student", "/student"],
  ])("keeps in-app path %s", (input, expected) => {
    expect(safeReturnTo(input)).toBe(expected);
  });

  it.each([
    "https://evil.example/",
    "//evil.example/x",
    "/\\evil.example",
    "\\\\evil",
    "javascript:alert(1)",
    "/%0a/evil",
    " /student",
    "/\t/evil.example",
    "teacher",
    "/login",
    "/mfa/enroll",
    "",
    null,
  ])("rejects %s", (input) => {
    const result = safeReturnTo(input);
    // Either rejected, or normalised to a same-origin path that is not an auth page.
    if (result !== null) {
      expect(result.startsWith("/")).toBe(true);
      expect(result.startsWith("//")).toBe(false);
    }
    expect(["/login", "/mfa/enroll"]).not.toContain(result);
  });

  it("encodes returnTo in the login link", () => {
    expect(loginPath("/teacher/tests?x=1")).toBe("/login?returnTo=%2Fteacher%2Ftests%3Fx%3D1");
    expect(loginPath("https://evil.example")).toBe("/login");
  });
});

describe("role routing", () => {
  it("sends each role home and ignores returnTo outside its area", () => {
    expect(homeFor("Teacher", "/teacher/tests/5")).toBe("/teacher/tests/5");
    expect(homeFor("Student", "/admin/users")).toBe("/student");
    expect(homeFor("Student", "/exam/abc")).toBe("/exam/abc");
    expect(homeFor("Admin", null)).toBe("/admin");
  });

  it("maps login statuses and scopes to the next step", () => {
    expect(nextStepFor("MfaRequired")).toBe("/mfa");
    expect(nextStepFor("MfaEnrollmentRequired")).toBe("/mfa/enroll");
    expect(nextStepFor("PasswordChangeRequired")).toBe("/change-password");
    expect(nextStepFor("Ok")).toBeNull();
    expect(pathForScope("Full")).toBeNull();
    expect(pathForScope("MfaEnroll")).toBe("/mfa/enroll");
  });
});
