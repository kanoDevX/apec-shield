import { ArrowLeft, Eye } from "lucide-react";
import { useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";

import { RichText } from "@/components/editor/RichTextEditor";
import { buttonClasses } from "@/components/ui/Button";
import { ErrorState, Skeleton } from "@/components/ui/States";
import { QuestionView, type ViewAnswer, type ViewQuestion } from "@/features/exam/questions/QuestionView";
import { describeError } from "@/lib/errors";
import { useExamLanguage } from "@/lib/useExamLanguage";

import { fileUrl, type Question, usePreview } from "./api";
import { previewShuffle } from "./builder/editors";

/** Teacher question → student display data (no answer key crosses this boundary). */
export function toViewQuestion(q: Question, shuffleOptions: boolean): ViewQuestion {
  const options = [...q.options].sort((a, b) => a.orderIndex - b.orderIndex).map((o) => ({ id: o.id, text: o.text }));
  const key = q.answerKey;
  const view: ViewQuestion = {
    id: q.id,
    type: q.type,
    text: q.text,
    points: q.points,
    imageUrl: q.imageFileId ? fileUrl(q.imageFileId) : null,
    imageAlt: q.imageAltText,
    // Ordering is always shown shuffled (the stored order is the answer).
    options: q.type === "Ordering" || shuffleOptions ? previewShuffle(options, q.id) : options,
  };
  if (key?.type === "matching") {
    view.lefts = key.pairs.map((p) => ({ id: p.id, text: p.left }));
    view.rights = previewShuffle(
      key.pairs.map((p) => ({ id: p.id, text: p.right })),
      `${q.id}r`,
    );
  }
  if (key?.type === "numeric") view.unit = key.unit;
  if (key?.type === "essay") view.maxWords = key.maxWords;
  return view;
}

/** `/teacher/tests/:testId/preview`: the student view in the test language; nothing is recorded. */
export function PreviewPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["teacher", "exam"]);
  const preview = usePreview(testId);
  const [answers, setAnswers] = useState<Record<string, ViewAnswer>>({});
  useExamLanguage(preview.data?.test.language);

  const questions = useMemo(() => {
    if (!preview.data) return [];
    const { test, questions: list } = preview.data;
    const ordered = [...list].sort((a, b) => a.orderIndex - b.orderIndex);
    const shown = test.shuffleQuestions ? previewShuffle(ordered, test.id) : ordered;
    return shown.map((q) => toViewQuestion(q, test.shuffleOptions));
  }, [preview.data]);

  if (preview.isError)
    return <ErrorState message={describeError(preview.error).message} onRetry={() => void preview.refetch()} />;
  if (!preview.data) return <Skeleton className="h-96 w-full" />;
  const { test } = preview.data;

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <div
        role="note"
        className="flex flex-wrap items-center gap-3 rounded-[var(--radius-card)] border border-info/40 bg-info-tint px-4 py-3 text-sm"
      >
        <Eye className="size-4 text-info" aria-hidden="true" />
        <span className="flex-1 font-medium">{t("teacher:preview.banner")}</span>
        <Link to={`/teacher/tests/${test.id}/edit`} className={buttonClasses("secondary", "sm")}>
          <ArrowLeft className="size-4" aria-hidden="true" />
          {t("teacher:preview.back")}
        </Link>
      </div>
      <header className="flex flex-col gap-2">
        <h1 className="text-2xl font-semibold">{test.title}</h1>
        <p className="text-sm text-muted">
          {t("exam:preview.meta", { count: questions.length, minutes: test.durationMinutes })}
        </p>
        {test.instructions ? <RichText html={test.instructions} className="text-sm text-fg" /> : null}
      </header>
      <ol className="flex flex-col gap-6">
        {questions.map((q, i) => (
          <li key={q.id} className="card p-5">
            <QuestionView
              question={q}
              number={i + 1}
              answer={answers[q.id] ?? null}
              onAnswer={(answer) => setAnswers((a) => ({ ...a, [q.id]: answer }))}
            />
          </li>
        ))}
      </ol>
    </div>
  );
}
