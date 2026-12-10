import { useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, Sparkles } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useSearchParams } from "react-router";

import { Button, buttonClasses } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { FileDropzone, validateFile } from "@/components/ui/FileDropzone";
import { PageHeader } from "@/components/ui/Header";
import { Input, Select } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { Card, EmptyState, Skeleton } from "@/components/ui/States";
import { bankApi, bankKeys, categoryPath, useCategories } from "@/features/bank/api";
import { CategorySelect } from "@/features/bank/CategorySelect";
import "@/features/bank/locales";
import { useFeature, useFeatures } from "@/features/shared/features";
import { QUESTION_TYPES, type QuestionType, useTest } from "@/features/teacher/api";
import { describeError } from "@/lib/errors";

import "../locales";
import { aiApi, type DifficultyMix as Mix, parseImportDraft } from "../api";
import { ReviewScreen } from "../import/ReviewScreen";
import { useJobPolling } from "../useJobPolling";
import { DifficultyMix } from "./DifficultyMix";
import { AiBadge, JobProgress } from "./shared";

const LECTURE_TYPES = [".pdf", ".docx", ".pptx", ".txt"] as const;
const MAX_BYTES = 10 * 1024 * 1024;

/** Generate questions from lecture notes into a test (`?testId=`) or a bank category (`?categoryId=`). */
export function GeneratePage() {
  const { t } = useTranslation(["ai", "bank", "teacher", "common"]);
  const [params, setParams] = useSearchParams();
  const testId = params.get("testId");
  const jobId = params.get("job");
  const [categoryId, setCategoryId] = useState<string | null>(params.get("categoryId"));
  const test = useTest(testId ?? "");
  const categories = useCategories();
  const features = useFeatures();
  const enabled = useFeature("AiQuestionGeneration");
  const queryClient = useQueryClient();
  const { state, retry, stop } = useJobPolling(jobId);

  const [file, setFile] = useState<File | null>(null);
  const [count, setCount] = useState<number | null>(10);
  const [types, setTypes] = useState<QuestionType[]>(["SingleChoice", "MultipleChoice", "TrueFalse"]);
  const [mix, setMix] = useState<Mix>({ easy: 30, medium: 50, hard: 20 });
  const [language, setLanguage] = useState("");
  const [topic, setTopic] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const backTo = testId ? `/teacher/tests/${testId}/edit` : "/teacher/bank";
  const back = (
    <Link to={backTo} className={buttonClasses("ghost", "sm")}>
      <ArrowLeft className="size-4" aria-hidden="true" />
      {t("common:actions.back")}
    </Link>
  );

  if (features.isPending || (testId && test.isPending)) return <Skeleton className="h-64 w-full" />;
  if (!enabled) {
    return (
      <div className="mx-auto flex max-w-2xl flex-col gap-6">
        {back}
        <EmptyState icon={Sparkles} title={t("ai:unavailable")} />
      </div>
    );
  }

  if (jobId && state.kind === "done") {
    const draft = parseImportDraft(state.job.result);
    const targetCategory = categoryId ?? params.get("categoryId");
    if (testId && test.data) return <ReviewScreen testId={testId} test={test.data} draft={draft} back={back} />;
    if (targetCategory) {
      const name = categoryPath(categories.data ?? [], targetCategory);
      return (
        <ReviewScreen
          testId=""
          test={null}
          draft={draft}
          back={back}
          target={{
            title: t("ai:tools.generate.reviewTitle"),
            description: t("ai:tools.generate.reviewBank", { count: draft.questions.length, category: name }),
            insert: async (questions) => {
              for (const question of questions) {
                await bankApi.create({ categoryId: targetCategory, question, tags: [], source: "AiGenerated" });
              }
              void queryClient.invalidateQueries({ queryKey: bankKeys.all });
              return { count: questions.length, to: `/teacher/bank?category=${targetCategory}` };
            },
          }}
        />
      );
    }
  }

  if (jobId && state.kind !== "idle") {
    return (
      <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
        {back}
        <JobProgress
          state={state}
          line={t("ai:tools.generate.progress")}
          onRetry={retry}
          onCancel={() => {
            stop();
            setParams(testId ? { testId } : categoryId ? { categoryId } : {}, { replace: true });
          }}
        />
      </div>
    );
  }

  const fileProblem = file ? validateFile(file, LECTURE_TYPES, MAX_BYTES) : null;
  const ready = !!file && !fileProblem && count !== null && types.length > 0 && (testId || categoryId);

  const start = async () => {
    if (!file || !ready || count === null) return;
    setBusy(true);
    setError(null);
    try {
      const job = await aiApi.generate({
        file,
        testId,
        bankCategoryId: testId ? null : categoryId,
        count,
        types,
        mix,
        language: language || null,
        topicHint: topic.trim() || null,
      });
      setParams(testId ? { testId, job: job.jobId } : { categoryId: categoryId ?? "", job: job.jobId }, {
        replace: true,
      });
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
      {back}
      <PageHeader title={t("ai:tools.generate.title")} description={t("ai:tools.generate.description")} />
      {error ? (
        <p
          role="alert"
          className="rounded-[var(--radius-card)] border border-danger/40 bg-danger-tint px-4 py-3 text-sm"
        >
          {error}
        </p>
      ) : null}
      <Card>
        <form
          noValidate
          className="flex flex-col gap-5"
          onSubmit={(e) => {
            e.preventDefault();
            void start();
          }}
        >
          <FileDropzone
            label={t("ai:tools.generate.file")}
            accept={LECTURE_TYPES}
            maxBytes={MAX_BYTES}
            file={file}
            onFile={setFile}
            hint={t("ai:tools.generate.fileHint")}
          />
          <div className="grid gap-4 sm:grid-cols-2">
            <NumberInput label={t("ai:tools.generate.count")} value={count} onChange={setCount} min={1} max={50} />
            <Select
              label={t("ai:tools.generate.language")}
              value={language}
              onChange={(e) => setLanguage(e.target.value)}
              options={[
                { value: "", label: t("ai:tools.generate.languageAuto") },
                ...(["en", "ru", "kk"] as const).map((l) => ({ value: l, label: t(`common:language.${l}`) })),
              ]}
            />
          </div>
          <fieldset className="flex flex-col gap-2">
            <legend className="mb-1 text-sm font-medium text-fg">{t("ai:tools.generate.types")}</legend>
            <div className="grid gap-2 sm:grid-cols-3">
              {QUESTION_TYPES.map((type) => (
                <Checkbox
                  key={type}
                  checked={types.includes(type)}
                  label={t(`teacher:types.${type}.name`)}
                  onChange={(e) =>
                    setTypes((list) => (e.target.checked ? [...list, type] : list.filter((x) => x !== type)))
                  }
                />
              ))}
            </div>
            {types.length === 0 ? <p className="text-sm text-danger">{t("ai:tools.generate.noTypes")}</p> : null}
          </fieldset>
          <DifficultyMix value={mix} onChange={setMix} />
          <Input
            label={t("ai:tools.generate.topic")}
            hint={t("ai:tools.generate.topicHint")}
            optional
            maxLength={200}
            value={topic}
            onChange={(e) => setTopic(e.target.value)}
          />
          {testId ? (
            <p className="text-sm">
              <span className="text-muted">{t("ai:tools.generate.target")}: </span>
              <span className="font-medium">
                {t("ai:tools.generate.targetTest", { title: test.data?.title ?? "" })}
              </span>
            </p>
          ) : (
            <CategorySelect
              label={t("ai:tools.generate.targetBank")}
              categories={categories.data ?? []}
              value={categoryId}
              onChange={setCategoryId}
              writableOnly
            />
          )}
          <div className="flex items-center gap-3">
            <Button
              type="submit"
              loading={busy}
              disabled={!ready}
              leftIcon={<Sparkles className="size-4" aria-hidden="true" />}
            >
              {t("ai:tools.generate.start")}
            </Button>
            <AiBadge />
          </div>
        </form>
      </Card>
    </div>
  );
}
