import { Bold, Code, Italic, List, ListOrdered, Subscript, Superscript, Table, Underline } from "lucide-react";
import { type ClipboardEvent, type ReactNode, useEffect, useRef } from "react";
import { useTranslation } from "react-i18next";

import { Field } from "@/components/ui/Field";
import { cn } from "@/lib/cn";
import { escapeHtml, sanitizeLegalHtml, sanitizeRichText } from "@/lib/sanitize";

type Props = {
  label: ReactNode;
  value: string;
  onChange: (html: string) => void;
  hint?: ReactNode;
  error?: string | undefined;
  required?: boolean;
  disabled?: boolean;
  /** Extra toolbar buttons (e.g. "Insert blank"). */
  extraTools?: ReactNode;
  minHeight?: "sm" | "md";
  /** Lets the parent insert text at the caret ("Insert blank"). */
  editorRef?: (api: RichTextApi | null) => void;
};

export type RichTextApi = { insertText: (text: string) => void; focus: () => void };

type Tool = { key: string; icon: ReactNode; run: () => void };

/**
 * Small WYSIWYG editor limited to the backend allow-list. There is no raw HTML mode: pasted and typed
 * content is always run through DOMPurify with the same allow-list, so scripts never reach the DOM.
 */
export function RichTextEditor({
  label,
  value,
  onChange,
  hint,
  error,
  required,
  disabled,
  extraTools,
  minHeight = "md",
  editorRef,
}: Props) {
  const { t } = useTranslation();
  const ref = useRef<HTMLDivElement>(null);
  const lastEmitted = useRef<string | null>(null);

  // External value changes (load, reload after conflict) replace the content; our own echo does not,
  // so the caret stays where it is while typing.
  useEffect(() => {
    const el = ref.current;
    if (!el || value === lastEmitted.current) return;
    el.innerHTML = sanitizeRichText(value);
    lastEmitted.current = value;
  }, [value]);

  const emit = () => {
    const el = ref.current;
    if (!el) return;
    const clean = sanitizeRichText(el.innerHTML);
    lastEmitted.current = clean;
    onChange(clean);
  };

  const insertHtml = (html: string) => {
    ref.current?.focus();
    document.execCommand("insertHTML", false, sanitizeRichText(html));
    emit();
  };

  useEffect(() => {
    if (!editorRef) return;
    editorRef({
      insertText: (text) => insertHtml(escapeHtml(text)),
      focus: () => ref.current?.focus(),
    });
    return () => editorRef(null);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- registered once per mount
  }, []);

  const command = (name: string) => () => {
    ref.current?.focus();
    document.execCommand(name, false);
    emit();
  };

  const tools: Tool[] = [
    { key: "bold", icon: <Bold className="size-4" aria-hidden="true" />, run: command("bold") },
    { key: "italic", icon: <Italic className="size-4" aria-hidden="true" />, run: command("italic") },
    { key: "underline", icon: <Underline className="size-4" aria-hidden="true" />, run: command("underline") },
    { key: "subscript", icon: <Subscript className="size-4" aria-hidden="true" />, run: command("subscript") },
    { key: "superscript", icon: <Superscript className="size-4" aria-hidden="true" />, run: command("superscript") },
    { key: "bulletList", icon: <List className="size-4" aria-hidden="true" />, run: command("insertUnorderedList") },
    {
      key: "numberedList",
      icon: <ListOrdered className="size-4" aria-hidden="true" />,
      run: command("insertOrderedList"),
    },
    {
      key: "code",
      icon: <Code className="size-4" aria-hidden="true" />,
      run: () => {
        const selected = window.getSelection()?.toString() ?? "";
        insertHtml(`<code>${escapeHtml(selected || "code")}</code>`);
      },
    },
    {
      key: "table",
      icon: <Table className="size-4" aria-hidden="true" />,
      run: () =>
        insertHtml(
          "<table><tbody><tr><td>&nbsp;</td><td>&nbsp;</td></tr><tr><td>&nbsp;</td><td>&nbsp;</td></tr></tbody></table><p><br></p>",
        ),
    },
  ];

  const onPaste = (e: ClipboardEvent<HTMLDivElement>) => {
    e.preventDefault();
    const html = e.clipboardData.getData("text/html");
    const text = e.clipboardData.getData("text/plain");
    insertHtml(html ? html : escapeHtml(text).replace(/\r?\n/g, "<br>"));
  };

  return (
    <Field label={label} hint={hint} error={error} required={required}>
      {(a11y) => (
        <div
          className={cn(
            "rounded-[var(--radius-control)] border border-line-strong bg-surface focus-within:border-primary focus-within:ring-2 focus-within:ring-primary/30",
            error && "border-danger",
            disabled && "bg-sunken",
          )}
        >
          {disabled ? null : (
            <div
              role="toolbar"
              aria-label={t("editor.toolbar")}
              className="flex flex-wrap items-center gap-0.5 border-b border-line px-1.5 py-1"
            >
              {tools.map((tool) => (
                <button
                  key={tool.key}
                  type="button"
                  title={t(`editor.tools.${tool.key}` as never)}
                  aria-label={t(`editor.tools.${tool.key}` as never)}
                  // Keeps the selection in the editor while clicking the toolbar.
                  onMouseDown={(e) => e.preventDefault()}
                  onClick={tool.run}
                  className="inline-flex size-8 items-center justify-center rounded-[var(--radius-control)] text-muted hover:bg-sunken hover:text-fg"
                >
                  {tool.icon}
                </button>
              ))}
              {extraTools ? (
                <span className="ml-1 flex items-center gap-1 border-l border-line pl-1.5">{extraTools}</span>
              ) : null}
            </div>
          )}
          <div
            ref={ref}
            {...a11y}
            role="textbox"
            aria-multiline="true"
            aria-label={typeof label === "string" ? label : undefined}
            contentEditable={!disabled}
            suppressContentEditableWarning
            tabIndex={0}
            onInput={emit}
            onBlur={emit}
            onPaste={onPaste}
            onDrop={(e) => e.preventDefault()}
            className={cn(
              "rich-text px-3 py-2 text-sm text-fg outline-none",
              minHeight === "md" ? "min-h-28" : "min-h-16",
            )}
          />
        </div>
      )}
    </Field>
  );
}

/** Renders stored question HTML (always sanitised again on the way in). */
export function RichText({
  html,
  className,
  variant = "question",
}: {
  html: string;
  className?: string;
  /** "legal" keeps headings and https/mailto links (legal documents); questions keep the strict list. */
  variant?: "question" | "legal";
}) {
  const clean = variant === "legal" ? sanitizeLegalHtml(html) : sanitizeRichText(html);
  return <div className={cn("rich-text", className)} dangerouslySetInnerHTML={{ __html: clean }} />;
}
