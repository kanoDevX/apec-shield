import { useCallback, useEffect, useSyncExternalStore } from "react";

import { getStoredTheme, setStoredTheme, type Theme } from "./preferences";

const DARK_QUERY = "(prefers-color-scheme: dark)";
const listeners = new Set<() => void>();
let current: Theme = typeof window === "undefined" ? "system" : getStoredTheme();

function systemPrefersDark(): boolean {
  return typeof window !== "undefined" && window.matchMedia(DARK_QUERY).matches;
}

export function resolveTheme(theme: Theme): "light" | "dark" {
  return theme === "system" ? (systemPrefersDark() ? "dark" : "light") : theme;
}

/** Applies the theme class on <html>. Call once before the first render to avoid a flash. */
export function applyTheme(theme: Theme = current): void {
  document.documentElement.classList.toggle("dark", resolveTheme(theme) === "dark");
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

export function useTheme(): { theme: Theme; resolved: "light" | "dark"; setTheme: (theme: Theme) => void } {
  const theme = useSyncExternalStore(
    subscribe,
    () => current,
    () => "system" as Theme,
  );

  const setTheme = useCallback((next: Theme) => {
    current = next;
    setStoredTheme(next);
    applyTheme(next);
    listeners.forEach((l) => l());
  }, []);

  useEffect(() => {
    if (theme !== "system") return;
    const media = window.matchMedia(DARK_QUERY);
    const onChange = () => applyTheme("system");
    media.addEventListener("change", onChange);
    return () => media.removeEventListener("change", onChange);
  }, [theme]);

  return { theme, resolved: resolveTheme(theme), setTheme };
}
