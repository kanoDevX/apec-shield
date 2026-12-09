/**
 * In-memory session clock for the expiry warning. Token lifetimes are not readable from JS
 * (HttpOnly cookies), so the client mirrors the backend defaults: a staff refresh token lives
 * `Auth:StaffRefreshDays` (7 days) after the last successful sign-in or refresh. Keep in sync with
 * `AuthOptions` in the backend.
 */
export const STAFF_REFRESH_MS = 7 * 24 * 60 * 60 * 1000;
export const WARNING_BEFORE_MS = 60 * 1000;

let lastRenewal = Date.now();
const listeners = new Set<() => void>();

export function markSessionRenewed(at = Date.now()): void {
  lastRenewal = at;
  for (const listener of listeners) listener();
}

export function sessionExpiresAt(): number {
  return lastRenewal + STAFF_REFRESH_MS;
}

export function subscribeSession(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
