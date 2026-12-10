import DOMPurify from "dompurify";

/**
 * Mirrors the backend allow-list (HtmlRichTextSanitizer): formatting, lists, tables, code and
 * `<span class="math">`. No styles, no URLs, no images (images only via `imageFileId`).
 * Every piece of question HTML is passed through here before it reaches the DOM.
 */
const ALLOWED_TAGS = [
  "p",
  "br",
  "b",
  "strong",
  "i",
  "em",
  "u",
  "sub",
  "sup",
  "ul",
  "ol",
  "li",
  "code",
  "pre",
  "table",
  "thead",
  "tbody",
  "tr",
  "th",
  "td",
  "span",
];
const ALLOWED_ATTR = ["class", "colspan", "rowspan"];

let hooked = false;
function ensureHooks() {
  if (hooked) return;
  hooked = true;
  // The only class kept is `math` on a span, exactly like the backend.
  DOMPurify.addHook("afterSanitizeAttributes", (node) => {
    if (!(node instanceof Element) || !node.hasAttribute("class")) return;
    if (!(node.localName === "span" && node.getAttribute("class") === "math")) node.removeAttribute("class");
  });
}

export function sanitizeRichText(html: string): string {
  ensureHooks();
  return DOMPurify.sanitize(html, {
    ALLOWED_TAGS,
    ALLOWED_ATTR,
    ALLOW_DATA_ATTR: false,
    ALLOW_ARIA_ATTR: false,
    KEEP_CONTENT: true,
    FORBID_CONTENTS: [
      "script",
      "style",
      "template",
      "noscript",
      "iframe",
      "object",
      "embed",
      "svg",
      "math",
      "textarea",
      "select",
    ],
  }).trim();
}

/** Text content of rich HTML (for list titles, word counts). */
export function richTextToPlain(html: string): string {
  const doc = new DOMParser().parseFromString(`<body>${sanitizeRichText(html)}</body>`, "text/html");
  return (doc.body.textContent ?? "").replace(/\s+/g, " ").trim();
}

export function escapeHtml(text: string): string {
  return text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
}

/** Legal documents (privacy, terms, cookies): mirrors LegalMarkdownRenderer's allow-list — headings and https/mailto links. */
const LEGAL_TAGS = [
  "h1",
  "h2",
  "h3",
  "h4",
  "p",
  "br",
  "hr",
  "strong",
  "em",
  "ul",
  "ol",
  "li",
  "blockquote",
  "code",
  "pre",
  "table",
  "thead",
  "tbody",
  "tr",
  "th",
  "td",
  "a",
];

export function sanitizeLegalHtml(html: string): string {
  const clean = DOMPurify.sanitize(html, {
    ALLOWED_TAGS: LEGAL_TAGS,
    ALLOWED_ATTR: ["href"],
    ALLOWED_URI_REGEXP: /^(?:https:|mailto:)/i,
    ALLOW_DATA_ATTR: false,
    ALLOW_ARIA_ATTR: false,
    KEEP_CONTENT: true,
    RETURN_DOM_FRAGMENT: true,
  });
  if (!clean) return "";
  // External links open in a new tab without leaking the opener.
  clean.querySelectorAll("a[href]").forEach((a) => {
    a.setAttribute("rel", "noopener noreferrer");
    a.setAttribute("target", "_blank");
  });
  const box = document.createElement("div");
  box.append(clean);
  return box.innerHTML;
}
