import "./locales";

import { RotateCcw } from "lucide-react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import { Bar, BarChart, CartesianGrid, Cell, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";

import { buttonClasses } from "@/components/ui/Button";
import type { StudentResult } from "@/features/student/api";
import { useCountTo } from "@/lib/motion/useCountTo";
import { prefersReducedMotion } from "@/lib/motion/setup";

/** Per-question share of points, 0–100 (null while a question waits for the teacher). */
export function practiceBars(result: StudentResult): { name: number; value: number | null; correct: boolean | null }[] {
  return (result.review ?? []).map((q) => ({
    name: q.position,
    value: q.pointsAwarded === null || q.points <= 0 ? null : Math.round((q.pointsAwarded / q.points) * 100),
    correct: q.isCorrect,
  }));
}

/**
 * Practice result (ТЗ 10 §5): the score counts up once, a per-question chart animates once, and "Try again".
 * Loaded only for practice tests, so the chart library never reaches exam or quiz pages.
 */
export default function PracticeProgress({ result }: { result: StudentResult }) {
  const { t } = useTranslation("sessions");
  const percent = result.percent === null ? null : Math.round(result.percent);
  const countRef = useCountTo<HTMLSpanElement>(percent ?? 0, { suffix: " %" });
  const bars = practiceBars(result);
  const animate = !prefersReducedMotion();

  return (
    <section
      aria-labelledby="practice-progress"
      className="flex flex-col gap-4 rounded-[var(--radius-card)] border border-line bg-surface p-5"
    >
      <div className="flex flex-wrap items-center gap-4">
        <div className="mr-auto">
          <h2 id="practice-progress" className="text-base font-semibold text-fg">
            {t("practiceResult.progress")}
          </h2>
          <p className="text-sm text-muted">{t("practiceResult.progressText")}</p>
        </div>
        {percent !== null ? (
          <span ref={countRef} className="font-mono text-3xl font-semibold tabular-nums text-fg">
            {percent} %
          </span>
        ) : null}
        <Link to={`/student/tests/${result.testId}`} className={buttonClasses("primary")}>
          <RotateCcw className="size-4" aria-hidden="true" />
          {t("practiceResult.tryAgain")}
        </Link>
      </div>
      {bars.length ? (
        <figure className="h-56 w-full" aria-label={t("practiceResult.progress")}>
          <ResponsiveContainer width="100%" height="100%">
            <BarChart data={bars} margin={{ top: 8, right: 8, bottom: 0, left: -16 }}>
              <CartesianGrid vertical={false} stroke="var(--color-line)" />
              <XAxis
                dataKey="name"
                tickFormatter={(n: number) => t("practiceResult.question", { n })}
                tick={{ fill: "var(--color-muted)", fontSize: 12 }}
                axisLine={false}
                tickLine={false}
              />
              <YAxis
                domain={[0, 100]}
                tick={{ fill: "var(--color-muted)", fontSize: 12 }}
                axisLine={false}
                tickLine={false}
              />
              <Tooltip
                formatter={(v) => [`${String(v)} %`, t("practiceResult.points")]}
                labelFormatter={(n) => t("practiceResult.question", { n: Number(n) })}
              />
              <Bar dataKey="value" radius={[6, 6, 0, 0]} isAnimationActive={animate} animationDuration={600}>
                {bars.map((b) => (
                  <Cell
                    key={b.name}
                    fill={
                      b.correct === false
                        ? "var(--color-danger)"
                        : b.correct
                          ? "var(--color-primary)"
                          : "var(--color-info)"
                    }
                  />
                ))}
              </Bar>
            </BarChart>
          </ResponsiveContainer>
        </figure>
      ) : null}
    </section>
  );
}
