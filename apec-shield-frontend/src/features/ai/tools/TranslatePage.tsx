import { ArrowLeft, Languages } from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";

import { RichTextEditor } from "@/components/editor/RichTextEditor";
import { Button, buttonClasses } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { PageHeader } from "@/components/ui/Header";
import { Input, Select } from "@/components/ui/Input";
import { Card, EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { useFeature, useFeatures } from "@/features/shared/features";
import { type Question, useQuestions, useTest } from "@/features/teacher/api";
import { TypeEditor } from "@/features/teacher/builder/QuestionEditor";
import { QuestionTypeIcon } from "@/features/teacher/builder/QuestionTypeIcon";
import { toRequest, validateDraft } from "@/features/teacher/builder/questionModel";
import { describeError } from "@/lib/errors";
import type { Language } from "@/lib/preferences";
import { richTextToPlain } from "@/lib/sanitize";

import "../locales";
import { aiApi, parseImportDraft } from "../api";
import { type ReviewItem, toReviewItem } from "../importModel";
import { useJobPolling } from "../useJobPolling";
import { warningText } from "../import/ReviewScreen";
import { AiBadge, JobProgress } from "./shared";

const LANGS: Language[] = ["en", "ru", "kk"];

/** Translate a test with AI, check side by side, then create a translated copy (BE13). */
export function TranslatePage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["ai", "teacher", "common"]);
  const [params, setParams] = useSearchParams();
  const jobId = params.get("job");
  const test = useTest(testId);
  const questions = useQuestions(testId);
  const features = useFeatures();
  const enabled = useFeature("AiTranslation");
  const { state, retry, stop } = useJobPolling(jobId);
  const [target, setTarget] = useState<Language | "">("");
  const [picked, setPicked] = useState<ReadonlySet<string> | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const sorted = useMemo(
    () => [...(questions.data ?? [])].sort((a, b) => a.orderIndex - b.orderIndex),
    [questions.data],
  );
  const selected = picked ?? new Set(sorted.map((q) => q.id));

  const back = (
    <Link to={`/teacher/tests/${testId}/edit`} className={buttonClasses("ghost", "sm")}>
      <ArrowLeft className="size-4" aria-hidden="true" />
      {t("ai:import.back")}
    </Link>
  );

  if (test.isError || questions.isError)
    return (
      <ErrorState message={describeError(test.error ?? questions.error).message} onRetry={() => void test.refetch()} />
    );
  if (!test.data || !questions.data || features.isPending) return <Skeleton className="h-64 w-full" />;
  if (!enabled)
    return (
      <div className="mx-auto flex max-w-2xl flex-col gap-6">
        {back}
        <EmptyState icon={Languages} title={t("ai:unavailable")} />
      </div>
    );

  if (jobId && state.kind === "done") {
    const draft = parseImportDraft(state.job.result);
    const originals = sorted.filter((q) => draft.questions.length === sorted.length || selected.has(q.id));
    return (
      <SideBySide
        jobId={jobId}
        title={test.data.title}
        language={(params.get("to") as Language | null) ?? "en"}
        originals={originals}
        items={draft.questions.map(toReviewItem)}
        back={back}
      />
    );
  }
  if (jobId && state.kind !== "idle") {
    return (
      <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
        {back}
        <JobProgress
          state={state}
          line={t("ai:tools.translate.progress")}
          onRetry={retry}
          onCancel={() => {
            stop();
            setParams({}, { replace: true });
          }}
        />
      </div>
    );
  }

  const start = async () => {
    if (!target) return;
    setBusy(true);
    setError(null);
    try {
      const ids = sorted.filter((q) => selected.has(q.id)).map((q) => q.id);
      const job = await aiApi.translate(testId, ids, target);
      setParams({ job: job.jobId, to: target }, { replace: true });
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
      {back}
      <PageHeader
        title={t("ai:tools.translate.title", { title: test.data.title })}
        description={t("ai:tools.translate.description")}
      />
      {error ? (
        <p
          role="alert"
          className="rounded-[var(--radius-card)] border border-danger/40 bg-danger-tint px-4 py-3 text-sm"
        >
          {error}
        </p>
      ) : null}
      <Card>
        <div className="flex flex-col gap-5">
          <Select
            label={t("ai:tools.translate.target")}
            value={target}
            onChange={(e) => setTarget(e.target.value as Language | "")}
            hint={t("ai:tools.translate.sameLanguage", {
              language: t(`common:language.${test.data.language}` as never),
            })}
            options={[
              { value: "", label: "—" },
              ...LANGS.map((l) => ({
                value: l,
                label: t(`common:language.${l}` as never) as string,
                disabled: l === test.data?.language,
              })),
            ]}
          />
          <fieldset className="flex flex-col gap-2">
            <legend className="mb-1 text-sm font-medium">{t("ai:tools.translate.questions")}</legend>
            <Checkbox
              checked={selected.size === sorted.length}
              onChange={(e) => setPicked(e.target.checked ? null : new Set())}
              label={t("ai:tools.translate.all", { count: sorted.length })}
            />
            <ul className="flex max-h-72 flex-col gap-1 overflow-y-auto rounded-[var(--radius-control)] border border-line p-2">
              {sorted.map((q, i) => (
                <li key={q.id}>
                  <Checkbox
                    checked={selected.has(q.id)}
                    onChange={(e) => {
                      const next = new Set(selected);
                      if (e.target.checked) next.add(q.id);
                      else next.delete(q.id);
                      setPicked(next);
                    }}
                    label={
                      <span className="line-clamp-1">
                        {i + 1}. {richTextToPlain(q.text)}
                      </span>
                    }
                  />
                </li>
              ))}
            </ul>
          </fieldset>
          <div className="flex items-center gap-3">
            <Button
              onClick={() => void start()}
              loading={busy}
              disabled={!target || selected.size === 0}
              leftIcon={<Languages className="size-4" aria-hidden="true" />}
            >
              {t("ai:tools.translate.start")}
            </Button>
            <AiBadge />
          </div>
        </div>
      </Card>
    </div>
  );
}

function SideBySide({
  jobId,
  title,
  language,
  originals,
  items: initial,
  back,
}: {
  jobId: string;
  title: string;
  language: Language;
  originals: Question[];
  items: ReviewItem[];
  back: React.ReactNode;
}) {
  const { t } = useTranslation(["ai", "teacher", "common"]);
  const toast = useToast();
  const navigate = useNavigate();
  const [items, setItems] = useState(initial);
  const [copyTitle, setCopyTitle] = useState(`${title} (${language.toUpperCase()})`);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const invalid = items.filter((i) => validateDraft(i.draft).length > 0).length;

  const create = async () => {
    setBusy(true);
    setError(null);
    try {
      const created = await aiApi.createTranslatedTest(
        jobId,
        copyTitle.trim(),
        items.map((i) => toRequest(i.draft)),
      );
      toast.show({ title: t("ai:tools.translate.created"), tone: "success" });
      void navigate(`/teacher/tests/${created.id}/edit`);
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="flex flex-col gap-6">
      {back}
      <PageHeader title={t("ai:tools.translate.title", { title })} description={t("ai:tools.translate.description")} />
      <ol className="flex flex-col gap-4">
        {items.map((item, i) => {
          const original = originals[i];
          return (
            <li
              key={item.key}
              className="card grid animate-[rise-in_var(--duration-medium)_var(--ease-entrance)_both] gap-0 overflow-hidden lg:grid-cols-2"
              style={{ animationDelay: `${Math.min(i, 12) * 40}ms` }}
            >
              <section className="flex flex-col gap-2 border-b border-line bg-sunken/50 p-4 lg:border-r lg:border-b-0">
                <h2 className="flex items-center gap-2 text-sm font-semibold">
                  <QuestionTypeIcon type={item.draft.type} className="size-4 text-primary" />
                  {t("teacher:builder.questionN", { number: i + 1 })} · {t("ai:tools.translate.original")}
                </h2>
                <p className="text-sm whitespace-pre-line text-fg">{original ? richTextToPlain(original.text) : "—"}</p>
                {original && original.options.length > 0 ? (
                  <ul className="list-disc pl-5 text-sm text-muted">
                    {[...original.options]
                      .sort((a, b) => a.orderIndex - b.orderIndex)
                      .map((o) => (
                        <li key={o.id}>{richTextToPlain(o.text)}</li>
                      ))}
                  </ul>
                ) : null}
              </section>
              <section className="flex flex-col gap-3 p-4" lang={language}>
                <h2 className="flex items-center gap-2 text-sm font-semibold">
                  {t("ai:tools.translate.translated")} <AiBadge />
                </h2>
                {item.warnings.length > 0 ? (
                  <ul className="rounded-[var(--radius-control)] bg-warning-tint px-3 py-2 text-sm">
                    {item.warnings.map((w) => (
                      <li key={w}>{warningText(w)}</li>
                    ))}
                  </ul>
                ) : null}
                <RichTextEditor
                  label={t("teacher:builder.text")}
                  required
                  minHeight="sm"
                  value={item.draft.text}
                  onChange={(text) =>
                    setItems((list) =>
                      list.map((x) => (x.key === item.key ? { ...x, draft: { ...x.draft, text } } : x)),
                    )
                  }
                />
                <TypeEditor
                  draft={item.draft}
                  problems={validateDraft(item.draft)}
                  readOnly={false}
                  onChange={(p) =>
                    setItems((list) =>
                      list.map((x) => (x.key === item.key ? { ...x, draft: { ...x.draft, ...p } } : x)),
                    )
                  }
                />
              </section>
            </li>
          );
        })}
      </ol>
      <div className="sticky bottom-0 z-20 -mx-4 flex flex-wrap items-end gap-3 border-t border-line bg-canvas/95 px-4 py-3 backdrop-blur sm:-mx-6 sm:px-6">
        <div className="min-w-64 flex-1">
          <Input
            label={t("ai:tools.translate.copyTitle")}
            value={copyTitle}
            maxLength={200}
            onChange={(e) => setCopyTitle(e.target.value)}
          />
        </div>
        <p className="text-sm text-danger" aria-live="polite">
          {error ?? (invalid > 0 ? t("ai:review.blockedCount", { count: invalid }) : "")}
        </p>
        <Button onClick={() => void create()} loading={busy} disabled={invalid > 0 || !copyTitle.trim()}>
          {t("ai:tools.translate.create")}
        </Button>
      </div>
    </div>
  );
}
