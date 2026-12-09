import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { RadioGroup } from "@/components/ui/Choice";
import { Modal } from "@/components/ui/Dialog";
import { Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { useToast } from "@/components/ui/Toast";
import { describeError } from "@/lib/errors";

import { type RestoreMode, resultKeys, resultsApi } from "./api";

export const RESTORE_REASON_MIN = 10;
export const ACTION_REASON_MIN = 5;
export const MAX_EXTRA_MINUTES = 120;

/** Minutes the student will have after a restore (shown before confirming). */
export function restorePreviewMinutes(
  mode: RestoreMode,
  remainingSeconds: number,
  durationMinutes: number,
  extra: number,
) {
  return mode === "ResumeSameAttempt"
    ? Math.max(0, Math.round(remainingSeconds / 60)) + extra
    : durationMinutes + extra;
}

function useInvalidate(testId: string, attemptId: string) {
  const queryClient = useQueryClient();
  return () => {
    void queryClient.invalidateQueries({ queryKey: resultKeys.attempt(attemptId) });
    void queryClient.invalidateQueries({ queryKey: resultKeys.listAll(testId) });
    void queryClient.invalidateQueries({ queryKey: resultKeys.live(testId) });
  };
}

type Base = { open: boolean; onClose: () => void; attemptId: string; testId: string; studentName: string };

/** Restore access to a terminated attempt (prompt 07 §2). Reason is required (10–500 characters). */
export function RestoreDialog({
  open,
  onClose,
  attemptId,
  testId,
  studentName,
  remainingSeconds,
  durationMinutes,
}: Base & { remainingSeconds: number; durationMinutes: number }) {
  const { t } = useTranslation("teacher");
  const toast = useToast();
  const invalidate = useInvalidate(testId, attemptId);
  const [mode, setMode] = useState<RestoreMode>("ResumeSameAttempt");
  const [extra, setExtra] = useState<number | null>(0);
  const [reason, setReason] = useState("");
  const [touched, setTouched] = useState(false);
  const minutes = Math.min(MAX_EXTRA_MINUTES, Math.max(0, Math.round(extra ?? 0)));
  const reasonOk = reason.trim().length >= RESTORE_REASON_MIN;
  const preview = restorePreviewMinutes(mode, remainingSeconds, durationMinutes, minutes);

  const restore = useMutation({
    mutationFn: () => resultsApi.restore(attemptId, { mode, extraMinutes: minutes, reason: reason.trim() }),
    onSuccess: (result) => {
      invalidate();
      toast.show({
        title: t("attempt.restore.done", { name: studentName }),
        description: result.frequentRestores
          ? t("attempt.restore.frequent", { count: result.restoreCount })
          : undefined,
        tone: result.frequentRestores ? "warning" : "success",
      });
      onClose();
    },
    onError: (error) => toast.show({ title: describeError(error).message, tone: "danger" }),
  });

  return (
    <Modal
      open={open}
      onClose={onClose}
      dismissible={!restore.isPending}
      title={t("attempt.restore.title", { name: studentName })}
      footer={
        <>
          <Button variant="ghost" onClick={onClose} disabled={restore.isPending}>
            {t("attempt.cancel")}
          </Button>
          <Button
            loading={restore.isPending}
            onClick={() => {
              setTouched(true);
              if (reasonOk) restore.mutate();
            }}
          >
            {t("attempt.restore.confirm")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <RadioGroup
          legend={t("attempt.restore.mode")}
          name="restore-mode"
          value={mode}
          onChange={setMode}
          options={[
            {
              value: "ResumeSameAttempt",
              label: t("attempt.restore.resume"),
              description: t("attempt.restore.resumeHint", { minutes: Math.round(remainingSeconds / 60) }),
            },
            {
              value: "GrantNewAttempt",
              label: t("attempt.restore.newAttempt"),
              description: t("attempt.restore.newHint"),
            },
          ]}
        />
        <div className="max-w-[12rem]">
          <NumberInput
            label={t("attempt.restore.extra")}
            value={extra}
            onChange={setExtra}
            min={0}
            max={MAX_EXTRA_MINUTES}
            step={1}
            unit={t("attempt.min")}
          />
        </div>
        <Textarea
          label={t("attempt.reason")}
          value={reason}
          rows={3}
          maxLength={500}
          onChange={(e) => setReason(e.target.value)}
          onBlur={() => setTouched(true)}
          hint={t("attempt.reasonHint", { count: RESTORE_REASON_MIN })}
          error={touched && !reasonOk ? t("attempt.reasonShort", { count: RESTORE_REASON_MIN }) : undefined}
          required
        />
        <p
          className="rounded-[var(--radius-control)] bg-brand-50 px-3 py-2 text-sm text-fg dark:bg-primary/10"
          aria-live="polite"
        >
          {t("attempt.restore.preview", { name: studentName, count: preview })}
        </p>
      </div>
    </Modal>
  );
}

/** Add time (one attempt, or everyone when `attemptId` is null) or force-end, both with a reason. */
export function TimeActionDialog({
  open,
  onClose,
  attemptId,
  testId,
  studentName,
  kind,
}: Omit<Base, "attemptId"> & { attemptId: string | null; kind: "addTime" | "forceEnd" }) {
  const { t } = useTranslation("teacher");
  const toast = useToast();
  const invalidate = useInvalidate(testId, attemptId ?? "");
  const [minutes, setMinutes] = useState<number | null>(5);
  const [reason, setReason] = useState("");
  const [touched, setTouched] = useState(false);
  const reasonOk = reason.trim().length >= ACTION_REASON_MIN;
  const minutesOk = kind === "forceEnd" || ((minutes ?? 0) >= 1 && (minutes ?? 0) <= MAX_EXTRA_MINUTES);

  const action = useMutation({
    mutationFn: async () => {
      const m = Math.round(minutes ?? 0);
      if (kind === "forceEnd") return resultsApi.forceEnd(attemptId ?? "", reason.trim());
      if (attemptId) return resultsApi.addTime(attemptId, m, reason.trim());
      return resultsApi.addTimeAll(testId, m, reason.trim());
    },
    onSuccess: (result) => {
      invalidate();
      const adjusted = (result as { adjusted?: number }).adjusted;
      toast.show({
        title:
          kind === "forceEnd"
            ? t("attempt.forceEnd.done", { name: studentName })
            : adjusted !== undefined
              ? t("live.addTimeAllDone", { count: adjusted })
              : t("attempt.addTime.done", { name: studentName, count: Math.round(minutes ?? 0) }),
        tone: "success",
      });
      onClose();
    },
    onError: (error) => toast.show({ title: describeError(error).message, tone: "danger" }),
  });

  const prefix = kind === "forceEnd" ? "attempt.forceEnd" : attemptId ? "attempt.addTime" : "live.addTimeAll";
  return (
    <Modal
      open={open}
      onClose={onClose}
      dismissible={!action.isPending}
      size="sm"
      title={t(`${prefix}.title` as "attempt.addTime.title", { name: studentName })}
      footer={
        <>
          <Button variant="ghost" onClick={onClose} disabled={action.isPending}>
            {t("attempt.cancel")}
          </Button>
          <Button
            variant={kind === "forceEnd" ? "danger" : "primary"}
            loading={action.isPending}
            onClick={() => {
              setTouched(true);
              if (reasonOk && minutesOk) action.mutate();
            }}
          >
            {t(`${prefix}.confirm` as "attempt.addTime.confirm")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {kind === "forceEnd" ? (
          <p className="text-sm text-fg">{t("attempt.forceEnd.text")}</p>
        ) : (
          <div className="max-w-[12rem]">
            <NumberInput
              label={t("attempt.addTime.minutes")}
              value={minutes}
              onChange={setMinutes}
              min={1}
              max={MAX_EXTRA_MINUTES}
              step={1}
              unit={t("attempt.min")}
              error={touched && !minutesOk ? t("attempt.addTime.range") : undefined}
            />
          </div>
        )}
        <Textarea
          label={t("attempt.reason")}
          value={reason}
          rows={3}
          maxLength={500}
          onChange={(e) => setReason(e.target.value)}
          onBlur={() => setTouched(true)}
          error={touched && !reasonOk ? t("attempt.reasonShort", { count: ACTION_REASON_MIN }) : undefined}
          required
        />
      </div>
    </Modal>
  );
}
