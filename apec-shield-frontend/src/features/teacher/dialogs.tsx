import { zodResolver } from "@hookform/resolvers/zod";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { z } from "zod";

import { Button } from "@/components/ui/Button";
import { DateTimePicker } from "@/components/ui/DateTimePicker";
import { Modal } from "@/components/ui/Dialog";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { FormError } from "@/features/auth/components/FormError";
import { useFormatDateTime } from "@/features/shared/hooks";
import { applyFieldErrors } from "@/lib/errors";
import type { Language } from "@/lib/preferences";
import { utcIsoToZonedInput, zonedInputToUtcIso } from "@/lib/time";

import { type Module, newTestRequest, type Test, teacherApi } from "./api";

const moduleSchema = z.object({
  subjectName: z.string().trim().min(1, "REQUIRED").max(200, "TOO_LONG"),
  code: z
    .string()
    .trim()
    .min(1, "REQUIRED")
    .max(30, "TOO_LONG")
    .regex(/^[A-Za-z0-9Ѐ-ӿ][A-Za-z0-9Ѐ-ӿ ._/-]*$/, "MODULE_CODE_FORMAT"),
  description: z.string().max(4000, "TOO_LONG"),
});
type ModuleValues = z.infer<typeof moduleSchema>;

function useCodeMessage() {
  const { t } = useTranslation(["errors"]);
  return (code: string | undefined, max?: number) => {
    if (!code) return undefined;
    if (code === "REQUIRED") return t("errors:field.REQUIRED");
    if (code === "TOO_LONG") return t("errors:field.TOO_LONG", { max: max ?? 0 });
    if (code === "MODULE_CODE_FORMAT") return t("errors:codes.MODULE_CODE_FORMAT");
    return code;
  };
}

/** Create or edit a module (subject name, code, description). */
export function ModuleForm({
  module,
  onSaved,
  onCancel,
  submitLabel,
}: {
  module: Module | null;
  onSaved: (m: Module) => void;
  onCancel?: () => void;
  submitLabel: string;
}) {
  const { t } = useTranslation(["teacher", "common"]);
  const msg = useCodeMessage();
  const [formError, setFormError] = useState<unknown>(null);
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting, isDirty },
  } = useForm<ModuleValues>({
    resolver: zodResolver(moduleSchema),
    defaultValues: {
      subjectName: module?.subjectName ?? "",
      code: module?.code ?? "",
      description: module?.description ?? "",
    },
  });
  const onSubmit = handleSubmit(async (values) => {
    setFormError(null);
    const body = {
      subjectName: values.subjectName.trim(),
      code: values.code.trim(),
      description: values.description.trim() || null,
      ...(module ? { rowVersion: module.rowVersion } : {}),
    };
    try {
      onSaved(module ? await teacherApi.updateModule(module.id, body) : await teacherApi.createModule(body));
    } catch (error) {
      if (!applyFieldErrors(error, setError, ["subjectName", "code", "description"])) setFormError(error);
    }
  });
  return (
    <form className="flex flex-col gap-4" noValidate onSubmit={(e) => void onSubmit(e)}>
      <FormError error={formError} />
      <Input
        label={t("teacher:module.subjectName")}
        required
        maxLength={200}
        error={msg(errors.subjectName?.message, 200)}
        {...register("subjectName")}
      />
      <Input
        label={t("teacher:module.code")}
        hint={t("teacher:module.codeHint")}
        required
        maxLength={30}
        className="font-mono"
        error={msg(errors.code?.message, 30)}
        {...register("code")}
      />
      <Textarea
        label={t("teacher:module.description")}
        optional
        rows={3}
        maxLength={4000}
        error={msg(errors.description?.message, 4000)}
        {...register("description")}
      />
      <div className="flex justify-end gap-2">
        {onCancel ? (
          <Button variant="secondary" onClick={onCancel} disabled={isSubmitting}>
            {t("common:actions.cancel")}
          </Button>
        ) : null}
        <Button type="submit" loading={isSubmitting} disabled={!!module && !isDirty}>
          {submitLabel}
        </Button>
      </div>
    </form>
  );
}

export function ModuleDialog({
  open,
  onClose,
  onCreated,
}: {
  open: boolean;
  onClose: () => void;
  onCreated: (m: Module) => void;
}) {
  const { t } = useTranslation("teacher");
  return (
    <Modal open={open} onClose={onClose} title={t("module.createTitle")} description={t("module.createText")} size="sm">
      {open ? (
        <ModuleForm module={null} onSaved={onCreated} onCancel={onClose} submitLabel={t("module.create")} />
      ) : null}
    </Modal>
  );
}

/** Tomorrow 09:00–11:00 in the college zone: a sensible first window. */
function defaultWindow(timeZone: string) {
  const local = utcIsoToZonedInput(new Date(Date.now() + 24 * 3600 * 1000).toISOString(), timeZone).slice(0, 10);
  return {
    from: zonedInputToUtcIso(`${local}T09:00`, timeZone) ?? new Date().toISOString(),
    until: zonedInputToUtcIso(`${local}T11:00`, timeZone) ?? new Date(Date.now() + 7200 * 1000).toISOString(),
  };
}

/** New test: title, language and window; everything else gets safe defaults and is edited in the builder. */
export function NewTestDialog({
  moduleId,
  open,
  onClose,
  onCreated,
}: {
  moduleId: string;
  open: boolean;
  onClose: () => void;
  onCreated: (t: Test) => void;
}) {
  const { t } = useTranslation(["teacher", "common", "errors"]);
  const format = useFormatDateTime();
  const [title, setTitle] = useState("");
  const [language, setLanguage] = useState<Language>("en");
  const [window, setWindow] = useState(() => defaultWindow(format.timeZone));
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [touched, setTouched] = useState(false);
  const windowInvalid = new Date(window.until) <= new Date(window.from);

  const submit = async () => {
    setTouched(true);
    if (!title.trim() || windowInvalid) return;
    setBusy(true);
    setError(null);
    try {
      onCreated(
        await teacherApi.createTest(moduleId, newTestRequest(title.trim(), window.from, window.until, language)),
      );
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal
      open={open}
      onClose={onClose}
      title={t("teacher:tests.newTitle")}
      description={t("teacher:tests.newText")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button onClick={() => void submit()} loading={busy}>
            {t("teacher:tests.create")}
          </Button>
        </>
      }
    >
      <form
        className="flex flex-col gap-4"
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          void submit();
        }}
      >
        <FormError error={error} />
        <Input
          label={t("teacher:settings.testTitle")}
          required
          maxLength={200}
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          error={touched && !title.trim() ? t("errors:field.REQUIRED") : undefined}
        />
        <Select
          label={t("teacher:settings.language")}
          hint={t("teacher:settings.languageHint")}
          value={language}
          options={(["en", "ru", "kk"] as Language[]).map((l) => ({ value: l, label: t(`common:language.${l}`) }))}
          onChange={(e) => setLanguage(e.target.value as Language)}
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <DateTimePicker
            label={t("teacher:settings.from")}
            value={window.from}
            onChange={(v) => v && setWindow((w) => ({ ...w, from: v }))}
            timeZone={format.timeZone}
            required
          />
          <DateTimePicker
            label={t("teacher:settings.until")}
            value={window.until}
            onChange={(v) => v && setWindow((w) => ({ ...w, until: v }))}
            timeZone={format.timeZone}
            required
            error={windowInvalid ? t("errors:codes.TEST_WINDOW_INVALID") : undefined}
          />
        </div>
        <p className="text-xs text-muted">{t("teacher:tests.defaultsHint")}</p>
        <button type="submit" hidden />
      </form>
    </Modal>
  );
}
