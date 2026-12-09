/**
 * Self-hosted fonts (no Google Fonts CDN: CSP `font-src 'self'`).
 * Kazakh letters ӘәҒғҚқҢңӨөҰұҮүҺһІі live in the Cyrillic and Cyrillic Extended ranges, so both
 * subsets are loaded; the browser only downloads a file when the page uses a glyph from its range.
 */
import "@fontsource/noto-sans/latin-400.css";
import "@fontsource/noto-sans/latin-500.css";
import "@fontsource/noto-sans/latin-600.css";
import "@fontsource/noto-sans/latin-700.css";
import "@fontsource/noto-sans/latin-ext-400.css";
import "@fontsource/noto-sans/latin-ext-600.css";
import "@fontsource/noto-sans/latin-ext-700.css";
import "@fontsource/noto-sans/cyrillic-400.css";
import "@fontsource/noto-sans/cyrillic-500.css";
import "@fontsource/noto-sans/cyrillic-600.css";
import "@fontsource/noto-sans/cyrillic-700.css";
import "@fontsource/noto-sans/cyrillic-ext-400.css";
import "@fontsource/noto-sans/cyrillic-ext-500.css";
import "@fontsource/noto-sans/cyrillic-ext-600.css";
import "@fontsource/noto-sans/cyrillic-ext-700.css";

// Timers, times, TOTP codes, attempt IDs, formulas.
import "@fontsource/noto-sans-mono/latin-400.css";
import "@fontsource/noto-sans-mono/latin-600.css";
import "@fontsource/noto-sans-mono/cyrillic-400.css";
import "@fontsource/noto-sans-mono/cyrillic-ext-400.css";
