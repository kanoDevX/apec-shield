import type { ExamRules } from "@/features/student/api";
import { fullscreenSupported, isIos } from "@/lib/fullscreen";

/** Pre-exam system check (prompt 06 §2). `fail` blocks Start, `warn` only informs. */
export type CheckStatus = "ok" | "warn" | "fail" | "checking";
export type CheckId = "fullscreen" | "focus" | "display" | "server" | "cookies" | "browser";
export type CheckItem = { id: CheckId; status: CheckStatus; reason?: string | undefined };

type Env = {
  fullscreen: boolean;
  ios: boolean;
  visible: boolean;
  focused: boolean;
  extended: boolean | undefined;
  websockets: boolean;
  cookies: boolean;
  server: boolean | null;
  supportedBrowser: boolean;
  phone: boolean;
};

export function readEnvironment(server: boolean | null): Env {
  const scr = window.screen as Screen & { isExtended?: boolean };
  const ua = navigator.userAgent;
  return {
    fullscreen: fullscreenSupported(),
    ios: isIos(),
    visible: document.visibilityState === "visible",
    focused: document.hasFocus(),
    extended: typeof scr.isExtended === "boolean" ? scr.isExtended : undefined,
    websockets: "WebSocket" in window,
    cookies: navigator.cookieEnabled,
    server,
    supportedBrowser: isSupportedBrowser(ua),
    phone: Math.min(window.screen.width || 9999, window.screen.height || 9999) < 600 && /Mobi|Android/i.test(ua),
  };
}

/** Recent Chrome, Edge, Firefox or Safari (by engine version). Unknown browsers get a warning only. */
export function isSupportedBrowser(ua: string): boolean {
  const version = (re: RegExp) => Number(re.exec(ua)?.[1] ?? 0);
  if (/Edg\//.test(ua)) return version(/Edg\/(\d+)/) >= 110;
  if (/Firefox\//.test(ua)) return version(/Firefox\/(\d+)/) >= 115;
  if (/Chrome\//.test(ua)) return version(/Chrome\/(\d+)/) >= 110;
  if (/Safari\//.test(ua)) return version(/Version\/(\d+)/) >= 16;
  return false;
}

export function evaluateChecks(
  env: Env,
  rules: Pick<ExamRules, "requireFullscreen" | "blockExtendedDisplay">,
): CheckItem[] {
  const items: CheckItem[] = [];
  if (env.ios) items.push({ id: "fullscreen", status: rules.requireFullscreen ? "fail" : "warn", reason: "ios" });
  else if (!env.fullscreen)
    items.push({ id: "fullscreen", status: rules.requireFullscreen ? "fail" : "warn", reason: "unsupported" });
  else items.push({ id: "fullscreen", status: "ok" });

  items.push({ id: "focus", status: env.visible && env.focused ? "ok" : "fail" });

  if (env.extended === undefined) items.push({ id: "display", status: "ok", reason: "unknown" });
  else if (env.extended)
    items.push({ id: "display", status: rules.blockExtendedDisplay ? "fail" : "warn", reason: "extended" });
  else items.push({ id: "display", status: "ok" });

  if (env.server === null) items.push({ id: "server", status: "checking" });
  else if (!env.server || !env.websockets)
    items.push({ id: "server", status: "fail", reason: env.server ? "websockets" : "offline" });
  else items.push({ id: "server", status: "ok" });

  items.push({ id: "cookies", status: env.cookies ? "ok" : "fail" });

  if (env.phone) items.push({ id: "browser", status: "warn", reason: "phone" });
  else
    items.push({
      id: "browser",
      status: env.supportedBrowser ? "ok" : "warn",
      reason: env.supportedBrowser ? undefined : "old",
    });
  return items;
}

export async function pingServer(signal?: AbortSignal): Promise<boolean> {
  try {
    const response = await fetch("/health/live", {
      cache: "no-store",
      credentials: "same-origin",
      signal: signal ?? null,
    });
    return response.ok;
  } catch {
    return false;
  }
}
