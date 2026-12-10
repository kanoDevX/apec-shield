import { richTextToPlain } from "@/lib/sanitize";

export type DiffPart = { text: string; op: "same" | "add" | "del" };

const MAX_TOKENS = 1500;

/** Words and the spaces between them, so joining the parts gives the text back. */
function tokens(text: string): string[] {
  return text.match(/\s+|[^\s]+/g) ?? [];
}

/**
 * Word-level diff (LCS). Long texts (beyond 1500 tokens each) fall back to "all removed, all added" so the
 * page never stalls on a quadratic table.
 */
export function wordDiff(before: string, after: string): DiffPart[] {
  const a = tokens(before);
  const b = tokens(after);
  if (a.length > MAX_TOKENS || b.length > MAX_TOKENS) {
    return [
      ...(before ? [{ text: before, op: "del" as const }] : []),
      ...(after ? [{ text: after, op: "add" as const }] : []),
    ];
  }
  const n = a.length;
  const m = b.length;
  const table: Uint16Array[] = Array.from({ length: n + 1 }, () => new Uint16Array(m + 1));
  for (let i = n - 1; i >= 0; i--) {
    const row = table[i] as Uint16Array;
    const next = table[i + 1] as Uint16Array;
    for (let j = m - 1; j >= 0; j--) {
      row[j] = a[i] === b[j] ? (next[j + 1] as number) + 1 : Math.max(next[j] as number, row[j + 1] as number);
    }
  }
  const parts: DiffPart[] = [];
  const push = (text: string, op: DiffPart["op"]) => {
    const last = parts[parts.length - 1];
    if (last && last.op === op) last.text += text;
    else parts.push({ text, op });
  };
  let i = 0;
  let j = 0;
  while (i < n && j < m) {
    if (a[i] === b[j]) {
      push(a[i] as string, "same");
      i++;
      j++;
    } else if ((table[i + 1]?.[j] ?? 0) >= (table[i]?.[j + 1] ?? 0)) {
      push(a[i++] as string, "del");
    } else {
      push(b[j++] as string, "add");
    }
  }
  while (i < n) push(a[i++] as string, "del");
  while (j < m) push(b[j++] as string, "add");
  return parts;
}

/** A diff field value as readable text: HTML → plain, options → one per line, objects → compact JSON. */
export function displayValue(value: unknown): string {
  if (value === null || value === undefined) return "";
  if (typeof value === "string") return /<[a-z/][^>]*>/i.test(value) ? richTextToPlain(value) : value;
  if (typeof value === "number" || typeof value === "boolean") return String(value);
  if (Array.isArray(value)) {
    return value
      .map((v) => {
        if (v && typeof v === "object" && "text" in v) {
          const o = v as { text: unknown; isCorrect?: unknown };
          return `${o.isCorrect === true ? "✓ " : "• "}${displayValue(o.text)}`;
        }
        return displayValue(v);
      })
      .join("\n");
  }
  return JSON.stringify(value, null, 1).replace(/\n\s*/g, " ");
}
