import { ArrowLeft, CircleCheck, Lightbulb, Sparkles } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams, useSearchParams } from "react-router";

import { Button, buttonClasses } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { FileDropzone, validateFile } from "@/components/ui/FileDropzone";
import { PageHeader } from "@/components/ui/Header";
import { NumberInput } from "@/components/ui/NumberInput";
import { Stepper } from "@/components/ui/Progress";
import { Card, ErrorState, Skeleton } from "@/components/ui/States";
import { useTest } from "@/features/teacher/api";
import { useFormatDateTime } from "@/features/shared/hooks";
import { isApiError } from "@/lib/api";
import { describeError } from "@/lib/errors";
import { i18n } from "@/lib/i18n";
import { useScrambleSwap } from "@/lib/motion/useScrambleSwap";

import "../locales";
import { aiApi, parseImportDraft } from "../api";
import { useJobPolling } from "../useJobPolling";
import { ReviewScreen } from "./ReviewScreen";

export const IMPORT_TYPES = [".pdf", ".docx", ".pptx", ".txt", ".xlsx", ".csv", ".png", ".jpg", ".jpeg"] as const;
export const IMPORT_MAX_BYTES = 10 * 1024 * 1024;

type UploadError = { title: string; text: string; retryLater?: boolean };

function useUploadError() {
  const { t } = useTranslation("ai");
  const format = useFormatDateTime();
  return (error: unknown): UploadError => {
    if (isApiError(error)) {
      if (error.code === "AI_QUOTA_EXCEEDED") {
        const reset = new Date(Date.now() + (error.retryAfter ?? 3600) * 1000).toISOString();
        return {
          title: t("import.errors.quotaTitle"),
          text: t("import.errors.quotaText", { time: format.dateTime(reset) }),
        };
      }
      if (error.code === "FILE_TYPE_NOT_ALLOWED" || error.code === "FILE_CONTENT_MISMATCH")
        return { title: t("import.errors.typeTitle"), text: t("import.errors.typeText") };
      if (error.code === "FILE_TOO_LARGE")
        return { title: t("import.errors.sizeTitle"), text: t("import.errors.sizeText") };
      if (error.code === "FEATURE_DISABLED" || error.status === 503 || error.status === 502)
        return {
          title: t("import.errors.unavailableTitle"),
          text: t("import.errors.unavailableText"),
          retryLater: true,
        };
    }
    return { title: t("import.errors.genericTitle"), text: describeError(error).message };
  };
}

/** Upload → progress → review. `?job=` keeps the job across a reload. */
export function ImportPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["ai", "teacher", "common"]);
  const [params, setParams] = useSearchParams();
  const jobId = params.get("job");
  const test = useTest(testId);
  const { state, retry, stop } = useJobPolling(jobId);
  const toError = useUploadError();

  const [file, setFile] = useState<File | null>(null);
  const [points, setPoints] = useState<number | null>(1);
  const [suggest, setSuggest] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<UploadError | null>(null);

  const start = async () => {
    if (!file || validateFile(file, IMPORT_TYPES, IMPORT_MAX_BYTES)) return;
    setBusy(true);
    setError(null);
    try {
      const { jobId: id } = await aiApi.importFile(testId, file, points ?? 1, suggest);
      setParams({ job: id }, { replace: true });
    } catch (e) {
      setError(toError(e));
    } finally {
      setBusy(false);
    }
  };

  const backToBuilder = (
    <Link to={`/teacher/tests/${testId}/edit`} className={buttonClasses("ghost", "sm")}>
      <ArrowLeft className="size-4" aria-hidden="true" />
      {t("ai:import.back")}
    </Link>
  );

  if (test.isError)
    return <ErrorState message={describeError(test.error).message} onRetry={() => void test.refetch()} />;
  if (!test.data) return <Skeleton className="h-64 w-full" />;

  if (jobId && state.kind === "done") {
    return (
      <ReviewScreen testId={testId} test={test.data} draft={parseImportDraft(state.job.result)} back={backToBuilder} />
    );
  }

  if (jobId && state.kind !== "idle") {
    return (
      <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
        {backToBuilder}
        <Progress
          state={state}
          onRetry={retry}
          onCancel={() => {
            stop();
            setParams({}, { replace: true });
          }}
        />
      </div>
    );
  }

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
      {backToBuilder}
      <PageHeader title={t("ai:import.title")} description={t("ai:import.description", { title: test.data.title })} />
      {error ? (
        <div
          role="alert"
          className="rounded-[var(--radius-card)] border border-danger/40 bg-danger-tint px-4 py-3 text-sm"
        >
          <p className="font-semibold text-fg">{error.title}</p>
          <p className="mt-1 text-fg">{error.text}</p>
          {error.retryLater ? (
            <Link to={`/teacher/tests/${testId}/edit`} className="mt-2 inline-block font-medium text-primary underline">
              {t("ai:import.errors.manual")}
            </Link>
          ) : null}
        </div>
      ) : null}
      <Card>
        <form
          className="flex flex-col gap-5"
          noValidate
          onSubmit={(e) => {
            e.preventDefault();
            void start();
          }}
        >
          <FileDropzone
            label={t("ai:import.file")}
            accept={IMPORT_TYPES}
            maxBytes={IMPORT_MAX_BYTES}
            file={file}
            onFile={(f) => {
              setFile(f);
              setError(null);
            }}
            hint={t("ai:import.fileHint")}
          />
          <div className="w-40">
            <NumberInput
              label={t("ai:import.defaultPoints")}
              value={points}
              onChange={setPoints}
              min={0.5}
              max={100}
              step={0.5}
              decimals={1}
            />
          </div>
          <Checkbox
            checked={suggest}
            onChange={(e) => setSuggest(e.target.checked)}
            label={t("ai:import.suggest")}
            description={t("ai:import.suggestHint")}
          />
          <div className="flex gap-3 rounded-[var(--radius-control)] bg-sunken px-4 py-3 text-sm text-fg">
            <Lightbulb className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
            <div>
              <p className="font-medium">{t("ai:import.tipsTitle")}</p>
              <ul className="mt-1 list-disc pl-4 text-muted">
                <li>{t("ai:import.tipMark")}</li>
                <li>{t("ai:import.tipOne")}</li>
                <li>{t("ai:import.tipScan")}</li>
              </ul>
            </div>
          </div>
          <Button
            type="submit"
            className="self-start"
            leftIcon={<Sparkles className="size-4" aria-hidden="true" />}
            loading={busy}
            disabled={!file || !!validateFile(file, IMPORT_TYPES, IMPORT_MAX_BYTES) || points === null}
          >
            {t("ai:import.start")}
          </Button>
        </form>
      </Card>
    </div>
  );
}

function Progress({
  state,
  onRetry,
  onCancel,
}: {
  state: ReturnType<typeof useJobPolling>["state"];
  onRetry: () => void;
  onCancel: () => void;
}) {
  const { t } = useTranslation(["ai", "common", "errors"]);
  const status = state.kind === "waiting" ? (state.job?.status ?? "Queued") : null;
  const current = status === "Processing" ? 3 : 2;
  const line =
    state.kind === "waiting"
      ? status === "Processing"
        ? t("ai:import.status.detecting")
        : t("ai:import.status.reading")
      : "";
  const lineRef = useScrambleSwap<HTMLParagraphElement>(line);

  return (
    <Card>
      <div className="flex flex-col gap-6">
        <h1 className="text-xl font-semibold">{t("ai:import.progressTitle")}</h1>
        <Stepper
          current={current}
          steps={[
            { label: t("ai:import.steps.uploaded") },
            { label: t("ai:import.steps.reading") },
            { label: t("ai:import.steps.detecting") },
            { label: t("ai:import.steps.ready") },
          ]}
        />
        {state.kind === "waiting" ? (
          <>
            <p ref={lineRef} role="status" aria-live="polite" className="font-mono text-sm text-muted">
              {line}
            </p>
            <p className="text-sm text-muted">{t("ai:import.waitHint")}</p>
            <Button variant="secondary" className="self-start" onClick={onCancel}>
              {t("ai:import.stopWaiting")}
            </Button>
          </>
        ) : null}
        {state.kind === "failed" ? (
          <div role="alert" className="flex flex-col gap-3">
            <p className="text-sm text-danger">
              {state.job.errorCode && i18nHas(`errors:codes.${state.job.errorCode}`)
                ? t(`errors:codes.${state.job.errorCode}` as never)
                : t("ai:import.failed")}
            </p>
            <Button variant="secondary" className="self-start" onClick={onCancel}>
              {t("ai:import.tryAnother")}
            </Button>
          </div>
        ) : null}
        {state.kind === "timeout" || state.kind === "error" ? (
          <div role="alert" className="flex flex-col gap-3">
            <p className="text-sm text-fg">
              {state.kind === "timeout" ? t("ai:import.timeout") : describeError(state.error).message}
            </p>
            <div className="flex gap-2">
              <Button onClick={onRetry}>{t("ai:import.keepWaiting")}</Button>
              <Button variant="secondary" onClick={onCancel}>
                {t("ai:import.tryAnother")}
              </Button>
            </div>
          </div>
        ) : null}
        {state.kind === "done" ? <CircleCheck className="size-6 text-success" aria-hidden="true" /> : null}
      </div>
    </Card>
  );
}

const i18nHas = (key: string) => i18n.exists(key);
