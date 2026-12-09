// WCAG AA contrast of the colour tokens (frontend prompt 08, design inputs).
// 1. Every colour of the brand token table (design-factor/reference/README.md) must be the one in src/styles/index.css.
// 2. Every text colour must reach 4.5:1 on every background it is used on, in light and dark.
// Usage: node scripts/check-contrast.mjs
import { readFileSync } from "node:fs";

const TABLE = "../frontend_implementation/design-factor/reference/README.md";
const CSS = "src/styles/index.css";
const AA = 4.5;

const css = readFileSync(CSS, "utf8");
function block(selector) {
  const start = css.indexOf(`${selector} {`);
  if (start < 0) throw new Error(`${selector} block not found in ${CSS}`);
  const body = css.slice(start, css.indexOf("}", start));
  return Object.fromEntries(
    [...body.matchAll(/--app-([a-z-]+):\s*(#[0-9a-f]{6})/gi)].map((m) => [m[1], m[2].toLowerCase()]),
  );
}
const themes = { light: block(":root"), dark: block(".dark") };

const luminance = (hex) => {
  const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255);
  const lin = (c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
  return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
};
export const contrast = (a, b) => {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
};

const failures = [];

// ---------- 1. token table ↔ CSS ----------
let table = "";
try {
  table = readFileSync(TABLE, "utf8");
} catch {
  console.log(`(token table ${TABLE} not found: drift check skipped)`);
}
const ROLE_TOKEN = {
  Основной: "primary",
  Нажатие: "primary-hover",
  "Подложка выделения": "primary-tint",
  Текст: "fg",
  "Второстепенный текст": "muted",
  Предупреждение: "warning",
  Нарушение: "danger",
  Инфо: "info",
};
for (const line of table.split("\n").filter((l) => l.startsWith("| ") && /#[0-9A-Fa-f]{6}/.test(l))) {
  const cells = line.split("|").map((c) => c.trim());
  const role = Object.keys(ROLE_TOKEN).find((r) => cells[1]?.startsWith(r));
  if (!role) continue;
  const token = ROLE_TOKEN[role];
  for (const [theme, cell] of [
    ["light", cells[2]],
    ["dark", cells[3]],
  ]) {
    const hexes = [...(cell ?? "").matchAll(/#[0-9A-Fa-f]{6}/g)].map((m) => m[0].toLowerCase());
    if (!hexes.length) continue;
    if (themes[theme][token] !== hexes[0]) {
      failures.push(`${theme} --app-${token} is ${themes[theme][token]}, the token table says ${hexes[0]}`);
    }
    if (token === "fg" && hexes[1] && themes[theme].canvas !== hexes[1]) {
      failures.push(`${theme} --app-canvas is ${themes[theme].canvas}, the token table says ${hexes[1]}`);
    }
  }
}

// ---------- 2. text on backgrounds ----------
const TEXT = ["fg", "muted", "primary", "warning", "danger", "info"];
const GROUNDS = ["canvas", "surface", "raised", "sunken"];
const PAIRS = [
  ["on-primary", "primary"],
  ["primary", "primary-tint"],
  ["success", "success-tint"],
  ["warning", "warning-tint"],
  ["danger", "danger-tint"],
  ["info", "info-tint"],
  ["fg", "primary-tint"],
  ["fg", "warning-tint"],
  ["fg", "danger-tint"],
];
const rows = [];
for (const [theme, t] of Object.entries(themes)) {
  const pairs = [...TEXT.flatMap((fg) => GROUNDS.map((bg) => [fg, bg])), ...PAIRS];
  for (const [fg, bg] of pairs) {
    if (!t[fg] || !t[bg]) {
      failures.push(`${theme}: token --app-${t[fg] ? bg : fg} missing`);
      continue;
    }
    const ratio = contrast(t[fg], t[bg]);
    rows.push(`${theme.padEnd(5)} ${fg.padEnd(10)} on ${bg.padEnd(13)} ${ratio.toFixed(2)}:1`);
    if (ratio < AA) failures.push(`${theme}: ${fg} on ${bg} is ${ratio.toFixed(2)}:1 (< ${AA}:1)`);
  }
}
console.log(rows.join("\n"));

if (failures.length) {
  for (const f of failures) console.error(`✗ ${f}`);
  process.exit(1);
}
console.log(`✓ ${rows.length} colour pairs pass WCAG AA; token table and CSS agree`);
