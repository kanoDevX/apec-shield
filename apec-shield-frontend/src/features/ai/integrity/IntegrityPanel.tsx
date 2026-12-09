import { useQueryClient } from "@tanstack/react-query";
import { ChevronDown, Info, RefreshCw, ShieldAlert, ShieldCheck, TriangleAlert } from "lucide-react";
import { useEffect, useId, useState } from "react";
import { useTranslation } from "react-i18next";

import { RiskBadge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Modal } from "@/components/ui/Dialog";
import { Textarea } from "@/components/ui/Input";
import { useToast } from "@/components/ui/Toast";
import { useFormatDateTime } from "@/features/shared/hooks";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";

import "../locales";
import { aiApi, aiKeys, type IntegrityReport, parseSignals, type RiskLevel, type Signal } from "../api";
import { useJobPolling } from "../useJobPolling";
import { evidenceText, signalHelp, signalTitle } from "./signals";

/** "This is an automatic hint, not proof…": always visible, never collapsed. */
export function IntegrityDisclaimer() {
  const { t } = useTranslation("ai");
  return (
    <p
      role="note"
      className="flex items-start gap-2 rounded-[var(--radius-control)] border border-info/40 bg-info-tint px-3 py-2 text-sm text-fg"
    >
      <Info className="mt-0.5 size-4 shrink-0 text-info" aria-hidden="true" />
      {t("integrity.disclaimer")}
    </p>
  );
}

const GAUGE_COLOR: Record<RiskLevel, string> = {
  Low: "var(--color-success)",
  Medium: "var(--color-warning)",
  High: "var(--color-danger)",
};

/** Static half-circle gauge 0–100 (no animation, ТЗ 05). */
export function RiskGauge({ score, level }: { score: number; level: RiskLevel }) {
  const { t } = useTranslation("ai");
  const clamped = Math.max(0, Math.min(100, Math.round(score)));
  const length = Math.PI * 40;
  return (
    <figure className="flex flex-col items-center" aria-label={t("integrity.gaugeLabel", { score: clamped })}>
      <svg viewBox="0 0 100 56" className="w-40" role="img" aria-hidden="true">
        <path
          d="M10 50 A40 40 0 0 1 90 50"
          fill="none"
          stroke="var(--color-sunken)"
          strokeWidth="10"
          strokeLinecap="round"
        />
        <path
          d="M10 50 A40 40 0 0 1 90 50"
          fill="none"
          stroke={GAUGE_COLOR[level]}
          strokeWidth="10"
          strokeLinecap="round"
          strokeDasharray={`${(clamped / 100) * length} ${length}`}
        />
      </svg>
      <figcaption className="-mt-6 text-2xl font-semibold tabular-nums">{clamped}</figcaption>
      <span className="text-xs text-muted">{t("integrity.outOf")}</span>
    </figure>
  );
}

function SignalRow({
  signal,
  onQuestion,
}: {
  signal: Signal;
  onQuestion?: ((questionId: string) => void) | undefined;
}) {
  const { t } = useTranslation(["ai", "common"]);
  const [open, setOpen] = useState(false);
  const panelId = useId();
  const Icon = signal.severity === "High" ? ShieldAlert : signal.severity === "Medium" ? TriangleAlert : ShieldCheck;
  const evidence = evidenceText(signal);
  const help = signalHelp(signal.code);
  return (
    <li className="rounded-[var(--radius-control)] border border-line">
      <button
        type="button"
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => setOpen((v) => !v)}
        className="flex w-full items-start gap-3 px-3 py-2 text-left"
      >
        <Icon
          className={cn(
            "mt-0.5 size-4 shrink-0",
            signal.severity === "High" ? "text-danger" : signal.severity === "Medium" ? "text-warning" : "text-success",
          )}
          aria-hidden="true"
        />
        <span className="flex flex-1 flex-col gap-0.5">
          <span className="text-sm font-medium text-fg">{signalTitle(signal.code)}</span>
          {evidence ? <span className="text-sm text-muted">{evidence}</span> : null}
        </span>
        <RiskBadge level={signal.severity} />
        <ChevronDown
          className={cn(
            "mt-0.5 size-4 shrink-0 text-muted transition-transform duration-[var(--duration-medium)]",
            open && "rotate-180",
          )}
          aria-hidden="true"
        />
      </button>
      <div
        id={panelId}
        className={cn(
          "grid transition-[grid-template-rows] duration-[var(--duration-medium)] ease-[var(--ease-standard)]",
          open ? "grid-rows-[1fr]" : "grid-rows-[0fr]",
        )}
        hidden={!open}
      >
        <div className="overflow-hidden">
          <div className="flex flex-col gap-2 border-t border-line px-3 py-2 text-sm">
            {help ? <p className="text-fg">{help}</p> : null}
            {signal.questionIds.length > 0 && onQuestion ? (
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-muted">{t("ai:integrity.questions")}</span>
                {signal.questionIds.map((id, i) => (
                  <Button key={id} size="sm" variant="ghost" onClick={() => onQuestion(id)}>
                    {t("ai:integrity.showQuestion", { number: i + 1 })}
                  </Button>
                ))}
              </div>
            ) : null}
          </div>
        </div>
      </div>
    </li>
  );
}

type Props = {
  attemptId: string;
  report: IntegrityReport | null;
  /** Highlights the question on the timing chart (attempt detail, prompt 07). */
  onQuestion?: (questionId: string) => void;
};

/** Attempt integrity panel: gauge, level, summary, signals, teacher verdict, re-run. */
export function IntegrityPanel({ attemptId, report, onQuestion }: Props) {
  const { t } = useTranslation(["ai", "common"]);
  const toast = useToast();
  const format = useFormatDateTime();
  const queryClient = useQueryClient();
  const [jobId, setJobId] = useState<string | null>(null);
  const [starting, setStarting] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [note, setNote] = useState("");
  const [saving, setSaving] = useState<"Cleared" | "Confirmed" | null>(null);
  const { state } = useJobPolling(jobId);

  useEffect(() => {
    if (state.kind === "done" || state.kind === "failed") {
      setJobId(null);
      void queryClient.invalidateQueries({ queryKey: aiKeys.attempt(attemptId) });
      if (state.kind === "failed") toast.show({ title: t("ai:integrity.rerunFailed"), tone: "danger" });
    }
  }, [state, attemptId, queryClient, toast, t]);

  const rerun = async () => {
    setStarting(true);
    try {
      const { jobId: id } = await aiApi.analyseAttempt(attemptId);
      setJobId(id);
    } catch (error) {
      toast.show({ title: describeError(error).message, tone: "danger" });
    } finally {
      setStarting(false);
    }
  };

  const setVerdict = async (verdict: "Cleared" | "Confirmed", text: string | null) => {
    setSaving(verdict);
    try {
      await aiApi.verdict(attemptId, verdict, text);
      toast.show({ title: t(`ai:integrity.verdictSaved.${verdict}`), tone: "success" });
      setConfirming(false);
      setNote("");
      await queryClient.invalidateQueries({ queryKey: aiKeys.attempt(attemptId) });
    } catch (error) {
      toast.show({ title: describeError(error).message, tone: "danger" });
    } finally {
      setSaving(null);
    }
  };

  const analysing = jobId !== null;
  const signals = report ? parseSignals(report.signalsJson) : [];

  return (
    <section aria-labelledby="integrity-title" className="card flex flex-col gap-4 p-5">
      <div className="flex flex-wrap items-center gap-3">
        <h2 id="integrity-title" className="text-base font-semibold">
          {t("ai:integrity.title")}
        </h2>
        <RiskBadge level={analysing ? "Pending" : (report?.riskLevel ?? "NotAnalysed")} />
        <Button
          size="sm"
          variant="ghost"
          className="ml-auto"
          leftIcon={<RefreshCw className={cn("size-4", analysing && "animate-spin")} aria-hidden="true" />}
          loading={starting}
          disabled={analysing}
          onClick={() => void rerun()}
        >
          {report ? t("ai:integrity.rerun") : t("ai:integrity.run")}
        </Button>
      </div>
      <IntegrityDisclaimer />
      {report ? (
        <>
          <div className="flex flex-col gap-4 sm:flex-row sm:items-center">
            <RiskGauge score={report.riskScore} level={report.riskLevel} />
            <div className="flex flex-1 flex-col gap-1">
              {/* AI text: rendered as plain text only. */}
              <p className="whitespace-pre-line text-sm text-fg">{report.summaryText}</p>
              <p className="text-xs text-muted">
                {t("ai:integrity.generated", { date: format.dateTime(report.generatedAt) })}
              </p>
            </div>
          </div>
          {signals.length > 0 ? (
            <ul className="flex flex-col gap-2" aria-label={t("ai:integrity.signals")}>
              {signals.map((s, i) => (
                <SignalRow key={`${s.code}-${i}`} signal={s} onQuestion={onQuestion} />
              ))}
            </ul>
          ) : (
            <p className="text-sm text-muted">{t("ai:integrity.noSignals")}</p>
          )}
          <div className="flex flex-col gap-2 border-t border-line pt-4">
            {report.verdict !== "None" ? (
              <p className="text-sm">
                <span className="font-medium">{t(`ai:integrity.verdict.${report.verdict}`)}</span>
                {report.reviewedAt ? <span className="text-muted"> · {format.dateTime(report.reviewedAt)}</span> : null}
                {report.teacherNote ? (
                  <span className="mt-1 block whitespace-pre-line text-muted">{report.teacherNote}</span>
                ) : null}
              </p>
            ) : null}
            <div className="flex flex-wrap gap-2">
              <Button
                variant="secondary"
                leftIcon={<ShieldCheck className="size-4" aria-hidden="true" />}
                loading={saving === "Cleared"}
                disabled={report.verdict === "Cleared"}
                onClick={() => void setVerdict("Cleared", null)}
              >
                {t("ai:integrity.clear")}
              </Button>
              <Button
                variant="danger"
                leftIcon={<ShieldAlert className="size-4" aria-hidden="true" />}
                disabled={report.verdict === "Confirmed"}
                onClick={() => setConfirming(true)}
              >
                {t("ai:integrity.confirm")}
              </Button>
            </div>
          </div>
        </>
      ) : (
        <p className="text-sm text-muted">{analysing ? t("ai:integrity.analysing") : t("ai:integrity.notAnalysed")}</p>
      )}
      <Modal
        open={confirming}
        onClose={() => setConfirming(false)}
        size="sm"
        title={t("ai:integrity.confirmTitle")}
        description={t("ai:integrity.confirmText")}
        footer={
          <>
            <Button variant="secondary" onClick={() => setConfirming(false)}>
              {t("common:actions.cancel")}
            </Button>
            <Button
              variant="danger"
              loading={saving === "Confirmed"}
              disabled={note.trim().length < 5}
              onClick={() => void setVerdict("Confirmed", note.trim())}
            >
              {t("ai:integrity.confirm")}
            </Button>
          </>
        }
      >
        <Textarea
          label={t("ai:integrity.note")}
          hint={t("ai:integrity.noteHint")}
          required
          rows={3}
          maxLength={2000}
          value={note}
          onChange={(e) => setNote(e.target.value)}
        />
      </Modal>
    </section>
  );
}
