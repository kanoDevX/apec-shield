import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { useNavigate } from "react-router";

import { Button } from "@/components/ui/Button";
import { Modal } from "@/components/ui/Dialog";
import { Select } from "@/components/ui/Input";
import { useToast } from "@/components/ui/Toast";
import { teacherApi, teacherKeys } from "@/features/teacher/api";
import { describeError } from "@/lib/errors";

import { bankApi } from "./api";

/** Bulk "Add to test": module → draft test → copies the chosen bank questions into it. */
export function AddToTestDialog({ questionIds, onClose }: { questionIds: string[]; onClose: () => void }) {
  const { t } = useTranslation(["bank", "teacher", "common"]);
  const toast = useToast();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [moduleId, setModuleId] = useState("");
  const [testId, setTestId] = useState("");
  const [busy, setBusy] = useState(false);
  const modules = useQuery({
    queryKey: teacherKeys.modules({ page: 1, pageSize: 100 }),
    queryFn: ({ signal }) => teacherApi.modules({ page: 1, pageSize: 100 }, signal),
  });
  const tests = useQuery({
    queryKey: teacherKeys.tests(moduleId, false),
    queryFn: ({ signal }) => teacherApi.tests(moduleId, false, signal),
    enabled: !!moduleId,
  });
  const drafts = (tests.data ?? []).filter((x) => x.status === "Draft");

  const add = async () => {
    setBusy(true);
    try {
      await bankApi.addFromBank(testId, questionIds);
      void queryClient.invalidateQueries({ queryKey: teacherKeys.questions(testId) });
      toast.show({ title: t("bank:fromBank.added", { count: questionIds.length }), tone: "success" });
      void navigate(`/teacher/tests/${testId}/edit`);
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal
      open
      onClose={onClose}
      size="sm"
      dismissible={!busy}
      title={t("bank:bulk.addToTest")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button onClick={() => void add()} loading={busy} disabled={!testId}>
            {t("bank:fromBank.add", { count: questionIds.length })}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <Select
          label={t("bank:bulk.module")}
          value={moduleId}
          onChange={(e) => {
            setModuleId(e.target.value);
            setTestId("");
          }}
          options={[
            { value: "", label: "—" },
            ...(modules.data?.items ?? []).map((m) => ({ value: m.id, label: `${m.code} · ${m.subjectName}` })),
          ]}
        />
        <Select
          label={t("bank:bulk.test")}
          value={testId}
          disabled={!moduleId}
          onChange={(e) => setTestId(e.target.value)}
          options={[{ value: "", label: "—" }, ...drafts.map((x) => ({ value: x.id, label: x.title }))]}
        />
      </div>
    </Modal>
  );
}
