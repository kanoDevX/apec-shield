import { AlertTriangle, Printer } from "lucide-react";
import { createPortal } from "react-dom";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { Modal } from "@/components/ui/Dialog";

import { CopyButton } from "../shared";

export type Credentials = { fullName: string; userName: string; temporaryPassword: string };

function Row({ label, value, copyLabel }: { label: string; value: string; copyLabel: string }) {
  return (
    <div className="flex items-center justify-between gap-3 rounded-[var(--radius-control)] border border-line bg-sunken/50 px-3 py-2">
      <div className="flex min-w-0 flex-col">
        <span className="text-xs text-muted">{label}</span>
        <span className="truncate font-mono text-lg font-semibold tracking-wide select-all">{value}</span>
      </div>
      <CopyButton value={value} label={copyLabel} />
    </div>
  );
}

/**
 * One-time credentials (create / reset password). The password exists only in the caller's state:
 * closing the panel calls `onClose`, which must drop it. "Print slip" prints a single slip.
 */
export function CredentialsPanel({
  credentials,
  title,
  onClose,
}: {
  credentials: Credentials | null;
  title: string;
  onClose: () => void;
}) {
  const { t } = useTranslation("admin");
  const address = window.location.origin;

  return (
    <Modal
      open={!!credentials}
      onClose={onClose}
      dismissible={false}
      title={title}
      description={credentials ? t("credentials.for", { name: credentials.fullName }) : undefined}
      footer={
        <>
          <Button
            variant="secondary"
            leftIcon={<Printer className="size-4" aria-hidden="true" />}
            onClick={() => window.print()}
          >
            {t("credentials.print")}
          </Button>
          <Button onClick={onClose}>{t("credentials.done")}</Button>
        </>
      }
    >
      {credentials ? (
        <div className="flex flex-col gap-3">
          <p
            role="note"
            className="flex items-start gap-2 rounded-[var(--radius-control)] bg-warning-tint px-3 py-2 text-sm text-warning"
          >
            <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
            {t("credentials.notice")}
          </p>
          <Row label={t("credentials.login")} value={credentials.userName} copyLabel={t("credentials.copyLogin")} />
          <Row
            label={t("credentials.password")}
            value={credentials.temporaryPassword}
            copyLabel={t("credentials.copyPassword")}
          />
          {createPortal(
            <div className="print-root">
              <div className="mx-auto max-w-[90mm] border border-dashed border-black p-[6mm] font-sans text-[11pt]">
                <p className="font-bold">{t("credentials.slipTitle")}</p>
                <p className="mt-[2mm]">{credentials.fullName}</p>
                <dl className="mt-[3mm] grid grid-cols-[max-content_1fr] gap-x-[4mm] gap-y-[1mm]">
                  <dt>{t("credentials.slipAddress")}</dt>
                  <dd className="font-mono">{address}</dd>
                  <dt>{t("credentials.login")}</dt>
                  <dd className="font-mono font-bold">{credentials.userName}</dd>
                  <dt>{t("credentials.password")}</dt>
                  <dd className="font-mono font-bold">{credentials.temporaryPassword}</dd>
                </dl>
                <p className="mt-[3mm] text-[9pt]">{t("credentials.slipInstruction")}</p>
              </div>
            </div>,
            document.body,
          )}
        </div>
      ) : null}
    </Modal>
  );
}
