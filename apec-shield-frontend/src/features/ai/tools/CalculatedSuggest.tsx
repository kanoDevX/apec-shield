import { Sparkles } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import "@/features/bank/locales";
import type { QuestionDraft } from "@/features/teacher/builder/questionModel";
import { toDefinition } from "@/features/teacher/builder/calculatedModel";
import { describeError } from "@/lib/errors";
import { richTextToPlain } from "@/lib/sanitize";

import "../locales";
import { aiApi, parseCalculatedProposal } from "../api";
import { safeQuestionHtml } from "../importModel";
import { warningText } from "../import/ReviewScreen";
import { useJobPolling } from "../useJobPolling";
import { AiBadge } from "./shared";

/** "Suggest variables with AI" on a saved Numeric question: turns it into a calculated one after review. */
export function CalculatedSuggest({
  questionId,
  onApply,
}: {
  questionId: string;
  onApply: (patch: Partial<QuestionDraft>) => void;
}) {
  const { t } = useTranslation(["bank", "ai"]);
  const [jobId, setJobId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { state, stop } = useJobPolling(jobId);
  const proposal = state.kind === "done" ? parseCalculatedProposal(state.job.result) : null;

  const start = async () => {
    setBusy(true);
    setError(null);
    try {
      setJobId((await aiApi.calculatedVariants(questionId)).jobId);
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const close = () => {
    stop();
    setJobId(null);
  };

  if (proposal && proposal.answerKey) {
    const def = toDefinition(proposal.answerKey);
    return (
      <section
        aria-label={t("bank:calc.aiReady")}
        className="flex animate-[rise-in_var(--duration-medium)_var(--ease-entrance)_both] flex-col gap-3 rounded-[var(--radius-card)] border border-primary/40 bg-brand-50/60 p-4 dark:bg-primary/10"
      >
        <h3 className="flex items-center gap-2 text-sm font-semibold">
          {t("bank:calc.aiReady")} <AiBadge />
        </h3>
        <p className="text-sm">{richTextToPlain(proposal.text)}</p>
        <p className="font-mono text-sm">{def.variables.map((v) => `${v.name} ∈ [${v.min}; ${v.max}]`).join(" · ")}</p>
        <p className="font-mono text-sm text-primary">= {def.formula}</p>
        {proposal.warnings.length > 0 ? (
          <ul className="text-sm text-warning">
            {proposal.warnings.map((w) => (
              <li key={w}>{warningText(w)}</li>
            ))}
          </ul>
        ) : null}
        <div className="flex gap-2">
          <Button
            size="sm"
            onClick={() => {
              onApply({
                type: "Calculated",
                text: safeQuestionHtml(proposal.text),
                rawKey: proposal.answerKey,
                ...(proposal.explanation ? { explanation: richTextToPlain(proposal.explanation) } : {}),
              });
              close();
            }}
          >
            {t("bank:calc.aiApply")}
          </Button>
          <Button size="sm" variant="secondary" onClick={close}>
            {t("bank:calc.aiDiscard")}
          </Button>
        </div>
      </section>
    );
  }

  const failed =
    state.kind === "failed" ||
    state.kind === "timeout" ||
    state.kind === "error" ||
    (state.kind === "done" && !proposal?.answerKey);
  return (
    <div className="flex flex-wrap items-center gap-3 rounded-[var(--radius-control)] border border-dashed border-line px-3 py-2">
      <Button
        size="sm"
        variant="secondary"
        loading={busy || state.kind === "waiting"}
        leftIcon={<Sparkles className="size-4" aria-hidden="true" />}
        onClick={() => void start()}
      >
        {t("bank:calc.aiSuggest")}
      </Button>
      <span className="flex-1 text-xs text-muted" role="status" aria-live="polite">
        {state.kind === "waiting"
          ? t("bank:calc.aiWorking")
          : failed
            ? t("bank:calc.aiFailed")
            : (error ?? t("bank:calc.aiSuggestHint"))}
      </span>
    </div>
  );
}
