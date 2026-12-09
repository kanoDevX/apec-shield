import type { FieldValues, Path, UseFormSetError } from "react-hook-form";

import { i18n } from "./i18n";
import { isApiError, type FieldError } from "./api";

export type ErrorView = { message: string; traceId: string | undefined; code: string };

/** Untyped lookup: backend codes are dynamic keys. Uses the active UI language. */
function translate(key: string, options?: Record<string, unknown>): string {
  return i18n.t(key as never, options as never) as unknown as string;
}

/** Friendly text for any error: known backend code → `errors:codes.<CODE>`, else the generic text + traceId. */
export function describeError(error: unknown): ErrorView {
  if (isApiError(error)) {
    const key = `errors:codes.${error.code}`;
    const known = i18n.exists(key);
    return {
      code: error.code,
      message: known ? translate(key, { seconds: error.retryAfter ?? 60 }) : translate("errors:generic"),
      traceId: known && error.status < 500 ? undefined : error.traceId,
    };
  }
  if (error instanceof TypeError) {
    return { code: "NETWORK", message: translate("errors:network"), traceId: undefined };
  }
  return { code: "UNKNOWN", message: translate("errors:generic"), traceId: undefined };
}

export function fieldErrorMessage(fieldError: FieldError): string {
  const key = `errors:field.${fieldError.code}`;
  if (i18n.exists(key)) return translate(key, fieldError.values ?? {});
  const codeKey = `errors:codes.${fieldError.code}`;
  if (i18n.exists(codeKey)) return translate(codeKey);
  return translate("errors:field.FORMAT");
}

/**
 * Puts backend field errors on react-hook-form inputs. Returns `true` if at least one was placed,
 * so the caller can fall back to a form-level message otherwise.
 */
export function applyFieldErrors<T extends FieldValues>(
  error: unknown,
  setError: UseFormSetError<T>,
  fields: readonly Path<T>[],
): boolean {
  if (!isApiError(error) || error.fieldErrors.length === 0) return false;
  let placed = false;
  for (const fieldError of error.fieldErrors) {
    const name = fields.find((f) => f.toLowerCase() === fieldError.field.toLowerCase());
    if (name) {
      setError(name, { type: "server", message: fieldErrorMessage(fieldError) }, { shouldFocus: !placed });
      placed = true;
    }
  }
  return placed;
}
