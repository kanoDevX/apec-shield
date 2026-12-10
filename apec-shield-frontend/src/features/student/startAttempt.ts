import { enterFullscreen, exitFullscreen } from "@/lib/fullscreen";

import { type AttemptSession, rememberSession, studentApi, type StudentTestDetails, type TestKind } from "./api";

export class FullscreenRefusedError extends Error {}

/**
 * Starts (or enters) an attempt inside the click that asked for it: full-screen first, because browsers allow it
 * only in a user gesture; then the start request. Returns the remembered session for the exam page.
 */
export async function startAttempt(
  test: Pick<StudentTestDetails, "id" | "title" | "rules">,
  accessCode: string | null,
  kind?: TestKind,
): Promise<AttemptSession> {
  if (test.rules.requireFullscreen) {
    try {
      await enterFullscreen();
    } catch {
      throw new FullscreenRefusedError();
    }
  }
  try {
    const scr = window.screen as Screen & { isExtended?: boolean };
    const session = await studentApi.start(test.id, {
      accessCode,
      clientInfo: {
        screenWidth: window.screen.width || null,
        screenHeight: window.screen.height || null,
        extendedDisplay: typeof scr.isExtended === "boolean" ? scr.isExtended : null,
        timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone ?? null,
      },
    });
    const remembered: AttemptSession = { ...session, testTitle: test.title, ...(kind ? { kind } : {}) };
    rememberSession(remembered);
    return remembered;
  } catch (e) {
    await exitFullscreen();
    throw e;
  }
}
