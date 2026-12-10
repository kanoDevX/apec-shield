// Frontend security checklist (prompt 08 §1): XSS sanitiser vectors, CSRF on every unsafe method, web storage
// allow-list, no secrets or eval in the source. Evidence for SECURITY-FRONTEND.md.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { api, configureApi } from "./api";
import { dismissCookieNotice, setStoredLanguage, setStoredTheme, STORAGE_KEYS } from "./preferences";
import { safeReturnTo } from "./safe-redirect";
import { richTextToPlain, sanitizeLegalHtml, sanitizeRichText } from "./sanitize";

const XSS_VECTORS = [
  `<script>alert(1)</script>`,
  `<img src=x onerror=alert(1)>`,
  `<svg onload=alert(1)><circle /></svg>`,
  `<a href="javascript:alert(1)">x</a>`,
  `<a href="data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==">x</a>`,
  `<iframe src="javascript:alert(1)"></iframe>`,
  `<object data="javascript:alert(1)"></object>`,
  `<embed src="data:image/svg+xml,<svg onload=alert(1)>">`,
  `<p style="background:url(javascript:alert(1))">x</p>`,
  `<math><mtext><table><mglyph><style><img src=x onerror=alert(1)>`,
  `<form action="javascript:alert(1)"><button>x</button></form>`,
  `<details open ontoggle=alert(1)>x</details>`,
  `<span class="math" onclick="alert(1)">x</span>`,
  `<p><b onmouseover=alert(1)>bold</b></p>`,
  `<noscript><p title="</noscript><img src=x onerror=alert(1)>"></noscript>`,
  `<template><img src=x onerror=alert(1)></template>`,
  `<base href="javascript:/a/-alert(1)///////">`,
  `<meta http-equiv="refresh" content="0;url=javascript:alert(1)">`,
  `<input autofocus onfocus=alert(1)>`,
  `<table><tr><td background="javascript:alert(1)">x</td></tr></table>`,
  `<p data-x="1" aria-label="y" id="z">plain</p>`,
];

const ALLOWED_TAGS = new Set(
  "p br b strong i em u sub sup ul ol li code pre table thead tbody tr th td span".split(" "),
);
const ALLOWED_ATTRS = new Set(["class", "colspan", "rowspan"]);

describe("#02 XSS: sanitizeRichText", () => {
  it.each(XSS_VECTORS)("neutralises %s", (vector) => {
    const clean = sanitizeRichText(vector);
    expect(clean).not.toMatch(/<\s*(script|iframe|object|embed|svg|math|img|style|form|input|base|meta|template)/i);
    expect(clean).not.toMatch(/\son[a-z]+\s*=/i);
    expect(clean).not.toMatch(/javascript:|data:text/i);

    const doc = new DOMParser().parseFromString(`<body>${clean}</body>`, "text/html");
    for (const el of doc.body.querySelectorAll("*")) {
      expect(ALLOWED_TAGS.has(el.localName)).toBe(true);
      for (const attr of el.attributes) expect(ALLOWED_ATTRS.has(attr.name)).toBe(true);
      if (el.hasAttribute("class")) expect(el.localName === "span" && el.getAttribute("class") === "math").toBe(true);
    }
  });

  it("keeps the allowed formatting", () => {
    expect(sanitizeRichText(`<p><b>Pump</b> <span class="math">x^2</span></p>`)).toBe(
      `<p><b>Pump</b> <span class="math">x^2</span></p>`,
    );
    expect(richTextToPlain(`<script>bad()</script><p>Hello <i>world</i></p>`)).toBe("Hello world");
  });
});

describe("#03 CSRF: every unsafe method carries X-XSRF-TOKEN", () => {
  let calls: { url: string; init: RequestInit }[] = [];
  beforeEach(() => {
    configureApi({});
    calls = [];
    document.cookie = "XSRF-TOKEN=tok; path=/";
    vi.stubGlobal(
      "fetch",
      vi.fn(async (url: string, init: RequestInit = {}) => {
        calls.push({ url, init });
        return new Response(JSON.stringify({ ok: true }), {
          status: 200,
          headers: { "content-type": "application/json" },
        });
      }),
    );
  });
  afterEach(() => vi.unstubAllGlobals());

  it.each(["POST", "PUT", "PATCH", "DELETE"] as const)("%s", async (method) => {
    await api("/modules/1", { method, body: method === "DELETE" ? undefined : { a: 1 } });
    const call = calls.find((c) => c.url.endsWith("/modules/1"));
    expect((call?.init.headers as Record<string, string>)["X-XSRF-TOKEN"]).toBe("tok");
    expect(call?.init.credentials).toBe("same-origin");
  });
});

describe("#14 web storage", () => {
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
  });

  it("only stores theme, language and the cookie notice", () => {
    setStoredTheme("dark");
    setStoredLanguage("kk");
    dismissCookieNotice();
    const allowed = new Set<string>(Object.values(STORAGE_KEYS));
    for (let i = 0; i < localStorage.length; i++) expect(allowed.has(localStorage.key(i) ?? "")).toBe(true);
    expect(sessionStorage.length).toBe(0);
    for (let i = 0; i < localStorage.length; i++) {
      expect(localStorage.getItem(localStorage.key(i) ?? "")).toMatch(/^(light|dark|system|en|ru|kk|1)$/);
    }
  });

  it("no source file outside preferences.ts touches web storage or IndexedDB", () => {
    const sources = import.meta.glob(["/src/**/*.{ts,tsx}", "!/src/**/*.test.{ts,tsx}", "!/src/test/**"], {
      query: "?raw",
      import: "default",
      eager: true,
    }) as Record<string, string>;
    expect(Object.keys(sources).length).toBeGreaterThan(50);
    for (const [path, text] of Object.entries(sources)) {
      if (path.endsWith("/lib/preferences.ts")) continue;
      expect(text, path).not.toMatch(/\b(localStorage|sessionStorage|indexedDB)\b/);
    }
  });
});

describe("source hygiene", () => {
  const sources = import.meta.glob(["/src/**/*.{ts,tsx}", "!/src/**/*.test.{ts,tsx}", "!/src/test/**"], {
    query: "?raw",
    import: "default",
    eager: true,
  }) as Record<string, string>;

  it("#13 no secrets and only public VITE_ variables", () => {
    for (const [path, text] of Object.entries(sources)) {
      expect(text, path).not.toMatch(/sk-or-[A-Za-z0-9]|-----BEGIN [A-Z ]*PRIVATE KEY|Bearer\s+[A-Za-z0-9._-]{20,}/);
      for (const m of text.matchAll(/import\.meta\.env\.([A-Z_]+)/g)) {
        expect(["MODE", "DEV", "PROD", "BASE_URL", "SSR"].includes(m[1]!) || m[1]!.startsWith("VITE_"), path).toBe(
          true,
        );
      }
    }
  });

  it("#02 no eval, Function constructor or string timers", () => {
    for (const [path, text] of Object.entries(sources)) {
      expect(text, path).not.toMatch(/\beval\s*\(|new\s+Function\s*\(|set(Timeout|Interval)\s*\(\s*["'`]/);
    }
  });

  it("raw HTML is written in one reviewed place only", () => {
    const writers = Object.entries(sources)
      .filter(([, text]) => /dangerouslySetInnerHTML|\.innerHTML\s*=|insertAdjacentHTML/.test(text))
      .map(([path]) => path);
    expect(writers).toEqual(["/src/components/editor/RichTextEditor.tsx"]);
  });
});

describe("open redirect: returnTo", () => {
  it.each([
    "https://evil.example",
    "//evil.example",
    "/\\evil.example",
    "\\\\evil.example",
    " /teacher",
    "javascript:alert(1)",
    "/login?returnTo=/admin",
    "/	evil",
    "/mfa",
    "/" + "a".repeat(600),
  ])("rejects %s", (value) => {
    expect(safeReturnTo(value)).toBeNull();
  });

  it("keeps an in-app path with query and hash", () => {
    expect(safeReturnTo("/teacher/tests/1/results?page=2#top")).toBe("/teacher/tests/1/results?page=2#top");
  });
});

describe("sanitizeLegalHtml", () => {
  it("keeps headings and https/mailto links, drops scripts, javascript: and other schemes", () => {
    const out = sanitizeLegalHtml(
      `<h2>Title</h2><a href="https://apec.kz">ok</a><a href="mailto:a@b.kz">mail</a>` +
        `<a href="javascript:alert(1)">x</a><a href="http://plain.kz">http</a><script>alert(1)</script><img src=x onerror=alert(1)>`,
    );
    expect(out).toContain("<h2>Title</h2>");
    expect(out).toContain(`href="https://apec.kz"`);
    expect(out).toContain(`href="mailto:a@b.kz"`);
    expect(out).toContain(`rel="noopener noreferrer"`);
    expect(out).not.toMatch(/javascript:|http:\/\/plain|<script|<img|onerror/);
  });
});
