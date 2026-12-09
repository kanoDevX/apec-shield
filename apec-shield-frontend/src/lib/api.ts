/**
 * Fetch wrapper for the APEC Shield API (prompt 02 §2).
 *
 * - Session tokens are HttpOnly cookies: this module never reads, stores or sends them itself (#14).
 * - CSRF: double-submit. `GET /auth/csrf` sets the readable `XSRF-TOKEN` cookie; every unsafe
 *   request echoes it in `X-XSRF-TOKEN`.
 * - 401 → one shared `POST /auth/refresh`, then the original request is retried once.
 * - Errors are RFC 9457 problem details → {@link ApiError}.
 */
import { recordServerTime } from "./server-clock";

export const API_BASE = "/api/v1";
const CSRF_COOKIE = "XSRF-TOKEN";
const CSRF_HEADER = "X-XSRF-TOKEN";
const UNSAFE = new Set(["POST", "PUT", "PATCH", "DELETE"]);

/** Auth endpoints never trigger a refresh-and-retry: their 401 is the answer. */
const NO_REFRESH = ["/auth/login", "/auth/mfa/verify", "/auth/refresh", "/auth/logout", "/auth/csrf"];

export type FieldError = { field: string; code: string; values?: Record<string, number> };

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly fieldErrors: readonly FieldError[];
  readonly traceId: string | undefined;
  /** Seconds from `Retry-After` (429/503), if sent. */
  readonly retryAfter: number | undefined;

  constructor(init: {
    status: number;
    code: string;
    fieldErrors?: readonly FieldError[];
    traceId?: string | undefined;
    retryAfter?: number | undefined;
    message?: string;
  }) {
    super(init.message ?? init.code);
    this.name = "ApiError";
    this.status = init.status;
    this.code = init.code;
    this.fieldErrors = init.fieldErrors ?? [];
    this.traceId = init.traceId;
    this.retryAfter = init.retryAfter;
  }
}

export function isApiError(error: unknown): error is ApiError {
  return error instanceof ApiError;
}

export type ApiHandlers = {
  /** Refresh failed: the session is gone. */
  onSessionExpired?: () => void;
  /** 429 from any request. */
  onRateLimited?: (error: ApiError) => void;
  /** 403 CONSENT_REQUIRED (prompt 12). */
  onConsentRequired?: () => void;
  /** A successful refresh (used by the session-expiry watcher). */
  onRefreshed?: () => void;
};

let handlers: ApiHandlers = {};

export function configureApi(next: ApiHandlers): void {
  handlers = next;
}

// ---------- CSRF ----------

export function readCookie(name: string): string | null {
  const prefix = `${name}=`;
  for (const part of document.cookie.split(";")) {
    const item = part.trim();
    if (item.startsWith(prefix)) return decodeURIComponent(item.slice(prefix.length));
  }
  return null;
}

let csrfPromise: Promise<void> | null = null;

/** Makes sure the CSRF request token cookie exists. `force` fetches a fresh one (after login/logout). */
export function ensureCsrf(force = false): Promise<void> {
  if (!force && readCookie(CSRF_COOKIE)) return Promise.resolve();
  if (!csrfPromise || force) {
    csrfPromise = fetch(`${API_BASE}/auth/csrf`, { credentials: "same-origin", cache: "no-store" })
      .then(() => undefined)
      .finally(() => {
        csrfPromise = null;
      });
  }
  return csrfPromise;
}

// ---------- refresh (single flight) ----------

let refreshPromise: Promise<boolean> | null = null;

export function refreshSession(): Promise<boolean> {
  refreshPromise ??= (async () => {
    try {
      await ensureCsrf();
      const response = await fetch(`${API_BASE}/auth/refresh`, {
        method: "POST",
        credentials: "same-origin",
        headers: csrfHeader(),
      });
      if (response.ok) handlers.onRefreshed?.();
      return response.ok;
    } catch {
      return false;
    } finally {
      refreshPromise = null;
    }
  })();
  return refreshPromise;
}

function csrfHeader(): Record<string, string> {
  const token = readCookie(CSRF_COOKIE);
  return token ? { [CSRF_HEADER]: token } : {};
}

// ---------- requests ----------

export type RequestOptions = {
  method?: "GET" | "POST" | "PUT" | "PATCH" | "DELETE";
  /** JSON-serialised unless it is FormData/Blob. */
  body?: unknown;
  query?: Record<string, string | number | boolean | null | undefined>;
  signal?: AbortSignal | undefined;
  headers?: Record<string, string>;
  /** Return the raw Response (downloads). */
  raw?: boolean;
};

export function buildUrl(path: string, query?: RequestOptions["query"]): string {
  const url = `${API_BASE}${path.startsWith("/") ? path : `/${path}`}`;
  if (!query) return url;
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== null && value !== "") params.set(key, String(value));
  }
  const qs = params.toString();
  return qs ? `${url}?${qs}` : url;
}

export async function api<T = void>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(path, options, false);
  if (options.raw) return response as T;
  if (response.status === 204 || response.headers.get("content-length") === "0") return undefined as T;
  const type = response.headers.get("content-type") ?? "";
  if (type.includes("json")) return (await response.json()) as T;
  return (await response.text()) as T;
}

async function send(path: string, options: RequestOptions, retried: boolean): Promise<Response> {
  const method = options.method ?? "GET";
  const headers: Record<string, string> = { Accept: "application/json", ...options.headers };
  let body: BodyInit | undefined;
  if (options.body instanceof FormData || options.body instanceof Blob) {
    body = options.body;
  } else if (options.body !== undefined) {
    body = JSON.stringify(options.body);
    headers["Content-Type"] = "application/json";
  }
  if (UNSAFE.has(method)) {
    await ensureCsrf();
    Object.assign(headers, csrfHeader());
  }

  const response = await fetch(buildUrl(path, options.query), {
    method,
    headers,
    body: body ?? null,
    credentials: "same-origin",
    signal: options.signal ?? null,
  });

  const serverTime = response.headers.get("X-Server-Time");
  if (serverTime) recordServerTime(serverTime);

  if (response.ok) return response;

  const error = await toApiError(response);

  if (!retried) {
    if (error.status === 401 && !NO_REFRESH.some((p) => path.startsWith(p))) {
      if (await refreshSession()) return send(path, options, true);
      handlers.onSessionExpired?.();
    } else if (error.code === "CSRF_TOKEN_INVALID") {
      await ensureCsrf(true);
      return send(path, options, true);
    }
  }

  if (error.status === 429) handlers.onRateLimited?.(error);
  if (error.status === 403 && error.code === "CONSENT_REQUIRED") handlers.onConsentRequired?.();
  throw error;
}

export async function toApiError(response: Response): Promise<ApiError> {
  let problem: Record<string, unknown> = {};
  try {
    const type = response.headers.get("content-type") ?? "";
    if (type.includes("json")) problem = (await response.json()) as Record<string, unknown>;
  } catch {
    // body is not JSON: keep defaults
  }
  const retryHeader = response.headers.get("Retry-After");
  const retryAfter = retryHeader ? parseRetryAfter(retryHeader) : undefined;
  return new ApiError({
    status: response.status,
    code: typeof problem.code === "string" ? problem.code : fallbackCode(response.status),
    fieldErrors: parseFieldErrors(problem.errors),
    traceId: typeof problem.traceId === "string" ? problem.traceId : undefined,
    retryAfter,
    message: typeof problem.title === "string" ? problem.title : response.statusText,
  });
}

/** Backend `errors` is a list of `{field, code, values?}`; ASP.NET's own validation uses a map. */
export function parseFieldErrors(raw: unknown): FieldError[] {
  if (Array.isArray(raw)) {
    return raw.flatMap((item) => {
      if (item && typeof item === "object" && "field" in item && "code" in item) {
        const { field, code, values } = item as { field: unknown; code: unknown; values?: unknown };
        if (typeof field === "string" && typeof code === "string") {
          return [
            values && typeof values === "object"
              ? { field, code, values: values as Record<string, number> }
              : { field, code },
          ];
        }
      }
      return [];
    });
  }
  if (raw && typeof raw === "object") {
    return Object.entries(raw as Record<string, unknown>).map(([field]) => ({
      field: field.charAt(0).toLowerCase() + field.slice(1),
      code: "FORMAT",
    }));
  }
  return [];
}

export function parseRetryAfter(value: string, now = Date.now()): number | undefined {
  const seconds = Number(value);
  if (Number.isFinite(seconds)) return Math.max(0, Math.ceil(seconds));
  const date = Date.parse(value);
  return Number.isNaN(date) ? undefined : Math.max(0, Math.ceil((date - now) / 1000));
}

function fallbackCode(status: number): string {
  switch (status) {
    case 400:
      return "BAD_REQUEST";
    case 401:
      return "UNAUTHORIZED";
    case 403:
      return "FORBIDDEN";
    case 404:
      return "NOT_FOUND";
    case 409:
      return "CONFLICT";
    case 413:
      return "PAYLOAD_TOO_LARGE";
    case 429:
      return "RATE_LIMITED";
    case 503:
      return "SERVICE_UNAVAILABLE";
    default:
      return status >= 500 ? "INTERNAL_ERROR" : "BAD_REQUEST";
  }
}
