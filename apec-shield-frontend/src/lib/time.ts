import { formatInTimeZone, fromZonedTime } from "date-fns-tz";

/** College time zone; prompt 02 replaces the default with the value from /auth/me config. */
export const DEFAULT_TIME_ZONE = "Asia/Almaty";

const LOCAL_INPUT_FORMAT = "yyyy-MM-dd'T'HH:mm";

/** UTC ISO string → value for <input type="datetime-local"> shown in the given zone. */
export function utcIsoToZonedInput(iso: string | null | undefined, timeZone = DEFAULT_TIME_ZONE): string {
  if (!iso) return "";
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return "";
  return formatInTimeZone(date, timeZone, LOCAL_INPUT_FORMAT);
}

/** Value of <input type="datetime-local"> interpreted in the given zone → UTC ISO string. */
export function zonedInputToUtcIso(value: string, timeZone = DEFAULT_TIME_ZONE): string | null {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(value)) return null;
  const date = fromZonedTime(value, timeZone);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}

/** mm:ss or h:mm:ss for a non-negative number of milliseconds (timers). */
export function formatClock(ms: number): string {
  const total = Math.max(0, Math.ceil(ms / 1000));
  const h = Math.floor(total / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  const mm = String(m).padStart(h > 0 ? 2 : 1, "0");
  const ss = String(s).padStart(2, "0");
  return h > 0 ? `${h}:${mm}:${ss}` : `${mm}:${ss}`;
}
