/**
 * The only module allowed to use web storage (ESLint rule `no-restricted-globals`).
 * Stores non-sensitive UI preferences only: theme and interface language (#14).
 * Keys are listed on the /cookies page (prompt 12).
 */
export type Theme = "light" | "dark" | "system";
export type Language = "en" | "ru" | "kk";

export const STORAGE_KEYS = { theme: "theme", lang: "lang", cookieNotice: "cookieNotice" } as const;

const LANGUAGES: readonly Language[] = ["en", "ru", "kk"];

function read(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null; // storage disabled: fall back to defaults
  }
}

function write(key: string, value: string): void {
  try {
    localStorage.setItem(key, value);
  } catch {
    // ignore: preferences are a convenience
  }
}

export function isLanguage(value: unknown): value is Language {
  return typeof value === "string" && (LANGUAGES as readonly string[]).includes(value);
}

export function getStoredLanguage(): Language | null {
  const value = read(STORAGE_KEYS.lang);
  return isLanguage(value) ? value : null;
}

export function setStoredLanguage(lang: Language): void {
  write(STORAGE_KEYS.lang, lang);
}

export function getStoredTheme(): Theme {
  const value = read(STORAGE_KEYS.theme);
  return value === "light" || value === "dark" || value === "system" ? value : "system";
}

export function setStoredTheme(theme: Theme): void {
  write(STORAGE_KEYS.theme, theme);
}

export function isCookieNoticeDismissed(): boolean {
  return read(STORAGE_KEYS.cookieNotice) === "1";
}

export function dismissCookieNotice(): void {
  write(STORAGE_KEYS.cookieNotice, "1");
}
