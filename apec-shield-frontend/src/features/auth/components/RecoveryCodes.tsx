import { Copy, Download } from "lucide-react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { useToast } from "@/components/ui/Toast";

/** Recovery codes shown once after MFA enrollment: mono, two columns, copy/download (secondary). */
export function RecoveryCodes({ codes, userName }: { codes: readonly string[]; userName: string }) {
  const { t } = useTranslation(["auth", "common", "errors"]);
  const toast = useToast();
  const text = `${t("auth:enroll.fileHeader", { userName })}\n\n${codes.join("\n")}\n`;

  const download = () => {
    // Built in memory and never sent anywhere; the object URL is revoked right away.
    const url = URL.createObjectURL(new Blob([text], { type: "text/plain;charset=utf-8" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = `apec-shield-recovery-${userName}.txt`;
    link.click();
    window.setTimeout(() => URL.revokeObjectURL(url), 0);
  };

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(codes.join("\n"));
      toast.show({ title: t("common:actions.copied"), tone: "success" });
    } catch {
      toast.show({ title: t("errors:generic"), tone: "danger" });
    }
  };

  return (
    <div className="flex flex-col gap-3">
      <ol className="grid grid-cols-2 gap-x-6 gap-y-2 rounded-[var(--radius-control)] border border-line bg-sunken px-4 py-3 font-mono text-sm tabular">
        {codes.map((code) => (
          <li key={code} className="select-all">
            {code}
          </li>
        ))}
      </ol>
      <div className="flex flex-wrap gap-2">
        <Button type="button" variant="secondary" size="sm" onClick={download}>
          <Download className="size-4" aria-hidden="true" />
          {t("auth:enroll.download")}
        </Button>
        <Button type="button" variant="secondary" size="sm" onClick={() => void copy()}>
          <Copy className="size-4" aria-hidden="true" />
          {t("auth:enroll.copyAll")}
        </Button>
      </div>
    </div>
  );
}
