import { useEffect } from "react";

import { currentLanguage, ensureLanguage, i18n } from "./i18n";
import { isLanguage } from "./preferences";

/**
 * Forces the exam page into the test's language (prompt 06) and restores the user's language
 * when the page unmounts. The stored preference is not changed.
 */
export function useExamLanguage(testLanguage: string | null | undefined): void {
  useEffect(() => {
    if (!isLanguage(testLanguage)) return;
    const previous = currentLanguage();
    if (previous === testLanguage) return;
    let active = true;
    // Pre-exam page: fetches the test language once; the exam page then switches without a request.
    void ensureLanguage(testLanguage).then(() => {
      if (active) void i18n.changeLanguage(testLanguage);
    });
    return () => {
      active = false;
      void i18n.changeLanguage(previous);
    };
  }, [testLanguage]);
}
