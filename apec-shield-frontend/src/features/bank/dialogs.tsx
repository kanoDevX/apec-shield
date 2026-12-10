import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Download, UserMinus } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { Checkbox, RadioGroup } from "@/components/ui/Choice";
import { type ComboOption, Combobox } from "@/components/ui/Combobox";
import { Modal } from "@/components/ui/Dialog";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select } from "@/components/ui/Input";
import { Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { useFeature } from "@/features/shared/features";
import { saveResponse } from "@/lib/download";
import { describeError } from "@/lib/errors";

import { type BankCategory, bankApi, bankKeys, type BankShareRole, QUESTION_FORMATS, type QuestionFormat } from "./api";

/** Create or rename a category. */
export function CategoryNameDialog({
  mode,
  category,
  parent,
  onClose,
  onDone,
}: {
  mode: "create" | "rename";
  category?: BankCategory | undefined;
  parent?: BankCategory | null | undefined;
  onClose: () => void;
  onDone: (c: BankCategory) => void;
}) {
  const { t } = useTranslation(["bank", "common"]);
  const [name, setName] = useState(mode === "rename" ? (category?.name ?? "") : "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | undefined>();

  const submit = async () => {
    const value = name.trim();
    if (!value) return;
    setBusy(true);
    setError(undefined);
    try {
      const saved =
        mode === "rename" && category
          ? await bankApi.renameCategory(category, value)
          : await bankApi.createCategory(value, parent?.id ?? null);
      onDone(saved);
    } catch (e) {
      setError(describeError(e).message);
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
      title={
        mode === "rename"
          ? t("bank:tree.renameTitle")
          : parent
            ? t("bank:tree.createSubTitle", { parent: parent.name })
            : t("bank:tree.createTitle")
      }
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button type="submit" form="category-name" loading={busy} disabled={!name.trim()}>
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <form
        id="category-name"
        onSubmit={(e) => {
          e.preventDefault();
          void submit();
        }}
      >
        <Input
          label={t("bank:tree.name")}
          value={name}
          maxLength={200}
          required
          onChange={(e) => setName(e.target.value)}
          error={error}
        />
      </form>
    </Modal>
  );
}

/** Share a category with colleagues (Viewer / Editor). */
export function ShareDialog({ category, onClose }: { category: BankCategory; onClose: () => void }) {
  const { t } = useTranslation(["bank", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const shares = useQuery({
    queryKey: bankKeys.shares(category.id),
    queryFn: ({ signal }) => bankApi.shares(category.id, signal),
  });
  const [teacher, setTeacher] = useState<ComboOption | null>(null);
  const [role, setRole] = useState<BankShareRole>("Viewer");
  const [busy, setBusy] = useState(false);

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: bankKeys.shares(category.id) });
    void queryClient.invalidateQueries({ queryKey: bankKeys.categories() });
  };

  const add = async () => {
    if (!teacher) return;
    setBusy(true);
    try {
      await bankApi.share(category.id, teacher.value, role);
      toast.show({ title: t("bank:share.added", { name: teacher.label }), tone: "success" });
      setTeacher(null);
      refresh();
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
      size="md"
      title={t("bank:share.title", { name: category.name })}
      description={t("bank:share.description")}
    >
      <div className="flex flex-col gap-5">
        <Combobox
          label={t("bank:share.teacher")}
          hint={t("bank:share.teacherHint")}
          minChars={2}
          value={teacher}
          onChange={setTeacher}
          search={async (q, signal) =>
            (await bankApi.teachers(q, signal)).map((x) => ({ value: x.id, label: x.fullName }))
          }
        />
        <RadioGroup<BankShareRole>
          legend={t("bank:share.role")}
          name="share-role"
          value={role}
          onChange={setRole}
          options={(["Viewer", "Editor"] as const).map((r) => ({ value: r, label: t(`bank:share.roles.${r}`) }))}
        />
        <Button className="self-start" onClick={() => void add()} loading={busy} disabled={!teacher}>
          {t("bank:share.add")}
        </Button>
        <section aria-labelledby="share-current" className="flex flex-col gap-2">
          <h3 id="share-current" className="text-sm font-semibold">
            {t("bank:share.current")}
          </h3>
          {!shares.data ? (
            <Skeleton className="h-16 w-full" />
          ) : shares.data.length === 0 ? (
            <p className="text-sm text-muted">{t("bank:share.none")}</p>
          ) : (
            <ul className="divide-y divide-line rounded-[var(--radius-control)] border border-line">
              {shares.data.map((s) => (
                <li key={s.id} className="flex items-center gap-3 px-3 py-2 text-sm">
                  <span className="flex-1 font-medium">{s.teacherName}</span>
                  <div className="w-56">
                    <Select
                      label={t("bank:share.role")}
                      hideLabel
                      value={s.role}
                      options={(["Viewer", "Editor"] as const).map((r) => ({
                        value: r,
                        label: t(`bank:share.roles.${r}`),
                      }))}
                      onChange={(e) =>
                        void bankApi
                          .share(category.id, s.teacherId, e.target.value as BankShareRole)
                          .then(refresh)
                          .catch((err: unknown) => toast.show({ title: describeError(err).message, tone: "danger" }))
                      }
                    />
                  </div>
                  <IconButton
                    size="sm"
                    variant="danger"
                    label={t("bank:share.remove", { name: s.teacherName })}
                    icon={<UserMinus className="size-4" aria-hidden="true" />}
                    onClick={() =>
                      void bankApi
                        .unshare(category.id, s.teacherId)
                        .then(() => {
                          toast.show({ title: t("bank:share.removed"), tone: "success" });
                          refresh();
                        })
                        .catch((err: unknown) => toast.show({ title: describeError(err).message, tone: "danger" }))
                    }
                  />
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </Modal>
  );
}

/** Download a category in one of the interchange formats. */
export function ExportDialog({ category, onClose }: { category: BankCategory; onClose: () => void }) {
  const { t } = useTranslation(["bank", "common"]);
  const toast = useToast();
  const qti = useFeature("QtiImport");
  const [format, setFormat] = useState<QuestionFormat>("MoodleXml");
  const [sub, setSub] = useState(true);
  const [busy, setBusy] = useState(false);

  const run = async () => {
    setBusy(true);
    try {
      const response = await bankApi.exportCategory(category.id, format, sub);
      const name = await saveResponse(
        response,
        `${category.name}.${format === "ApecJson" ? "json" : format === "Gift" ? "gift" : format === "Aiken" ? "txt" : format === "Qti21" ? "zip" : "xml"}`,
      );
      toast.show({ title: t("bank:export.done", { name }), tone: "success" });
      onClose();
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
      title={t("bank:export.title", { name: category.name })}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            onClick={() => void run()}
            loading={busy}
            leftIcon={<Download className="size-4" aria-hidden="true" />}
          >
            {t("bank:export.run")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <RadioGroup<QuestionFormat>
          legend={t("bank:export.format")}
          name="export-format"
          value={format}
          onChange={setFormat}
          options={QUESTION_FORMATS.filter((f) => f !== "Qti21" || qti).map((f) => ({
            value: f,
            label: t(`bank:import.formats.${f}`),
          }))}
        />
        <Checkbox checked={sub} onChange={(e) => setSub(e.target.checked)} label={t("bank:export.subcategories")} />
        <p className="text-xs text-muted">{t("bank:export.lossHint")}</p>
      </div>
    </Modal>
  );
}
