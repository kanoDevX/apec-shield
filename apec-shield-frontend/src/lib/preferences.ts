/**
 * The only module allowed to use web storage (ESLint rule `no-restricted-globals`).
 * Stores non-sensitive UI preferences only: theme, interface language (#14) and the exam reading options (ТЗ 10 §7).
 * Keys are listed on the /cookies page (prompt 12).
 */
export type Theme = "light" | "dark" | "system";
export type Language = "en" | "ru" | "kk";

export const STORAGE_KEYS = {
  theme: "theme",
  lang: "lang",
  cookieNotice: "cookieNotice",
  examReading: "examReading",
} as const;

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

/** Exam reading options ("Aa" in the exam header): per device and per user id, nothing else is stored. */
export type ExamReading = {
  fontScale: 100 | 125 | 150;
  highContrast: boolean;
  wideSpacing: boolean;
  easyFont: boolean;
};

export const DEFAULT_EXAM_READING: ExamReading = {
  fontScale: 100,
  highContrast: false,
  wideSpacing: false,
  easyFont: false,
};

export function getExamReading(userId: string): ExamReading {
  try {
    const all = JSON.parse(read(STORAGE_KEYS.examReading) ?? "{}") as Record<string, Partial<ExamReading>>;
    const mine = all[userId] ?? {};
    return {
      fontScale: mine.fontScale === 125 || mine.fontScale === 150 ? mine.fontScale : 100,
      highContrast: mine.highContrast === true,
      wideSpacing: mine.wideSpacing === true,
      easyFont: mine.easyFont === true,
    };
  } catch {
    return DEFAULT_EXAM_READING;
  }
}

export function setExamReading(userId: string, value: ExamReading): void {
  let all: Record<string, ExamReading> = {};
  try {
    all = JSON.parse(read(STORAGE_KEYS.examReading) ?? "{}") as Record<string, ExamReading>;
  } catch {
    all = {};
  }
  all[userId] = value;
  write(STORAGE_KEYS.examReading, JSON.stringify(all));
}
