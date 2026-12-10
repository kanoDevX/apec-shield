import { Type } from "lucide-react";
import { useEffect, useId, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";
import { type ExamReading, getExamReading, setExamReading } from "@/lib/preferences";

/** The reading options of one user, kept on this device (`lib/preferences`). */
export function useExamReading(userId: string) {
  const [reading, setReading] = useState<ExamReading>(() => getExamReading(userId));
  const update = (patch: Partial<ExamReading>) =>
    setReading((r) => {
      const next = { ...r, ...patch };
      setExamReading(userId, next);
      return next;
    });
  return [reading, update] as const;
}

/** Data attributes for the exam shell; CSS switches the variables instantly (ТЗ 10 §7). */
export function readingAttributes(r: ExamReading): Record<string, string | undefined> {
  return {
    "data-font-scale": String(r.fontScale),
    "data-high-contrast": r.highContrast ? "" : undefined,
    "data-wide-spacing": r.wideSpacing ? "" : undefined,
    "data-easy-font": r.easyFont ? "" : undefined,
  };
}

/**
 * "Aa" button in the exam header: an in-page popover (no new window, no focus leaving the document), so it never
 * leaves full-screen and never triggers a blur or visibility violation.
 */
export function ReadingMenu({
  value,
  onChange,
}: {
  value: ExamReading;
  onChange: (patch: Partial<ExamReading>) => void;
}) {
  const { t } = useTranslation("exam");
  const [open, setOpen] = useState(false);
  const panelId = useId();
  const root = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!open) return;
    const onDown = (e: PointerEvent) => {
      if (root.current && !root.current.contains(e.target as Node)) setOpen(false);
    };
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        setOpen(false);
        button.current?.focus();
      }
    };
    document.addEventListener("pointerdown", onDown);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onDown);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  const toggle = (label: string, checked: boolean, key: "highContrast" | "wideSpacing" | "easyFont") => (
    <label className="flex cursor-pointer items-center justify-between gap-3 py-1.5 text-sm text-fg">
      {label}
      <input
        type="checkbox"
        role="switch"
        className="size-4 accent-[var(--color-primary)]"
        checked={checked}
        onChange={(e) => onChange({ [key]: e.target.checked })}
      />
    </label>
  );

  return (
    <div ref={root} className="relative">
      <button
        ref={button}
        type="button"
        aria-expanded={open}
        aria-controls={panelId}
        aria-label={t("reading.open")}
        onClick={() => setOpen((o) => !o)}
        className="inline-flex h-9 items-center gap-1 rounded-[var(--radius-control)] border border-line px-2.5 text-sm font-semibold text-fg hover:bg-sunken focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-focus)]"
      >
        <Type className="size-4" aria-hidden="true" />
        Aa
      </button>
      {open ? (
        <div
          id={panelId}
          role="group"
          aria-label={t("reading.title")}
          className="absolute right-0 z-40 mt-2 w-72 rounded-[var(--radius-card)] border border-line bg-surface p-4 shadow-lg"
        >
          <p className="mb-2 text-sm font-semibold text-fg">{t("reading.title")}</p>
          <fieldset className="mb-2">
            <legend className="mb-1 text-xs text-muted">{t("reading.size")}</legend>
            <div className="grid grid-cols-3 gap-1">
              {([100, 125, 150] as const).map((size) => (
                <label
                  key={size}
                  className={cn(
                    "flex cursor-pointer items-center justify-center rounded-[var(--radius-control)] border py-1.5 text-sm font-medium has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-[var(--color-focus)]",
                    value.fontScale === size ? "border-primary bg-primary-tint text-primary" : "border-line text-fg",
                  )}
                >
                  <input
                    type="radio"
                    name={`${panelId}-size`}
                    className="sr-only"
                    checked={value.fontScale === size}
                    onChange={() => onChange({ fontScale: size })}
                  />
                  {size} %
                </label>
              ))}
            </div>
          </fieldset>
          {toggle(t("reading.contrast"), value.highContrast, "highContrast")}
          {toggle(t("reading.spacing"), value.wideSpacing, "wideSpacing")}
          {toggle(t("reading.easyFont"), value.easyFont, "easyFont")}
          <p className="mt-2 text-xs text-muted">{t("reading.note")}</p>
        </div>
      ) : null}
    </div>
  );
}
