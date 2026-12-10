import { X } from "lucide-react";
import { type FormEvent, type ReactNode, useEffect, useId, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { useShake } from "@/lib/motion/useShake";
import { cn } from "@/lib/cn";

import { Button } from "./Button";
import { IconButton } from "./IconButton";
import { Input } from "./Input";

type DialogFrameProps = {
  open: boolean;
  onClose: () => void;
  title: ReactNode;
  description?: ReactNode;
  children?: ReactNode;
  footer?: ReactNode;
  variant: "modal" | "drawer";
  size?: "sm" | "md" | "lg" | "xl";
  /** `false` keeps the dialog open on Esc / backdrop click (e.g. while a request runs). */
  dismissible?: boolean;
};

const MODAL_WIDTH = { sm: "max-w-md", md: "max-w-lg", lg: "max-w-2xl", xl: "max-w-4xl" } as const;
const DRAWER_WIDTH = { sm: "max-w-sm", md: "max-w-md", lg: "max-w-xl", xl: "max-w-3xl" } as const;

/**
 * Native <dialog> + showModal(): the browser makes the page behind inert, traps focus, restores
 * focus on close and handles Esc. We only add styling, the close button and backdrop click.
 */
function DialogFrame({
  open,
  onClose,
  title,
  description,
  children,
  footer,
  variant,
  size = "md",
  dismissible = true,
}: DialogFrameProps) {
  const ref = useRef<HTMLDialogElement>(null);
  const { t } = useTranslation();
  const titleId = useId();
  const descId = useId();

  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) return;
    if (open && !dialog.open) dialog.showModal();
    if (!open && dialog.open) dialog.close();
  }, [open]);

  return (
    // Backdrop click closes; keyboard users close with Esc (native `cancel` event) or the close button.
    // eslint-disable-next-line jsx-a11y/click-events-have-key-events, jsx-a11y/no-noninteractive-element-interactions
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      aria-describedby={description ? descId : undefined}
      onCancel={(e) => {
        e.preventDefault();
        if (dismissible) onClose();
      }}
      onClick={(e) => {
        if (dismissible && e.target === e.currentTarget) onClose();
      }}
      className={cn(
        "border border-line bg-surface p-0 text-fg shadow-high",
        variant === "modal" &&
          cn(
            "m-auto w-[calc(100%-2rem)] rounded-[var(--radius-card)]",
            MODAL_WIDTH[size],
            "open:animate-[dialog-in_var(--duration-medium-min)_var(--ease-entrance)]",
          ),
        variant === "drawer" &&
          cn(
            "my-0 mr-0 ml-auto h-dvh max-h-dvh w-full rounded-l-[var(--radius-card)]",
            DRAWER_WIDTH[size],
            "open:animate-[drawer-in_var(--duration-medium)_var(--ease-entrance)]",
          ),
      )}
    >
      {open ? (
        <div className={cn("flex flex-col", variant === "drawer" ? "h-full" : "max-h-[85dvh]")}>
          <header className="flex items-start justify-between gap-4 border-b border-line px-5 py-4">
            <div className="flex flex-col gap-1">
              <h2 id={titleId} className="text-lg font-semibold">
                {title}
              </h2>
              {description ? (
                <p id={descId} className="text-sm text-muted">
                  {description}
                </p>
              ) : null}
            </div>
            {dismissible ? (
              <IconButton label={t("actions.close")} icon={<X />} size="sm" tooltipSide="bottom" onClick={onClose} />
            ) : null}
          </header>
          <div className="flex-1 overflow-y-auto px-5 py-4">{children}</div>
          {footer ? (
            <footer className="flex flex-wrap justify-end gap-2 border-t border-line px-5 py-3">{footer}</footer>
          ) : null}
        </div>
      ) : null}
    </dialog>
  );
}

export type ModalProps = Omit<DialogFrameProps, "variant">;

export function Modal(props: ModalProps) {
  return <DialogFrame {...props} variant="modal" />;
}

export function Drawer(props: ModalProps) {
  return <DialogFrame {...props} variant="drawer" />;
}

type ConfirmProps = {
  open: boolean;
  onClose: () => void;
  onConfirm: () => void | Promise<void>;
  title: ReactNode;
  message: ReactNode;
  confirmLabel: string;
  tone?: "danger" | "primary";
  /** Very destructive actions: the user must type this word to enable confirmation. */
  requireWord?: string;
  /** Extra content (e.g. a required reason field). */
  children?: ReactNode;
  confirmDisabled?: boolean;
};

export function ConfirmDialog({
  open,
  onClose,
  onConfirm,
  title,
  message,
  confirmLabel,
  tone = "danger",
  requireWord,
  children,
  confirmDisabled,
}: ConfirmProps) {
  const { t } = useTranslation();
  const [typed, setTyped] = useState("");
  const [busy, setBusy] = useState(false);
  const [mismatch, setMismatch] = useState(false);
  const { ref: shakeRef, shake } = useShake<HTMLDivElement>();
  const formId = useId();

  useEffect(() => {
    if (!open) {
      setTyped("");
      setMismatch(false);
      setBusy(false);
    }
  }, [open]);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (requireWord && typed.trim() !== requireWord) {
      setMismatch(true);
      shake();
      return;
    }
    setBusy(true);
    try {
      await onConfirm();
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal
      open={open}
      onClose={onClose}
      title={title}
      size="sm"
      dismissible={!busy}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("actions.cancel")}
          </Button>
          <Button
            type="submit"
            form={formId}
            variant={tone === "danger" ? "danger" : "primary"}
            loading={busy}
            disabled={confirmDisabled}
          >
            {confirmLabel}
          </Button>
        </>
      }
    >
      <form id={formId} onSubmit={submit} className="flex flex-col gap-4">
        <div className="text-sm text-fg">{message}</div>
        {children}
        {requireWord ? (
          <div ref={shakeRef}>
            <Input
              label={t("confirm.typeWord", { word: requireWord })}
              value={typed}
              autoComplete="off"
              onChange={(e) => {
                setTyped(e.target.value);
                setMismatch(false);
              }}
              error={mismatch ? t("confirm.wordMismatch") : undefined}
            />
          </div>
        ) : null}
      </form>
    </Modal>
  );
}
