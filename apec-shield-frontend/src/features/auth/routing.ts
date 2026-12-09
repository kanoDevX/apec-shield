import { safeReturnTo } from "@/lib/safe-redirect";

import type { LoginStatus, Role, SessionScope } from "./api";

export const ROLE_HOME: Record<Role, string> = {
  Admin: "/admin",
  Teacher: "/teacher",
  Student: "/student",
};

/** Where a role may go: a `returnTo` outside the role's area is ignored. */
export function homeFor(role: Role, returnTo?: string | null): string {
  const safe = safeReturnTo(returnTo);
  const home = ROLE_HOME[role];
  if (safe && (safe === home || safe.startsWith(`${home}/`) || (role === "Student" && safe.startsWith("/exam/"))))
    return safe;
  return home;
}

/** Next auth step for a login-type response. `null` = fully signed in. */
export function nextStepFor(status: LoginStatus): string | null {
  switch (status) {
    case "MfaRequired":
      return "/mfa";
    case "MfaEnrollmentRequired":
      return "/mfa/enroll";
    case "PasswordChangeRequired":
      return "/change-password";
    default:
      return null;
  }
}

export function pathForScope(scope: SessionScope): string | null {
  if (scope === "PasswordChange") return "/change-password";
  if (scope === "MfaEnroll") return "/mfa/enroll";
  return null;
}

/** Keeps `returnTo` across the auth steps. */
export function withReturnTo(path: string, returnTo: string | null): string {
  const safe = safeReturnTo(returnTo);
  return safe ? `${path}?returnTo=${encodeURIComponent(safe)}` : path;
}
