import { AlertCircle } from "lucide-react";
import { useTranslation } from "react-i18next";

import { describeError } from "@/lib/errors";

/** Form-level error: friendly text for the backend code, plus the support code for unknown errors. */
export function FormError({ error, message }: { error?: unknown; message?: string | null }) {
  const { t } = useTranslation("errors");
  if (!error && !message) return null;
  const view = error ? describeError(error) : null;
  return (
    <div
      role="alert"
      className="flex items-start gap-2 rounded-[var(--radius-control)] border border-danger/30 bg-danger-tint px-3 py-2.5 text-sm text-danger"
    >
      <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
      <div className="flex flex-col gap-0.5">
        <span>{message ?? view?.message}</span>
        {view?.traceId ? (
          <span className="font-mono text-xs opacity-80">{t("traceId", { traceId: view.traceId })}</span>
        ) : null}
      </div>
    </div>
  );
}
