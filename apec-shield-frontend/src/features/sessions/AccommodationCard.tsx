import "./locales";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Accessibility } from "lucide-react";
import { useEffect, useId, useState } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { NumberInput } from "@/components/ui/NumberInput";
import { Textarea } from "@/components/ui/Input";
import { useToast } from "@/components/ui/Toast";
import { describeError } from "@/lib/errors";

import { ACCOMMODATION_LIMITS, effectiveMinutes, sessionKeys, sessionsApi } from "./api";

const { minMultiplier, maxMultiplier, maxExtraMinutes } = ACCOMMODATION_LIMITS;

/**
 * Admin → student → Accommodations (ТЗ 10 §4): time multiplier ×1.0–×3.0 (a plain range slider with a numeric
 * input beside it, both keyboard-accessible), extra minutes and a private note. Applies to every test.
 */
export function AccommodationCard({ studentId, studentName }: { studentId: string; studentName: string }) {
  const { t } = useTranslation(["sessions", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const sliderId = useId();
  const list = useQuery({ queryKey: sessionKeys.accommodations(), queryFn: sessionsApi.accommodations });
  const current = list.data?.find((a) => a.studentId === studentId) ?? null;

  const [multiplier, setMultiplier] = useState<number>(1);
  const [extra, setExtra] = useState<number | null>(null);
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setMultiplier(current?.timeMultiplier ?? 1);
    setExtra(current?.extraMinutes ?? null);
    setNote(current?.note ?? "");
  }, [current]);

  const empty = multiplier === 1 && !extra;

  const run = async (action: () => Promise<unknown>, done: string) => {
    setBusy(true);
    try {
      await action();
      await queryClient.invalidateQueries({ queryKey: sessionKeys.accommodations() });
      toast.show({ title: done, tone: "success" });
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setBusy(false);
    }
  };

  return (
    <section
      aria-labelledby={`${sliderId}-title`}
      className="flex flex-col gap-4 rounded-[var(--radius-card)] border border-line bg-surface p-4"
    >
      <h3 id={`${sliderId}-title`} className="flex items-center gap-2 text-sm font-semibold text-fg">
        <Accessibility className="size-4 text-primary" aria-hidden="true" />
        {t("sessions:accommodation.title")}
      </h3>
      <p className="text-xs text-muted">{t("sessions:accommodation.description", { name: studentName })}</p>

      <div className="grid items-end gap-4 sm:grid-cols-[minmax(0,1fr)_9rem]">
        <div className="flex flex-col gap-2">
          <label htmlFor={sliderId} className="text-sm font-medium text-fg">
            {t("sessions:accommodation.multiplier")}
          </label>
          <input
            id={sliderId}
            type="range"
            min={minMultiplier}
            max={maxMultiplier}
            step={0.05}
            value={multiplier}
            disabled={busy}
            aria-valuetext={`×${multiplier.toFixed(2)}`}
            onChange={(e) => setMultiplier(Number(e.target.value))}
            className="h-2 w-full cursor-pointer accent-[var(--color-primary)]"
          />
          <span className="flex justify-between text-xs text-muted" aria-hidden="true">
            <span>×1.0</span>
            <span>×2.0</span>
            <span>×3.0</span>
          </span>
        </div>
        <NumberInput
          label={t("sessions:accommodation.multiplierExact")}
          value={multiplier}
          onChange={(n) => setMultiplier(Math.min(maxMultiplier, Math.max(minMultiplier, n ?? 1)))}
          min={minMultiplier}
          max={maxMultiplier}
          step={0.05}
          decimals={2}
          unit="×"
          disabled={busy}
        />
      </div>

      <NumberInput
        label={t("sessions:accommodation.extra")}
        value={extra}
        onChange={setExtra}
        min={0}
        max={maxExtraMinutes}
        step={5}
        unit={t("sessions:minutes")}
        disabled={busy}
      />
      <p className="text-sm text-muted" aria-live="polite">
        {t("sessions:accommodation.example", { total: effectiveMinutes(40, multiplier, extra ?? 0) })}
      </p>
      <Textarea
        label={t("sessions:accommodation.note")}
        hint={t("sessions:accommodation.noteHint")}
        optional
        rows={2}
        maxLength={1000}
        value={note}
        onChange={(e) => setNote(e.target.value)}
        disabled={busy}
      />
      <div className="flex flex-wrap gap-2">
        <Button
          size="sm"
          loading={busy}
          disabled={empty}
          onClick={() =>
            void run(
              () =>
                sessionsApi.saveAccommodation(studentId, {
                  timeMultiplier: multiplier === 1 ? null : Number(multiplier.toFixed(2)),
                  extraMinutes: extra || null,
                  note: note.trim() || null,
                }),
              t("sessions:accommodation.saved"),
            )
          }
        >
          {t("common:actions.save")}
        </Button>
        {current ? (
          <Button
            size="sm"
            variant="ghost"
            disabled={busy}
            onClick={() =>
              void run(() => sessionsApi.deleteAccommodation(studentId), t("sessions:accommodation.removed"))
            }
          >
            {t("sessions:accommodation.remove")}
          </Button>
        ) : null}
      </div>
    </section>
  );
}
