// Post-build gates (frontend prompt 08): source maps (#18), secrets (#13), CSP-safe index.html,
// hashed asset names, role separation of the student/exam chunks and the initial-JS budget.
// Usage: node scripts/check-build.mjs [outDir]   (default: the API wwwroot, same as vite.config.ts)
import { readdirSync, readFileSync, statSync } from "node:fs";
import { join, relative } from "node:path";
import { gzipSync } from "node:zlib";

const outDir = process.argv[2] ?? process.env.APEC_BUILD_OUT_DIR ?? "../apec-shield-backend/src/ApecShield.Api/wwwroot";
const BUDGET_KB = 250;
const failures = [];
const warnings = [];
const fail = (message) => failures.push(message);
const warn = (message) => warnings.push(message);

function walk(dir) {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? walk(path) : [path];
  });
}

const files = walk(outDir).map((path) => ({ path, rel: relative(outDir, path).split("\\").join("/") }));
const textFiles = files.filter((f) => /\.(js|mjs|css|html|json|txt|svg|webmanifest)$/.test(f.rel));

// ---------- #18 source maps ----------
for (const f of files) if (f.rel.endsWith(".map")) fail(`source map shipped: ${f.rel}`);
for (const f of textFiles) {
  if (/\.(js|mjs|css)$/.test(f.rel) && /[#@]\s*sourceMappingURL=/.test(readFileSync(f.path, "utf8"))) {
    fail(`sourceMappingURL comment in ${f.rel}`);
  }
}

// ---------- #13 secrets ----------
export const SECRET_PATTERNS = [
  ["OpenRouter key", /sk-or-[A-Za-z0-9_-]{8,}/],
  ["OpenAI-style key", /\bsk-[A-Za-z0-9]{32,}/],
  ["Bearer token", /Bearer\s+[A-Za-z0-9._~+/-]{20,}/],
  ["PEM block", /-----BEGIN [A-Z ]*(PRIVATE KEY|CERTIFICATE)-----/],
  ["AWS access key", /\bAKIA[0-9A-Z]{16}\b/],
  ["GitHub token", /\bgh[pousr]_[A-Za-z0-9]{30,}/],
  ["long base64 blob", /[A-Za-z0-9+/]{120,}={0,2}/g],
];
// Word lists (password-strength dictionaries) match the base64 alphabet too; real keys and encoded blobs have a
// near-uniform character mix (Shannon entropy close to 6 bits), words stay well below 5.
function entropy(text) {
  const counts = new Map();
  for (const ch of text) counts.set(ch, (counts.get(ch) ?? 0) + 1);
  let bits = 0;
  for (const n of counts.values()) bits -= (n / text.length) * Math.log2(n / text.length);
  return bits;
}
const looksEncoded = (text) => entropy(text) > 5.3;
for (const f of textFiles) {
  const text = readFileSync(f.path, "utf8");
  for (const [name, pattern] of SECRET_PATTERNS) {
    const match = pattern.global
      ? [...text.matchAll(pattern)].map((m) => m[0]).find(looksEncoded)
      : pattern.exec(text)?.[0];
    if (match) fail(`${name} pattern in ${f.rel}: "${match.slice(0, 24)}…"`);
  }
}

// ---------- CSP: index.html without inline script/style/handlers ----------
const indexHtml = readFileSync(join(outDir, "index.html"), "utf8");
for (const tag of indexHtml.match(/<script\b[^>]*>[\s\S]*?<\/script>/gi) ?? []) {
  if (!/\bsrc=/.test(tag) || !/>\s*<\/script>$/i.test(tag)) fail(`inline <script> in index.html: ${tag.slice(0, 80)}`);
}
if (/<style\b/i.test(indexHtml)) fail("inline <style> in index.html");
if (/\sstyle=/i.test(indexHtml)) fail("style attribute in index.html");
if (/\son[a-z]+=/i.test(indexHtml)) fail("inline event handler in index.html");

// ---------- long-term caching: hashed names ----------
for (const f of files) {
  if (f.rel.startsWith("assets/") && !/-[A-Za-z0-9_-]{8}\.[a-z0-9]+$/.test(f.rel))
    fail(`asset without content hash: ${f.rel}`);
}

// ---------- role separation + budget (needs build-report/chunks.json from vite.config.ts) ----------
let report;
try {
  report = JSON.parse(readFileSync("build-report/chunks.json", "utf8"));
} catch {
  fail("build-report/chunks.json missing: run `vite build` first");
}

if (report) {
  const byFile = new Map(report.chunks.map((c) => [c.fileName, c]));
  const entry = report.chunks.find((c) => c.isEntry);
  const closure = (chunk, skipEntry) => {
    const seen = new Set();
    const visit = (c) => {
      if (!c || seen.has(c.fileName) || (skipEntry && c.isEntry)) return;
      seen.add(c.fileName);
      for (const i of c.imports) visit(byFile.get(i));
    };
    visit(chunk);
    return [...seen].map((name) => byFile.get(name));
  };

  const TEACHER_ONLY = /src\/features\/(teacher|admin|ai|results)\/|src\/components\/fx\//;
  const NOT_IN_EXAM = /node_modules\/(gsap|@gsap)\/|node_modules\/recharts\//;
  // The app shell (entry + its static imports) is shared by every role: it must not carry teacher/admin/AI code.
  const shell = new Set(closure(entry, false).map((c) => c.fileName));
  for (const chunk of closure(entry, false)) {
    for (const m of chunk.modules) if (TEACHER_ONLY.test(m)) fail(`app shell (${chunk.fileName}) contains ${m}`);
  }

  const studentRoutes = report.chunks.filter((c) => /^src\/features\/(student|exam)\//.test(c.facade ?? ""));
  if (studentRoutes.length < 3) fail("student/exam route chunks not found in the report");
  for (const route of studentRoutes) {
    for (const chunk of closure(route, true).filter((c) => !shell.has(c.fileName))) {
      for (const m of chunk.modules) {
        if (TEACHER_ONLY.test(m) || NOT_IN_EXAM.test(m)) fail(`${route.facade} loads ${m} (via ${chunk.fileName})`);
      }
    }
  }

  const gzipKb = (chunks) =>
    chunks.reduce((sum, c) => sum + gzipSync(readFileSync(join(outDir, c.fileName))).length, 0) / 1024;
  const pathFor = (facade) => {
    const route = report.chunks.find((c) => c.facade === facade);
    if (!route) {
      fail(`route chunk not found: ${facade}`);
      return [];
    }
    return [...new Set([...closure(entry, false), ...closure(route, false)])];
  };
  const budgets = {
    login: pathFor("src/features/auth/pages/LoginPage.tsx"),
    "student home": pathFor("src/features/student/StudentArea.tsx"),
    exam: pathFor("src/features/exam/ExamPage.tsx"),
  };
  for (const [name, chunks] of Object.entries(budgets)) {
    const kb = gzipKb(chunks);
    const line = `initial JS for ${name}: ${kb.toFixed(1)} KB gzip (budget ${BUDGET_KB} KB)`;
    console.log(line);
    if (kb > BUDGET_KB) warn(line);
  }
}

for (const w of warnings) console.log(`::warning::${w}`);
if (failures.length) {
  for (const f of failures) console.error(`✗ ${f}`);
  process.exit(1);
}
console.log(`✓ build checks passed (${files.length} files in ${outDir})`);
