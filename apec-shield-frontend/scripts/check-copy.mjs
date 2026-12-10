// Banned-phrase check over the frontend locales. Same list as CI's tools/banned_phrases.py:
// ../tools/banned-phrases.txt, one phrase per line, case-insensitive substring, "#" starts a comment.
// Also flags the Hallmark/sloplint items that apply to copy: invented ratings and testimonials.
//   npm run check:copy
import { readdirSync, readFileSync, statSync } from "node:fs";
import { join, relative } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
const listFile = join(root, "..", "tools", "banned-phrases.txt");
const phrases = readFileSync(listFile, "utf8")
  .split(/\r?\n/)
  .map((l) => l.trim())
  .filter((l) => l && !l.startsWith("#"));

// Wording the copy rules also forbid in the UI (fake social proof, fake urgency).
const extra = [
  /★{3,}/u,
  /\b\d(\.\d)?\s*\/\s*5\s*(stars|rating)/i,
  /trusted by \d/i,
  /only \d+ (left|spots)/i,
  /hurry/i,
];

const walk = (dir) =>
  readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? walk(path) : [path];
  });

const leaves = (value, path = "") =>
  typeof value === "string"
    ? [[path, value]]
    : Object.entries(value ?? {}).flatMap(([k, v]) => leaves(v, path ? `${path}.${k}` : k));

const problems = [];
for (const file of walk(join(root, "src", "locales")).filter((f) => f.endsWith(".json"))) {
  const json = JSON.parse(readFileSync(file, "utf8"));
  for (const [key, text] of leaves(json)) {
    const lower = text.toLowerCase();
    for (const phrase of phrases)
      if (lower.includes(phrase.toLowerCase())) problems.push(`${relative(root, file)} ${key}: "${phrase}"`);
    for (const re of extra) if (re.test(text)) problems.push(`${relative(root, file)} ${key}: matches ${re}`);
  }
}

if (problems.length) {
  console.error(`✗ ${problems.length} banned phrase(s) (see docs/UX_COPY_RULES.md):`);
  for (const p of problems) console.error(`  ${p}`);
  process.exit(1);
}
console.log(`✓ no banned phrases in src/locales (${phrases.length} phrases checked)`);
