import { useEffect } from "react";

import { currentLanguage, i18n } from "./i18n";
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
    void i18n.changeLanguage(testLanguage);
    return () => {
      void i18n.changeLanguage(previous);
    };
  }, [testLanguage]);
}
