import "./locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { MessageSquareWarning } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Modal } from "@/components/ui/Dialog";
import { Textarea } from "@/components/ui/Input";
import { useToast } from "@/components/ui/Toast";
import { studentKeys } from "@/features/student/api";
import { describeError, fieldErrorMessage } from "@/lib/errors";
import { isApiError } from "@/lib/api";

import { appealDaysLeft, APPEAL_TEXT_MAX, recordKeys, recordsApi, type StudentAppeal } from "./api";
import { APPEAL_TONE } from "./appealTone";

const MIN_TEXT = 20;

/** The student's appeals of one attempt (one request for the whole review). */
export function useMyAppeals(attemptId: string, enabled: boolean) {
  return useQuery({
    queryKey: recordKeys.myAppeals(attemptId),
    queryFn: () => recordsApi.myAppeals(attemptId),
    enabled,
  });
}

/**
 * Per-question appeal control in the student's review (ТЗ 11 §3): a status chip for an existing appeal, otherwise
 * "Appeal this question" while the window is open.
 */
export function QuestionAppeal({
  attemptId,
  questionId,
  position,
  closesAt,
  appeals,
}: {
  attemptId: string;
  questionId: string;
  position: number;
  closesAt: string | null;
  appeals: readonly StudentAppeal[];
}) {
  const { t } = useTranslation("records");
  const [open, setOpen] = useState(false);
  const mine = appeals
    .filter((a) => a.questionId === questionId)
    .sort((a, b) => b.createdAt.localeCompare(a.createdAt))[0];
  const daysLeft = closesAt ? appealDaysLeft(closesAt) : 0;

  if (mine) {
    return (
      <div className="mt-3 flex flex-col gap-1 text-sm">
        <Badge tone={APPEAL_TONE[mine.status]} icon={MessageSquareWarning} className="self-start">
          {t(`appeals.mine.${mine.status}`)}
        </Badge>
        {mine.status !== "Open" &&
        mine.pointsBefore !== null &&
        mine.pointsAfter !== null &&
        mine.pointsAfter !== mine.pointsBefore ? (
          <span className="text-muted">
            {t("appeals.points", { before: mine.pointsBefore, after: mine.pointsAfter })}
          </span>
        ) : null}
        {mine.reply ? (
          <p className="text-fg">
            <span className="font-medium">{t("appeals.teacherReply")}: </span>
            {mine.reply}
          </p>
        ) : null}
      </div>
    );
  }
  if (!closesAt || daysLeft <= 0) return null;
  return (
    <div className="mt-3">
      <Button
        variant="ghost"
        size="sm"
        leftIcon={<MessageSquareWarning className="size-4" aria-hidden="true" />}
        onClick={() => setOpen(true)}
      >
        {t("appeals.appealThis")}
      </Button>
      {open ? (
        <AppealDialog
          attemptId={attemptId}
          questionId={questionId}
          position={position}
          daysLeft={daysLeft}
          onClose={() => setOpen(false)}
        />
      ) : null}
    </div>
  );
}

function AppealDialog({
  attemptId,
  questionId,
  position,
  daysLeft,
  onClose,
}: {
  attemptId: string;
  questionId: string;
  position: number;
  daysLeft: number;
  onClose: () => void;
}) {
  const { t } = useTranslation(["records", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [text, setText] = useState("");
  const [error, setError] = useState<string | null>(null);
  const length = text.trim().length;
  const send = useMutation({
    mutationFn: () => recordsApi.createAppeal(attemptId, questionId, text.trim()),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: recordKeys.myAppeals(attemptId) });
      void queryClient.invalidateQueries({ queryKey: studentKeys.result(attemptId) });
      toast.show({ title: t("records:appeals.sent"), tone: "success" });
      onClose();
    },
    onError: (e) => {
      const field = isApiError(e) ? e.fieldErrors[0] : undefined;
      setError(field ? fieldErrorMessage(field) : describeError(e).message);
    },
  });

  return (
    <Modal
      open
      onClose={onClose}
      title={t("records:appeals.dialogTitle", { number: position })}
      description={t("records:appeals.daysLeft", { count: daysLeft })}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button loading={send.isPending} disabled={length < MIN_TEXT} onClick={() => send.mutate()}>
            {t("records:appeals.send")}
          </Button>
        </>
      }
    >
      <Textarea
        label={t("records:appeals.yourText")}
        hint={t("records:appeals.yourTextHint", { min: MIN_TEXT, length })}
        rows={6}
        maxLength={APPEAL_TEXT_MAX}
        value={text}
        error={error ?? undefined}
        onChange={(e) => {
          setText(e.target.value);
          setError(null);
        }}
      />
    </Modal>
  );
}
