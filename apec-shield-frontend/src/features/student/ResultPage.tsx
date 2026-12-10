import { ArrowLeft, CheckCircle2, Clock, ShieldAlert, XCircle } from "lucide-react";
import { lazy, Suspense } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";

import { RichText } from "@/components/editor/RichTextEditor";
import { StatusBadge } from "@/components/ui/Badge";
import { PageHeader } from "@/components/ui/Header";
import { ErrorState, Skeleton } from "@/components/ui/States";
import { useFormatDateTime } from "@/features/shared/hooks";
import { describeError } from "@/lib/errors";

import { type ReviewQuestion, type StudentResult, useStudentResult, useStudentTest } from "./api";
import { correctAnswerText, yourAnswerText } from "./review";
import { appealDaysLeft } from "@/features/records/api";
import { QuestionAppeal, useMyAppeals } from "@/features/records/StudentAppeal";

const PracticeProgress = lazy(() => import("@/features/sessions/PracticeProgress"));

/** `/student/attempts/:attemptId/result`: shaped by the test's ResultVisibility (the server already filtered it). */
export function ResultPage() {
  const { attemptId = "" } = useParams();
  const { t } = useTranslation("student");
  const result = useStudentResult(attemptId);

  return (
    <div className="flex flex-col gap-6">
      <Link to="/student" className="inline-flex items-center gap-1 self-start text-sm text-muted hover:text-fg">
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("preExam.back")}
      </Link>
      {result.isPending ? (
        <Skeleton className="h-48" />
      ) : result.isError ? (
        <ErrorState message={describeError(result.error).message} onRetry={() => void result.refetch()} />
      ) : (
        <ResultView result={result.data} />
      )}
    </div>
  );
}

function ResultView({ result }: { result: StudentResult }) {
  const { t } = useTranslation(["student", "errors", "records"]);
  const { dateTime } = useFormatDateTime();
  const terminated = result.status.startsWith("Terminated") || result.status === "Voided";
  const showScore = result.visibility !== "Hidden" && !result.gradingPending && result.score !== null;
  const practice = useStudentTest(result.testId).data?.kind === "Practice";
  const appeals = useMyAppeals(result.attemptId, !!result.review?.length);
  const daysLeft = result.appealClosesAt ? appealDaysLeft(result.appealClosesAt) : 0;

  return (
    <>
      <PageHeader
        title={result.testTitle}
        description={`${t("result.attempt", { number: result.attemptNumber })}${result.endedAt ? ` · ${dateTime(result.endedAt)}` : ""}`}
        actions={<StatusBadge status={result.status} />}
      />
      <section className="flex flex-col items-center gap-3 rounded-[var(--radius-card)] border border-line bg-surface px-6 py-10 text-center">
        {terminated ? (
          <ShieldAlert className="size-10 text-danger" aria-hidden="true" />
        ) : result.gradingPending ? (
          <Clock className="size-10 text-warning" aria-hidden="true" />
        ) : (
          <CheckCircle2 className="size-10 text-success" aria-hidden="true" />
        )}
        {result.messageCode ? (
          <p className="max-w-md text-sm text-fg">
            {t(`result.messages.${result.messageCode}` as "result.thanks", { defaultValue: t("result.thanks") })}
          </p>
        ) : (
          <p className="text-base font-semibold text-fg">{t("result.thanks")}</p>
        )}
        {result.gradingPending ? <p className="text-sm text-muted">{t("result.pending")}</p> : null}
        {showScore ? (
          <p className="font-mono text-3xl font-semibold tabular-nums text-fg">
            {result.score} / {result.maxScore}
            {result.percent !== null ? (
              <span className="ml-3 text-lg text-muted">{Math.round(result.percent)}%</span>
            ) : null}
          </p>
        ) : result.visibility === "Hidden" && !terminated ? (
          <p className="text-sm text-muted">{t("result.hidden")}</p>
        ) : null}
        {showScore && result.passed !== null ? (
          <p className={result.passed ? "text-sm font-medium text-success" : "text-sm font-medium text-danger"}>
            {result.passed ? t("result.passed") : t("result.failed")}
          </p>
        ) : null}
      </section>

      {practice ? (
        <Suspense fallback={<Skeleton className="h-64" />}>
          <PracticeProgress result={result} />
        </Suspense>
      ) : null}

      {result.visibility === "ScoreAndReview" && !result.reviewAvailable && !terminated ? (
        <p className="text-sm text-muted">{t("result.reviewLater")}</p>
      ) : null}

      {result.review?.length ? (
        <section className="flex flex-col gap-3" aria-labelledby="review-title">
          <div className="flex flex-wrap items-baseline justify-between gap-2">
            <h2 id="review-title" className="text-base font-semibold text-fg">
              {t("result.review")}
            </h2>
            {daysLeft > 0 ? (
              <p className="text-sm text-muted">{t("records:appeals.windowLeft", { count: daysLeft })}</p>
            ) : null}
          </div>
          <ol className="flex flex-col gap-3">
            {result.review.map((q) => (
              <li key={q.position} className="rounded-[var(--radius-card)] border border-line bg-surface p-4">
                <div className="mb-2 flex items-center justify-between gap-3 text-sm">
                  <span className="font-semibold text-muted">{t("result.question", { number: q.position })}</span>
                  <span className="flex items-center gap-1 tabular-nums">
                    {q.isCorrect === true ? <CheckCircle2 className="size-4 text-success" aria-hidden="true" /> : null}
                    {q.isCorrect === false ? <XCircle className="size-4 text-danger" aria-hidden="true" /> : null}
                    {q.pointsAwarded ?? "—"} / {q.points}
                  </span>
                </div>
                <RichText html={q.text} className="text-sm text-fg" />
                <ReviewAnswers q={q} />
                {q.questionId ? (
                  <QuestionAppeal
                    attemptId={result.attemptId}
                    questionId={q.questionId}
                    position={q.position}
                    closesAt={result.appealClosesAt ?? null}
                    appeals={appeals.data ?? []}
                  />
                ) : null}
                {q.explanation ? (
                  <p className="mt-2 text-sm text-muted">
                    <span className="font-medium text-fg">{t("result.explanation")}: </span>
                    {q.explanation}
                  </p>
                ) : null}
                {q.teacherComment ? (
                  <p className="mt-2 rounded-[var(--radius-control)] bg-sunken px-3 py-2 text-sm text-fg">
                    {t("result.comment")}: {q.teacherComment}
                  </p>
                ) : null}
              </li>
            ))}
          </ol>
        </section>
      ) : null}
    </>
  );
}

function ReviewAnswers({ q }: { q: ReviewQuestion }) {
  const { t } = useTranslation("student");
  const correct = correctAnswerText(q);
  return (
    <dl className="mt-3 grid gap-3 text-sm sm:grid-cols-2">
      <div>
        <dt className="text-xs font-medium text-muted">{t("result.yourAnswer")}</dt>
        <dd className="whitespace-pre-wrap text-fg">{yourAnswerText(q, q.yourAnswer ?? null)}</dd>
      </div>
      {correct ? (
        <div>
          <dt className="text-xs font-medium text-muted">{t("result.correctAnswer")}</dt>
          <dd className="text-fg">{correct}</dd>
        </div>
      ) : null}
    </dl>
  );
}
