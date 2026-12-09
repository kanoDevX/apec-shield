import { FileUp, X } from "lucide-react";
import { type DragEvent, type ReactNode, useId, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";

import { Button } from "./Button";

type Props = {
  label: ReactNode;
  /** Extensions with dot, e.g. [".pdf", ".docx"]. */
  accept: readonly string[];
  maxBytes: number;
  file: File | null;
  onFile: (file: File | null) => void;
  hint?: ReactNode;
  error?: string | undefined;
  disabled?: boolean;
};

export function formatBytes(bytes: number, locale = "en"): string {
  const units = ["B", "KB", "MB", "GB"];
  let value = bytes;
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit += 1;
  }
  return `${new Intl.NumberFormat(locale, { maximumFractionDigits: unit === 0 ? 0 : 1 }).format(value)} ${units[unit]}`;
}

/** Client-side checks are for UX only — the server validates type, size and content again. */
export function validateFile(file: File, accept: readonly string[], maxBytes: number): "tooLarge" | "wrongType" | null {
  const name = file.name.toLowerCase();
  if (!accept.some((ext) => name.endsWith(ext.toLowerCase()))) return "wrongType";
  if (file.size > maxBytes) return "tooLarge";
  return null;
}

export function FileDropzone({ label, accept, maxBytes, file, onFile, hint, error, disabled }: Props) {
  const { t, i18n } = useTranslation();
  const inputRef = useRef<HTMLInputElement>(null);
  const id = useId();
  const [dragging, setDragging] = useState(false);
  const [localError, setLocalError] = useState<string | null>(null);
  const max = formatBytes(maxBytes, i18n.language);

  const take = (candidate: File | undefined) => {
    if (!candidate) return;
    const problem = validateFile(candidate, accept, maxBytes);
    if (problem === "tooLarge") return setLocalError(t("file.tooLarge", { max }));
    if (problem === "wrongType") return setLocalError(t("file.wrongType", { types: accept.join(", ") }));
    setLocalError(null);
    onFile(candidate);
  };

  const onDrop = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    setDragging(false);
    if (!disabled) take(e.dataTransfer.files[0]);
  };

  const shownError = localError ?? error;

  return (
    <div className="flex flex-col gap-1.5">
      <span id={`${id}-label`} className="text-sm font-medium text-fg">
        {label}
      </span>
      <div
        onDragOver={(e) => {
          e.preventDefault();
          if (!disabled) setDragging(true);
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        className={cn(
          "flex flex-col items-center justify-center gap-2 rounded-[var(--radius-card)] border-2 border-dashed px-6 py-8 text-center",
          "transition-colors duration-[var(--duration-fast-min)]",
          dragging ? "border-primary bg-primary-tint" : "border-line-strong bg-surface",
          shownError && "border-danger",
          disabled && "opacity-60",
        )}
      >
        <FileUp className="size-7 text-muted" aria-hidden="true" />
        <p className="text-sm text-fg">
          {t("file.dropHere")}{" "}
          <Button
            variant="ghost"
            size="sm"
            className="text-primary underline underline-offset-2"
            onClick={() => inputRef.current?.click()}
            disabled={disabled}
            aria-describedby={`${id}-label ${id}-meta`}
          >
            {t("actions.browse")}
          </Button>
        </p>
        <p id={`${id}-meta`} className="text-xs text-muted">
          {accept.join(", ")} · {t("file.maxSize", { max })}
          {hint ? <> · {hint}</> : null}
        </p>
        <input
          ref={inputRef}
          type="file"
          className="sr-only"
          tabIndex={-1}
          aria-hidden="true"
          accept={accept.join(",")}
          onChange={(e) => {
            take(e.target.files?.[0]);
            e.target.value = "";
          }}
        />
      </div>
      {file ? (
        <div className="flex items-center justify-between rounded-[var(--radius-control)] border border-line bg-surface px-3 py-2 text-sm">
          <span className="truncate">
            <span className="sr-only">{t("file.selected")}: </span>
            {file.name} <span className="text-muted">· {formatBytes(file.size, i18n.language)}</span>
          </span>
          <button
            type="button"
            className="rounded p-1 text-muted hover:bg-sunken hover:text-fg"
            onClick={() => onFile(null)}
            aria-label={`${t("actions.remove")}: ${file.name}`}
            disabled={disabled}
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </div>
      ) : null}
      {shownError ? (
        <p role="alert" className="text-xs font-medium text-danger">
          {shownError}
        </p>
      ) : null}
    </div>
  );
}
