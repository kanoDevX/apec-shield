import { useQueryClient } from "@tanstack/react-query";
import { CircleCheck, CircleSlash, FileSearch, TriangleAlert, Upload } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Badge, type Tone } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { Drawer } from "@/components/ui/Dialog";
import { FileDropzone, validateFile } from "@/components/ui/FileDropzone";
import { Select } from "@/components/ui/Input";
import { Stepper } from "@/components/ui/Progress";
import { useToast } from "@/components/ui/Toast";
import { useFeature } from "@/features/shared/features";
import { QuestionTypeIcon } from "@/features/teacher/builder/QuestionTypeIcon";
import { isApiError } from "@/lib/api";
import { describeError } from "@/lib/errors";

import {
  type BankCategory,
  bankApi,
  bankKeys,
  guessFormat,
  type ImportItemStatus,
  type ImportPreview,
  QUESTION_FORMATS,
  type QuestionFormat,
} from "./api";
import { CategorySelect } from "./CategorySelect";

const ACCEPT = [".xml", ".gift", ".txt", ".json", ".zip"] as const;
const MAX_BYTES = 10 * 1024 * 1024;
const STATUS: Record<ImportItemStatus, { tone: Tone; icon: typeof CircleCheck }> = {
  Ok: { tone: "success", icon: CircleCheck },
  ConvertedWithLoss: { tone: "warning", icon: TriangleAlert },
  Unsupported: { tone: "danger", icon: CircleSlash },
};

/** File → format (auto-detected) → report → target category → import. Nothing is saved before the last step. */
export function ImportWizard({
  categories,
  defaultCategoryId,
  onClose,
  onImported,
}: {
  categories: readonly BankCategory[];
  defaultCategoryId: string | null;
  onClose: () => void;
  onImported: (categoryId: string) => void;
}) {
  const { t } = useTranslation(["bank", "teacher", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const qti = useFeature("QtiImport");
  const [file, setFile] = useState<File | null>(null);
  const [format, setFormat] = useState<QuestionFormat>("MoodleXml");
  const [preview, setPreview] = useState<ImportPreview | null>(null);
  const [categoryId, setCategoryId] = useState<string | null>(defaultCategoryId);
  const [sub, setSub] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const formats = QUESTION_FORMATS.filter((f) => f !== "Qti21" || qti);
  const check = async () => {
    if (!file) return;
    setBusy(true);
    setError(null);
    try {
      setPreview(await bankApi.importPreview(file, format));
    } catch (e) {
      setError(isApiError(e) && e.code === "FEATURE_DISABLED" ? t("bank:import.qtiOff") : describeError(e).message);
    } finally {
      setBusy(false);
    }
  };
  const run = async () => {
    if (!file || !categoryId) return;
    setBusy(true);
    setError(null);
    try {
      const result = await bankApi.importFile(file, format, categoryId, sub);
      void queryClient.invalidateQueries({ queryKey: bankKeys.all });
      toast.show({
        title: t("bank:import.done", { imported: result.imported, skipped: result.skipped }),
        tone: "success",
      });
      onImported(categoryId);
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const importable = preview ? preview.ok + preview.convertedWithLoss : 0;
  return (
    <Drawer
      open
      onClose={onClose}
      size="xl"
      dismissible={!busy}
      title={t("bank:import.title")}
      description={t("bank:import.description")}
      footer={
        preview ? (
          <>
            <Button variant="secondary" onClick={() => setPreview(null)} disabled={busy}>
              {t("bank:import.back")}
            </Button>
            <Button
              onClick={() => void run()}
              loading={busy}
              disabled={!categoryId || importable === 0}
              leftIcon={<Upload className="size-4" aria-hidden="true" />}
            >
              {t("bank:import.run", { count: importable })}
            </Button>
          </>
        ) : (
          <Button
            onClick={() => void check()}
            loading={busy}
            disabled={!file || !!validateFile(file, ACCEPT, MAX_BYTES)}
            leftIcon={<FileSearch className="size-4" aria-hidden="true" />}
          >
            {t("bank:import.check")}
          </Button>
        )
      }
    >
      <div className="flex flex-col gap-5">
        <Stepper
          current={preview ? 2 : 1}
          steps={[
            { label: t("bank:import.file") },
            { label: t("bank:import.caption") },
            { label: t("bank:import.target") },
          ]}
        />
        {error ? (
          <p
            role="alert"
            className="rounded-[var(--radius-control)] border border-danger/40 bg-danger-tint px-3 py-2 text-sm"
          >
            {error}
          </p>
        ) : null}
        {!preview ? (
          <>
            <FileDropzone
              label={t("bank:import.file")}
              accept={ACCEPT}
              maxBytes={MAX_BYTES}
              file={file}
              hint={t("bank:import.fileHint")}
              onFile={(f) => {
                setFile(f);
                if (f) {
                  const guess = guessFormat(f.name);
                  setFormat(formats.includes(guess) ? guess : "MoodleXml");
                }
              }}
            />
            <div className="w-64">
              <Select
                label={t("bank:import.format")}
                value={format}
                onChange={(e) => setFormat(e.target.value as QuestionFormat)}
                options={formats.map((f) => ({ value: f, label: t(`bank:import.formats.${f}`) }))}
              />
            </div>
          </>
        ) : (
          <>
            <p className="text-sm font-medium" role="status">
              {t("bank:import.summary", {
                total: preview.total,
                ok: preview.ok,
                loss: preview.convertedWithLoss,
                unsupported: preview.unsupported,
              })}
            </p>
            <div className="max-h-[45dvh] overflow-auto rounded-[var(--radius-control)] border border-line">
              <table className="w-full text-sm">
                <caption className="sr-only">{t("bank:import.caption")}</caption>
                <thead className="sticky top-0 bg-sunken text-left text-xs text-muted">
                  <tr>
                    <th scope="col" className="px-3 py-2 font-medium">
                      #
                    </th>
                    <th scope="col" className="px-3 py-2 font-medium">
                      {t("bank:import.columns.item")}
                    </th>
                    <th scope="col" className="px-3 py-2 font-medium">
                      {t("bank:import.columns.type")}
                    </th>
                    <th scope="col" className="px-3 py-2 font-medium">
                      {t("bank:import.columns.status")}
                    </th>
                    <th scope="col" className="px-3 py-2 font-medium">
                      {t("bank:import.columns.reason")}
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {preview.items.map((item) => {
                    const s = STATUS[item.status];
                    return (
                      <tr key={item.index} className="border-t border-line align-top">
                        <td className="px-3 py-2 text-muted tabular">{item.index + 1}</td>
                        <td className="max-w-80 px-3 py-2">
                          <span className="line-clamp-2">{item.title ?? item.preview ?? "—"}</span>
                          {item.categoryPath ? (
                            <span className="block text-xs text-muted">{item.categoryPath}</span>
                          ) : null}
                        </td>
                        <td className="px-3 py-2">
                          {item.type ? (
                            <span className="inline-flex items-center gap-1.5">
                              <QuestionTypeIcon type={item.type} className="size-4 text-primary" />
                              {t(`teacher:types.${item.type}.name`)}
                            </span>
                          ) : (
                            "—"
                          )}
                        </td>
                        <td className="px-3 py-2">
                          <Badge tone={s.tone} icon={s.icon}>
                            {t(`bank:import.status.${item.status}`)}
                          </Badge>
                        </td>
                        <td className="px-3 py-2 text-xs text-muted">{item.notes.join("; ")}</td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
            <div className="grid gap-3 sm:grid-cols-2 sm:items-end">
              <CategorySelect
                label={t("bank:import.target")}
                categories={categories}
                value={categoryId}
                onChange={setCategoryId}
                writableOnly
              />
              <Checkbox
                checked={sub}
                onChange={(e) => setSub(e.target.checked)}
                label={t("bank:import.subcategories")}
              />
            </div>
          </>
        )}
      </div>
    </Drawer>
  );
}
