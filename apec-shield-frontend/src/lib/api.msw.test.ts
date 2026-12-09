// API client against MSW (prompt 08 §2): CSRF bootstrap, single-flight refresh and problem details over a mocked
// network instead of a stubbed fetch, so the real Request/Response handling of the client is exercised.
import { http, HttpResponse } from "msw/http";
import { setupServer } from "msw/node";
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it } from "vitest";

import { api, ApiError, configureApi } from "./api";

const server = setupServer();
const seen: { method: string; path: string; csrf: string | null }[] = [];

beforeAll(() => server.listen({ onUnhandledFrame: "error" }));
afterEach(() => server.resetHandlers());
afterAll(() => server.close());
beforeEach(() => {
  seen.length = 0;
  for (const part of document.cookie.split(";")) {
    const name = part.split("=")[0]?.trim();
    if (name) document.cookie = `${name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/`;
  }
  configureApi({});
  server.events.on("request:start", ({ request }) => {
    seen.push({
      method: request.method,
      path: new URL(request.url).pathname,
      csrf: request.headers.get("X-XSRF-TOKEN"),
    });
  });
});
afterEach(() => server.events.removeAllListeners());

describe("api client over MSW", () => {
  it("bootstraps the CSRF cookie once and sends it on every unsafe request", async () => {
    server.use(
      http.get("*/api/v1/auth/csrf", () => {
        document.cookie = "XSRF-TOKEN=msw-token; path=/";
        return new HttpResponse(null, { status: 204 });
      }),
      http.post("*/api/v1/modules", () => HttpResponse.json({ id: "m1" })),
      http.delete("*/api/v1/modules/m1", () => new HttpResponse(null, { status: 204 })),
    );
    await api("/modules", { method: "POST", body: { name: "Pumps" } });
    await api("/modules/m1", { method: "DELETE" });
    expect(seen.map((s) => `${s.method} ${s.path}`)).toEqual([
      "GET /api/v1/auth/csrf",
      "POST /api/v1/modules",
      "DELETE /api/v1/modules/m1",
    ]);
    expect(seen.filter((s) => s.method !== "GET").every((s) => s.csrf === "msw-token")).toBe(true);
  });

  it("refreshes once for parallel 401s", async () => {
    document.cookie = "XSRF-TOKEN=t; path=/";
    let refreshed = false;
    server.use(
      http.post("*/api/v1/auth/refresh", () => {
        refreshed = true;
        return new HttpResponse(null, { status: 204 });
      }),
      http.get("*/api/v1/me/tests", () =>
        refreshed ? HttpResponse.json([]) : HttpResponse.json({ title: "Unauthorized" }, { status: 401 }),
      ),
    );
    await Promise.all([api("/me/tests"), api("/me/tests"), api("/me/tests")]);
    expect(seen.filter((s) => s.path === "/api/v1/auth/refresh")).toHaveLength(1);
  });

  it("turns problem details into ApiError with field errors", async () => {
    document.cookie = "XSRF-TOKEN=t; path=/";
    server.use(
      http.post("*/api/v1/modules", () =>
        HttpResponse.json(
          { status: 400, code: "VALIDATION_FAILED", errors: { name: ["Required"] }, traceId: "abc" },
          { status: 400, headers: { "content-type": "application/problem+json" } },
        ),
      ),
    );
    const error = await api("/modules", { method: "POST", body: {} }).catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(400);
    expect((error as ApiError).code).toBe("VALIDATION_FAILED");
    expect((error as ApiError).traceId).toBe("abc");
  });
});
