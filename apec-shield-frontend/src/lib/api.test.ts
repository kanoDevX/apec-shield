import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { api, ApiError, configureApi, parseFieldErrors, parseRetryAfter } from "./api";
import { getServerOffsetMs } from "./server-clock";

type Call = { url: string; init: RequestInit };

function json(status: number, body: unknown, headers: Record<string, string> = {}) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "content-type": status >= 400 ? "application/problem+json" : "application/json", ...headers },
  });
}

let calls: Call[];

function mockFetch(handler: (url: string, init: RequestInit) => Response | Promise<Response>) {
  calls = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init: RequestInit = {}) => {
      calls.push({ url, init });
      return handler(url, init);
    }),
  );
}

function clearCookies() {
  for (const part of document.cookie.split(";")) {
    const name = part.split("=")[0]?.trim();
    if (name) document.cookie = `${name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/`;
  }
}

beforeEach(() => {
  clearCookies();
  configureApi({});
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("api client", () => {
  it("fetches the CSRF token before an unsafe request and echoes it", async () => {
    mockFetch((url) => {
      if (url.endsWith("/auth/csrf")) {
        document.cookie = "XSRF-TOKEN=tok%2B1; path=/";
        return new Response(null, { status: 204 });
      }
      return json(200, { ok: true });
    });
    await api("/modules", { method: "POST", body: { name: "x" } });
    expect(calls.map((c) => c.url)).toEqual(["/api/v1/auth/csrf", "/api/v1/modules"]);
    const headers = calls[1]?.init.headers as Record<string, string>;
    expect(headers["X-XSRF-TOKEN"]).toBe("tok+1");
    expect(headers["Content-Type"]).toBe("application/json");
    expect(calls[1]?.init.credentials).toBe("same-origin");
  });

  it("does not send the CSRF header on GET", async () => {
    document.cookie = "XSRF-TOKEN=abc; path=/";
    mockFetch(() => json(200, []));
    await api("/modules", { query: { page: 2, search: "", q: undefined } });
    expect(calls[0]?.url).toBe("/api/v1/modules?page=2");
    expect((calls[0]?.init.headers as Record<string, string>)["X-XSRF-TOKEN"]).toBeUndefined();
  });

  it("refreshes once on 401 and retries the request", async () => {
    document.cookie = "XSRF-TOKEN=abc; path=/";
    const onRefreshed = vi.fn();
    configureApi({ onRefreshed });
    let first = true;
    mockFetch((url) => {
      if (url.endsWith("/auth/refresh")) return new Response(null, { status: 200 });
      if (first) {
        first = false;
        return json(401, { code: "UNAUTHORIZED" });
      }
      return json(200, { value: 1 });
    });
    await expect(api<{ value: number }>("/me/thing")).resolves.toEqual({ value: 1 });
    expect(calls.map((c) => c.url)).toEqual(["/api/v1/me/thing", "/api/v1/auth/refresh", "/api/v1/me/thing"]);
    expect(onRefreshed).toHaveBeenCalledTimes(1);
  });

  it("shares one refresh between parallel 401s", async () => {
    document.cookie = "XSRF-TOKEN=abc; path=/";
    const seen = new Set<string>();
    mockFetch(async (url) => {
      if (url.endsWith("/auth/refresh")) {
        await new Promise((r) => setTimeout(r, 10));
        return new Response(null, { status: 200 });
      }
      if (!seen.has(url)) {
        seen.add(url);
        return json(401, { code: "UNAUTHORIZED" });
      }
      return json(200, {});
    });
    await Promise.all([api("/a"), api("/b"), api("/c")]);
    expect(calls.filter((c) => c.url.endsWith("/auth/refresh"))).toHaveLength(1);
  });

  it("reports an expired session when the refresh fails", async () => {
    document.cookie = "XSRF-TOKEN=abc; path=/";
    const onSessionExpired = vi.fn();
    configureApi({ onSessionExpired });
    mockFetch((url) => (url.endsWith("/auth/refresh") ? json(401, { code: "SESSION_INVALID" }) : json(401, {})));
    await expect(api("/me/thing")).rejects.toMatchObject({ status: 401 });
    expect(onSessionExpired).toHaveBeenCalledTimes(1);
  });

  it("never refreshes for the login endpoint", async () => {
    document.cookie = "XSRF-TOKEN=abc; path=/";
    mockFetch(() => json(401, { code: "INVALID_CREDENTIALS", traceId: "00-abc" }));
    const error = await api("/auth/login", { method: "POST", body: {} }).catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ code: "INVALID_CREDENTIALS", traceId: "00-abc" });
    expect(calls).toHaveLength(1);
  });

  it("parses problem details with field errors and Retry-After", async () => {
    document.cookie = "XSRF-TOKEN=abc; path=/";
    const onRateLimited = vi.fn();
    configureApi({ onRateLimited });
    mockFetch(() =>
      json(
        429,
        { code: "RATE_LIMITED", errors: [{ field: "userName", code: "REQUIRED" }], traceId: "t1" },
        { "Retry-After": "42" },
      ),
    );
    const error = (await api("/x").catch((e: unknown) => e)) as ApiError;
    expect(error.retryAfter).toBe(42);
    expect(error.fieldErrors).toEqual([{ field: "userName", code: "REQUIRED" }]);
    expect(onRateLimited).toHaveBeenCalledWith(error);
  });

  it("records the server clock offset from X-Server-Time", async () => {
    const server = new Date(Date.now() + 120_000).toISOString();
    mockFetch(() => json(200, {}, { "X-Server-Time": server }));
    await api("/me/attempts/1");
    expect(getServerOffsetMs()).toBeGreaterThan(115_000);
    expect(getServerOffsetMs()).toBeLessThan(125_000);
  });
});

describe("parsers", () => {
  it("reads Retry-After in seconds or as a date", () => {
    expect(parseRetryAfter("30")).toBe(30);
    expect(parseRetryAfter(new Date(10_000).toUTCString(), 0)).toBe(10);
    expect(parseRetryAfter("soon")).toBeUndefined();
  });

  it("accepts the backend list and ASP.NET's map", () => {
    expect(
      parseFieldErrors([{ field: "options[2].text", code: "TOO_LONG", values: { max: 500 } }, { bad: 1 }]),
    ).toEqual([{ field: "options[2].text", code: "TOO_LONG", values: { max: 500 } }]);
    expect(parseFieldErrors({ UserName: ["x"] })).toEqual([{ field: "userName", code: "FORMAT" }]);
    expect(parseFieldErrors(null)).toEqual([]);
  });
});
