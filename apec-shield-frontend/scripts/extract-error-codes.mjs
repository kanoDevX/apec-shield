// Collects the error codes the backend can return and writes src/locales/backend-error-codes.json.
// A unit test fails when a listed code has no translation in en/ru/kk (prompt 02 acceptance).
// Also writes src/locales/backend-audit-actions.json for the audit log labels.
// Usage: npm run codes:extract   (needs ../apec-shield-backend next to this folder)
import { readdirSync, readFileSync, statSync, writeFileSync } from "node:fs";
import { join, resolve } from "node:path";

const root = resolve(import.meta.dirname, "../../apec-shield-backend/src");
const out = resolve(import.meta.dirname, "../src/locales/backend-error-codes.json");

/** Codes that look like errors but are data (quality flags, HTTP verbs, audit actions…). */
const NOT_ERRORS = new Set([
  "INVALID",
  "REQUIRED",
  "UNKNOWN_VALUE",
  "DENY",
  "TOO_EASY",
  "TOO_HARD",
  "LOW_DISCRIMINATION",
]);

/** ASP.NET Identity codes mapped to UPPER_SNAKE by IdentitySetup.MapErrorCode. */
const IDENTITY = [
  "CURRENT_PASSWORD_INVALID",
  "PASSWORD_TOO_SHORT",
  "PASSWORD_REQUIRES_DIGIT",
  "PASSWORD_REQUIRES_LOWER",
  "PASSWORD_REQUIRES_UPPER",
  "PASSWORD_REQUIRES_NON_ALPHANUMERIC",
  "PASSWORD_REQUIRES_UNIQUE_CHARS",
  "DUPLICATE_USER_NAME",
];

const patterns = [
  /WithErrorCode\("([A-Z][A-Z0-9_]+)"\)/g,
  /(?:DomainException|Error\.(?:Validation|Conflict|NotFound|Forbidden|Unauthorized|TooManyRequests|Failure))\(\s*"([A-Z][A-Z0-9_]+)"/g,
  /const string \w*(?:Code|Error)\w* = "([A-Z][A-Z0-9_]+)"/g,
  // Per-row codes collected into a list (bulk import, guardian consent import).
  /\berrors\.Add\("([A-Z][A-Z0-9_]+)"\)/g,
  // Domain guards and publish/validation problem lists.
  /Guard\.That\([^;"]*?"([A-Z][A-Z0-9_]{3,})"/g,
  /new FieldError\([^;]*?,\s*"([A-Z][A-Z0-9_]{3,})"/g,
];

/** Answer-key and question rules return their code directly (`return "CODE"`, `? "CODE"`). */
const returnedCode = /(?:return|\?|:)\s+"([A-Z][A-Z0-9_]{3,})"/g;

function* files(dir) {
  for (const name of readdirSync(dir)) {
    if (name === "bin" || name === "obj") continue;
    const path = join(dir, name);
    if (statSync(path).isDirectory()) yield* files(path);
    else if (name.endsWith(".cs")) yield path;
  }
}

const codes = new Set();
const constants = new Map(); // Name → "CODE"
const usedNames = new Set(); // names passed as the first argument of Error.*/DomainException
for (const file of files(root)) {
  const text = readFileSync(file, "utf8");
  for (const m of text.matchAll(/const string (\w+) = "([A-Z][A-Z0-9_]{3,})"/g)) constants.set(m[1], m[2]);
  for (const m of text.matchAll(/(?:DomainException|Error\.\w+)\(\s*(?:\w+\.)?(\w+)[,)]/g)) usedNames.add(m[1]);
}
for (const [name, code] of constants) if (usedNames.has(name)) codes.add(code);
for (const file of files(root)) {
  const text = readFileSync(file, "utf8");
  const isErrorsClass = /Errors\.cs$/.test(file) || /ErrorHandling|Filters|Security/.test(file);
  for (const pattern of patterns) for (const m of text.matchAll(pattern)) codes.add(m[1]);
  if (/Domain[\\/](Questions|Tests)[\\/]/.test(file)) for (const m of text.matchAll(returnedCode)) codes.add(m[1]);
  if (isErrorsClass) for (const m of text.matchAll(/= "([A-Z][A-Z0-9_]{3,})"/g)) codes.add(m[1]);
  // Auth service codes are inline strings in Error.* calls with a constant first argument.
  for (const m of text.matchAll(/Error\.\w+\(\s*"([A-Z][A-Z0-9_]+)"/g)) codes.add(m[1]);
}
for (const code of IDENTITY) codes.add(code);
for (const code of NOT_ERRORS) codes.delete(code);
for (const verb of ["GET", "POST", "PUT", "PATCH", "DELETE"]) codes.delete(verb);

const list = [...codes].sort();
writeFileSync(out, `${JSON.stringify(list, null, 2)}\n`);
console.log(`${list.length} codes → ${out}`);

// Audit action names, for the localised labels of the audit log (admin prompt 03).
const actionsFile = join(root, "ApecShield.Application/Common/Auditing/AuditActions.cs");
const actions = [...readFileSync(actionsFile, "utf8").matchAll(/public const string \w+ = "([A-Z][A-Z0-9_]+)"/g)]
  .map((m) => m[1])
  .sort();
const actionsOut = resolve(import.meta.dirname, "../src/locales/backend-audit-actions.json");
writeFileSync(actionsOut, `${JSON.stringify(actions, null, 2)}\n`);
console.log(`${actions.length} audit actions → ${actionsOut}`);
