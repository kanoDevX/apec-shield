/**
 * Fullscreen helpers with the Safari (`webkit`) fallbacks (prompt 06 §4). The exam is shown only while
 * `fullscreenElement()` is set; iOS Safari cannot put arbitrary elements into fullscreen at all.
 */
type WebkitDocument = Document & {
  webkitFullscreenEnabled?: boolean;
  webkitFullscreenElement?: Element | null;
  webkitExitFullscreen?: () => Promise<void> | void;
};
type WebkitElement = HTMLElement & {
  webkitRequestFullscreen?: (options?: FullscreenOptions) => Promise<void> | void;
};

export function fullscreenSupported(): boolean {
  const doc = document as WebkitDocument;
  return !!(doc.fullscreenEnabled ?? doc.webkitFullscreenEnabled);
}

export function fullscreenElement(): Element | null {
  const doc = document as WebkitDocument;
  return doc.fullscreenElement ?? doc.webkitFullscreenElement ?? null;
}

/** Must run inside a user gesture. Rejects when the browser refuses. */
export async function enterFullscreen(): Promise<void> {
  const el = document.documentElement as WebkitElement;
  if (el.requestFullscreen) {
    await el.requestFullscreen({ navigationUI: "hide" });
    return;
  }
  if (el.webkitRequestFullscreen) {
    await el.webkitRequestFullscreen();
    return;
  }
  throw new Error("FULLSCREEN_UNSUPPORTED");
}

export async function exitFullscreen(): Promise<void> {
  const doc = document as WebkitDocument;
  if (!fullscreenElement()) return;
  try {
    if (doc.exitFullscreen) await doc.exitFullscreen();
    else await doc.webkitExitFullscreen?.();
  } catch {
    // already left
  }
}

export const FULLSCREEN_EVENTS = ["fullscreenchange", "webkitfullscreenchange"] as const;

/** iPhone / iPad (including iPadOS that reports itself as a Mac with touch). */
export function isIos(ua = navigator.userAgent, touchPoints = navigator.maxTouchPoints): boolean {
  return /iPad|iPhone|iPod/.test(ua) || (/Macintosh/.test(ua) && touchPoints > 1);
}
