import type { ReactNode } from "react";

/**
 * Exam layout (prompt 06): no sidebar, no links out, no footer, no decorative motion.
 * `data-shell="exam"` switches off animations through styles/motion.css; only elements marked
 * `data-question` keep the short opacity fade between questions.
 */
export function ExamShell({
  header,
  children,
  attributes,
}: {
  header: ReactNode;
  children: ReactNode;
  /** Extra data attributes (exam reading options). */
  attributes?: Record<string, string | undefined>;
}) {
  return (
    <div data-shell="exam" className="flex min-h-dvh flex-col bg-canvas text-fg" {...attributes}>
      <header className="sticky top-0 z-30 border-b border-line bg-surface">
        <div className="mx-auto flex h-16 w-full max-w-5xl items-center gap-4 px-4 sm:px-6">{header}</div>
      </header>
      <main id="main" tabIndex={-1} className="mx-auto w-full max-w-5xl flex-1 px-4 py-6 outline-none sm:px-6">
        {children}
      </main>
    </div>
  );
}
