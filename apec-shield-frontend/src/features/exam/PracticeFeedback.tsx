import { CheckCircle2, CircleDashed, XCircle } from "lucide-react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";
import { richTextToPlain } from "@/lib/sanitize";

import type { PracticeFeedback as Feedback } from "./api";
import type { ViewQuestion } from "./questions/QuestionView";

/** The correct answer of a practice question as plain text lines (option texts, accepted answers, value). */
export function correctAnswerLines(question: ViewQuestion, feedback: Feedback): string[] {
  const byId = new Map(
    [...question.options, ...(question.lefts ?? []), ...(question.rights ?? [])].map((o) => [o.id, o.text]),
  );
  const lines: string[] = [];
  for (const id of feedback.correctOptionIds) lines.push(richTextToPlain(byId.get(id) ?? ""));
  for (const p of feedback.correctPairs)
    lines.push(`${richTextToPlain(byId.get(p.left) ?? "")} → ${richTextToPlain(byId.get(p.right) ?? "")}`);
  if (feedback.acceptedAnswers.length) lines.push(feedback.acceptedAnswers.join(" / "));
  for (const [blank, answers] of Object.entries(feedback.acceptedBlanks))
    lines.push(`${blank}: ${answers.join(" / ")}`);
  if (feedback.correctValue) lines.push(feedback.correctValue);
  return lines.filter((l) => l.trim() !== "");
}

/** Practice mode (ТЗ 10 §5): result with icon + text, fading in `fast`, the correct answer and the explanation. */
export function PracticeFeedback({ question, feedback }: { question: ViewQuestion; feedback: Feedback }) {
  const { t } = useTranslation("exam");
  const state = feedback.pendingManual ? "pending" : feedback.isCorrect ? "correct" : "wrong";
  const Icon = state === "correct" ? CheckCircle2 : state === "wrong" ? XCircle : CircleDashed;
  const lines = correctAnswerLines(question, feedback);

  return (
    <section
      role="status"
      aria-label={t("practice.feedback")}
      className={cn(
        "mt-5 flex animate-[fade-in_var(--duration-fast)_var(--ease-standard)_both] flex-col gap-3 rounded-[var(--radius-card)] border p-4 motion-reduce:animate-none",
        state === "correct" && "border-success/40 bg-success-tint",
        state === "wrong" && "border-danger/40 bg-danger-tint",
        state === "pending" && "border-info/40 bg-info-tint",
      )}
    >
      <p
        className={cn(
          "flex items-center gap-2 font-semibold",
          state === "correct" ? "text-success" : state === "wrong" ? "text-danger" : "text-info",
        )}
      >
        <Icon className="size-5 shrink-0" aria-hidden="true" />
        {t(`practice.${state}`)}
        <span className="ml-auto text-sm font-normal text-fg tabular-nums">
          {t("practice.points", { points: feedback.points, max: feedback.maxPoints })}
        </span>
      </p>
      {state !== "correct" && lines.length ? (
        <div className="text-sm text-fg">
          <p className="font-medium">{t("practice.correctAnswer")}</p>
          <ul className="mt-1 list-inside list-disc">
            {lines.map((l, i) => (
              <li key={i}>{l}</li>
            ))}
          </ul>
        </div>
      ) : null}
      {feedback.explanation ? (
        <div className="text-sm text-fg">
          <p className="font-medium">{t("practice.explanation")}</p>
          <p className="mt-1 whitespace-pre-line">{richTextToPlain(feedback.explanation)}</p>
        </div>
      ) : null}
    </section>
  );
}
