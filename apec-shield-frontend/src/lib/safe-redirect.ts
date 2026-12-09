/**
 * `returnTo` must be a relative path inside this app: no scheme, no host, no protocol-relative
 * `//evil`, no backslash tricks, and never back to an auth page (open-redirect guard).
 */
const AUTH_PAGES = ["/login", "/mfa", "/setup", "/change-password", "/mfa/enroll"];

export function safeReturnTo(value: string | null | undefined): string | null {
  if (!value) return null;
  if (value.length > 512) return null;
  if (!value.startsWith("/") || value.startsWith("//") || value.includes("\\")) return null;
  // Control characters and whitespace can be used to smuggle a host past naive checks.
  for (let i = 0; i < value.length; i++) {
    if (value.charCodeAt(i) <= 0x20 || value.charCodeAt(i) === 0x7f) return null;
  }
  let url: URL;
  try {
    url = new URL(value, "https://app.invalid");
  } catch {
    return null;
  }
  if (url.origin !== "https://app.invalid") return null;
  if (AUTH_PAGES.some((page) => url.pathname === page || url.pathname.startsWith(`${page}/`))) return null;
  return `${url.pathname}${url.search}${url.hash}`;
}

export function loginPath(returnTo?: string | null): string {
  const safe = safeReturnTo(returnTo);
  return safe ? `/login?returnTo=${encodeURIComponent(safe)}` : "/login";
}
