import { Sparkles } from "lucide-react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/States";
import { describeError } from "@/lib/errors";
import { i18n } from "@/lib/i18n";
import { useScrambleSwap } from "@/lib/motion/useScrambleSwap";

import "../locales";
import type { useJobPolling } from "../useJobPolling";

/** "AI" pill: icon + text, never colour alone (ТЗ 09). */
export function AiBadge({ className }: { className?: string }) {
  const { t } = useTranslation("ai");
  return (
    <Badge tone="brand" icon={Sparkles} {...(className ? { className } : {})}>
      {t("tools.aiBadge")}
    </Badge>
  );
}

const errorText = (code: string | null, fallback: string) =>
  code && i18n.exists(`errors:codes.${code}`) ? i18n.t(`errors:codes.${code}` as never) : fallback;

/** Waiting / failed / timed-out states of an AI job, shared by the generate, translate and quality tools. */
export function JobProgress({
  state,
  line,
  onRetry,
  onCancel,
}: {
  state: ReturnType<typeof useJobPolling>["state"];
  line: string;
  onRetry: () => void;
  onCancel: () => void;
}) {
  const { t } = useTranslation(["ai", "common"]);
  const lineRef = useScrambleSwap<HTMLParagraphElement>(state.kind === "waiting" ? line : "");
  return (
    <Card>
      <div className="flex flex-col gap-4">
        {state.kind === "waiting" ? (
          <>
            <div className="h-1.5 w-full overflow-hidden rounded-full bg-sunken" aria-hidden="true">
              <div className="h-full w-1/3 animate-[indeterminate_1.6s_var(--ease-standard)_infinite] rounded-full bg-primary" />
            </div>
            <p ref={lineRef} role="status" aria-live="polite" className="font-mono text-sm text-muted">
              {line}
            </p>
            <p className="text-sm text-muted">{t("ai:import.waitHint")}</p>
            <Button variant="secondary" className="self-start" onClick={onCancel}>
              {t("ai:import.stopWaiting")}
            </Button>
          </>
        ) : null}
        {state.kind === "failed" ? (
          <div role="alert" className="flex flex-col gap-3">
            <p className="text-sm text-danger">{errorText(state.job.errorCode, t("ai:import.failed"))}</p>
            <Button variant="secondary" className="self-start" onClick={onCancel}>
              {t("ai:import.tryAnother")}
            </Button>
          </div>
        ) : null}
        {state.kind === "timeout" || state.kind === "error" ? (
          <div role="alert" className="flex flex-col gap-3">
            <p className="text-sm text-fg">
              {state.kind === "timeout" ? t("ai:import.timeout") : describeError(state.error).message}
            </p>
            <div className="flex gap-2">
              <Button onClick={onRetry}>{t("ai:import.keepWaiting")}</Button>
              <Button variant="secondary" onClick={onCancel}>
                {t("ai:import.tryAnother")}
              </Button>
            </div>
          </div>
        ) : null}
      </div>
    </Card>
  );
}
