import { useQueryClient } from "@tanstack/react-query";
import { ArrowUpCircle, Library, LibraryBig } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Modal } from "@/components/ui/Dialog";
import { useToast } from "@/components/ui/Toast";
import { bankApi, bankKeys, useBankQuestion, useCategories } from "@/features/bank/api";
import { canWrite, CategorySelect } from "@/features/bank/CategorySelect";
import "@/features/bank/locales";
import { describeError } from "@/lib/errors";

import { type Question, teacherApi } from "../api";
import { ChipInput } from "./editors";

/** Bank link of a test question: "From the bank · v3", "Update to v4", or "Save to bank". */
export function BankLink({
  testId,
  question,
  number,
  readOnly,
  onReplaced,
}: {
  testId: string;
  question: Question;
  number: number;
  readOnly: boolean;
  onReplaced: (next: Question) => void;
}) {
  const { t } = useTranslation("bank");
  const toast = useToast();
  const bank = useBankQuestion(question.bankQuestionId);
  const [busy, setBusy] = useState(false);
  const [saving, setSaving] = useState(false);

  const latest = bank.data?.currentVersionNo ?? null;
  const outdated = latest !== null && question.bankVersionNo !== null && latest > question.bankVersionNo;

  const update = async () => {
    setBusy(true);
    try {
      onReplaced(await bankApi.updateFromBank(testId, question.id));
      toast.show({ title: t("fromBank.updated"), tone: "success" });
    } catch (error) {
      toast.show({ title: describeError(error).message, tone: "danger" });
    } finally {
      setBusy(false);
    }
  };

  if (question.bankQuestionId) {
    return (
      <div className="flex flex-wrap items-center gap-2 border-b border-line bg-brand-50/60 px-5 py-2 text-sm dark:bg-primary/10">
        <Badge tone="brand" icon={Library}>
          {t("fromBank.link", { number: question.bankVersionNo ?? 1 })}
        </Badge>
        {outdated ? (
          <>
            <span className="text-muted">{t("fromBank.outdated", { number: latest })}</span>
            {readOnly ? null : (
              <Button
                size="sm"
                variant="secondary"
                className="ml-auto"
                loading={busy}
                leftIcon={<ArrowUpCircle className="size-4" aria-hidden="true" />}
                onClick={() => void update()}
              >
                {t("fromBank.update", { number: latest })}
              </Button>
            )}
          </>
        ) : null}
      </div>
    );
  }

  if (readOnly) return null;
  return (
    <>
      <div className="flex justify-end border-b border-line px-5 py-1.5">
        <Button
          size="sm"
          variant="ghost"
          leftIcon={<LibraryBig className="size-4" aria-hidden="true" />}
          onClick={() => setSaving(true)}
        >
          {t("fromBank.saveToBank")}
        </Button>
      </div>
      {saving ? (
        <SaveToBankDialog
          testId={testId}
          question={question}
          number={number}
          onClose={() => setSaving(false)}
          onSaved={onReplaced}
        />
      ) : null}
    </>
  );
}

function SaveToBankDialog({
  testId,
  question,
  number,
  onClose,
  onSaved,
}: {
  testId: string;
  question: Question;
  number: number;
  onClose: () => void;
  onSaved: (next: Question) => void;
}) {
  const { t } = useTranslation(["bank", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const categories = useCategories();
  const [categoryId, setCategoryId] = useState<string | null>(null);
  const [tags, setTags] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const save = async () => {
    if (!categoryId) return;
    setBusy(true);
    setError(null);
    try {
      await bankApi.saveToBank(testId, question.id, categoryId, tags);
      onSaved(await teacherApi.question(testId, question.id));
      void queryClient.invalidateQueries({ queryKey: bankKeys.all });
      toast.show({ title: t("bank:fromBank.saved"), tone: "success" });
      onClose();
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const writable = (categories.data ?? []).filter(canWrite);
  return (
    <Modal
      open
      onClose={onClose}
      dismissible={!busy}
      size="sm"
      title={t("bank:fromBank.saveTitle", { number })}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button onClick={() => void save()} loading={busy} disabled={!categoryId}>
            {t("bank:fromBank.saveToBank")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {writable.length === 0 && categories.data ? (
          <p className="text-sm text-muted">{t("bank:draw.noCategories")}</p>
        ) : (
          <CategorySelect
            label={t("bank:detail.category")}
            categories={categories.data ?? []}
            value={categoryId}
            onChange={setCategoryId}
            writableOnly
          />
        )}
        <ChipInput label={t("bank:detail.tags")} values={tags} onChange={setTags} max={20} />
        {error ? (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        ) : null}
      </div>
    </Modal>
  );
}
