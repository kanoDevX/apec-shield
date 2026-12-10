import "./locales";

import { useQueryClient } from "@tanstack/react-query";
import { CheckCircle2, Dices, Plus, Trash2, TriangleAlert, XCircle } from "lucide-react";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { Checkbox, Switch } from "@/components/ui/Choice";
import { IconButton } from "@/components/ui/IconButton";
import { Select } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { type Difficulty, teacherKeys } from "@/features/teacher/api";
import { ChipInput } from "@/features/teacher/builder/editors";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";

import { bankApi, bankKeys, choose, type DrawRule, type SaveDrawRule, useCategories, useDrawRules } from "./api";
import { CategorySelect } from "./CategorySelect";

const toSave = (r: DrawRule): SaveDrawRule => ({
  categoryId: r.categoryId,
  count: r.count,
  includeSubcategories: r.includeSubcategories,
  difficulty: r.difficulty,
  tags: r.tags,
  pointsEach: r.pointsEach,
  balanceDifficulty: r.balanceDifficulty,
});

export type PoolStatus = "ok" | "small" | "short";

/** Pool vs. count: short (cannot draw), small (< 2×count: students often share questions), ok. */
export function poolStatus(pool: number, count: number): PoolStatus {
  if (pool < count) return "short";
  if (pool < count * 2) return "small";
  return "ok";
}

/** "Each student gets N questions, ~ C combinations": the product of C(pool, count) per rule. */
export function combinations(rules: readonly Pick<DrawRule, "poolSize" | "count">[]): number {
  return rules.reduce((acc, r) => acc * Math.max(choose(r.poolSize, r.count), 0), 1);
}

function PoolBadge({ pool, count }: { pool: number; count: number }) {
  const { t } = useTranslation("bank");
  const status = poolStatus(pool, count);
  const Icon = status === "ok" ? CheckCircle2 : status === "small" ? TriangleAlert : XCircle;
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-sm font-medium tabular",
        status === "ok" && "bg-success-tint text-success",
        status === "small" && "bg-warning-tint text-warning",
        status === "short" && "bg-danger-tint text-danger",
      )}
    >
      <Icon className="size-4" aria-hidden="true" />
      {status === "short"
        ? t("draw.poolShort", { count: pool, needed: count })
        : status === "ok"
          ? t("draw.poolOk", { count: pool })
          : t("draw.pool", { count: pool })}
    </span>
  );
}

/** Random-draw rules of a test (BE09): each student gets their own set from bank categories. */
export function DrawRules({ testId, readOnly }: { testId: string; readOnly: boolean }) {
  const { t } = useTranslation(["bank", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const rules = useDrawRules(testId);
  const categories = useCategories();
  const [adding, setAdding] = useState(false);

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: bankKeys.drawRules(testId) });
    void queryClient.invalidateQueries({ queryKey: teacherKeys.test(testId) });
  };

  const add = async () => {
    const first = categories.data?.[0];
    if (!first) return;
    setAdding(true);
    try {
      await bankApi.addDrawRule(testId, {
        categoryId: first.id,
        count: 5,
        includeSubcategories: true,
        difficulty: null,
        tags: [],
        pointsEach: null,
        balanceDifficulty: false,
      });
      refresh();
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setAdding(false);
    }
  };

  const list = [...(rules.data ?? [])].sort((a, b) => a.orderIndex - b.orderIndex);
  const totalQuestions = list.reduce((n, r) => n + r.count, 0);
  const fixedPoints = list.every((r) => r.pointsEach !== null);
  const totalPoints = list.reduce((n, r) => n + (r.pointsEach ?? 0) * r.count, 0);
  const combos = combinations(list);
  const anyShort = list.some((r) => poolStatus(r.poolSize, r.count) === "short");
  const combosText =
    combos > 1_000_000
      ? t("bank:draw.many")
      : new Intl.NumberFormat(undefined, { maximumFractionDigits: 0 }).format(combos);

  return (
    <section aria-labelledby="draw-title" className="card flex flex-col gap-4 p-5">
      <header className="flex flex-wrap items-start gap-3">
        <span className="inline-flex size-9 items-center justify-center rounded-[var(--radius-control)] bg-brand-50 text-primary dark:bg-primary/15">
          <Dices className="size-5" aria-hidden="true" />
        </span>
        <div className="flex flex-1 flex-col gap-0.5">
          <h2 id="draw-title" className="text-base font-semibold">
            {t("bank:draw.title")}
          </h2>
          <p className="text-sm text-muted">{readOnly ? t("bank:draw.readOnly") : t("bank:draw.description")}</p>
        </div>
        {readOnly ? null : (
          <Button
            size="sm"
            variant="secondary"
            loading={adding}
            disabled={!categories.data || categories.data.length === 0}
            leftIcon={<Plus className="size-4" aria-hidden="true" />}
            onClick={() => void add()}
          >
            {t("bank:draw.add")}
          </Button>
        )}
      </header>
      {categories.data && categories.data.length === 0 ? (
        <p className="text-sm text-muted">{t("bank:draw.noCategories")}</p>
      ) : null}
      {!rules.data ? (
        <Skeleton className="h-24 w-full" />
      ) : (
        <ol className="flex flex-col gap-3">
          {list.map((rule, i) => (
            <RuleCard
              key={rule.id}
              testId={testId}
              rule={rule}
              number={i + 1}
              readOnly={readOnly}
              categories={categories.data ?? []}
              onChanged={refresh}
            />
          ))}
        </ol>
      )}
      {list.length > 0 ? (
        <p
          className="rounded-[var(--radius-control)] bg-sunken px-4 py-3 text-sm font-medium tabular"
          aria-live="polite"
        >
          {anyShort
            ? t("bank:draw.summaryShort", { questions: totalQuestions })
            : fixedPoints
              ? t("bank:draw.summary", { questions: totalQuestions, points: totalPoints, combinations: combosText })
              : t("bank:draw.summaryVaries", { questions: totalQuestions, combinations: combosText })}
        </p>
      ) : null}
    </section>
  );
}

function RuleCard({
  testId,
  rule,
  number,
  readOnly,
  categories,
  onChanged,
}: {
  testId: string;
  rule: DrawRule;
  number: number;
  readOnly: boolean;
  categories: Parameters<typeof CategorySelect>[0]["categories"];
  onChanged: () => void;
}) {
  const { t } = useTranslation(["bank", "teacher"]);
  const toast = useToast();
  const [draft, setDraft] = useState<SaveDrawRule>(() => toSave(rule));
  const [busy, setBusy] = useState(false);

  useEffect(() => setDraft(toSave(rule)), [rule]);

  // Save shortly after the last change (counts are typed digit by digit).
  useEffect(() => {
    if (readOnly || JSON.stringify(draft) === JSON.stringify(toSave(rule))) return;
    const id = window.setTimeout(() => {
      setBusy(true);
      bankApi
        .updateDrawRule(testId, rule.id, draft)
        .then(onChanged)
        .catch((e: unknown) => toast.show({ title: describeError(e).message, tone: "danger" }))
        .finally(() => setBusy(false));
    }, 600);
    return () => window.clearTimeout(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- save on draft changes only
  }, [draft]);

  const set = (p: Partial<SaveDrawRule>) => setDraft((d) => ({ ...d, ...p }));
  const status = poolStatus(rule.poolSize, rule.count);

  return (
    <li
      className={cn(
        "flex animate-[rise-in_var(--duration-medium)_var(--ease-entrance)_both] flex-col gap-3 rounded-[var(--radius-card)] border p-4",
        status === "short" ? "border-danger/50" : status === "small" ? "border-warning/50" : "border-line",
      )}
      aria-busy={busy}
    >
      <div className="flex flex-wrap items-end gap-3">
        <span className="pb-2 text-sm font-semibold">{t("bank:draw.rule", { number })}</span>
        <div className="w-28">
          <NumberInput
            label={t("bank:draw.count")}
            value={draft.count}
            min={1}
            max={200}
            disabled={readOnly}
            onChange={(v) => set({ count: v ?? 1 })}
          />
        </div>
        <div className="min-w-56 flex-1">
          <CategorySelect
            label={t("bank:draw.category")}
            categories={categories}
            value={draft.categoryId}
            onChange={(id) => id && set({ categoryId: id })}
          />
        </div>
        <PoolBadge pool={rule.poolSize} count={rule.count} />
        {readOnly ? null : (
          <IconButton
            variant="danger"
            label={t("bank:draw.remove", { number })}
            icon={<Trash2 className="size-4" aria-hidden="true" />}
            onClick={() =>
              void bankApi
                .deleteDrawRule(testId, rule.id)
                .then(() => {
                  toast.show({ title: t("bank:draw.removed"), tone: "info" });
                  onChanged();
                })
                .catch((e: unknown) => toast.show({ title: describeError(e).message, tone: "danger" }))
            }
          />
        )}
      </div>
      {status === "small" ? (
        <p className="flex items-center gap-2 text-sm text-warning">
          <TriangleAlert className="size-4 shrink-0" aria-hidden="true" />
          {t("bank:draw.poolSmall", { needed: rule.count * 2 })}
        </p>
      ) : null}
      <div className="grid gap-3 sm:grid-cols-3">
        <Select
          label={t("bank:draw.difficulty")}
          value={draft.difficulty ?? ""}
          disabled={readOnly}
          onChange={(e) => set({ difficulty: (e.target.value || null) as Difficulty | null })}
          options={[
            { value: "", label: t("bank:draw.anyDifficulty") },
            ...(["Easy", "Medium", "Hard"] as const).map((d) => ({ value: d, label: t(`teacher:difficulty.${d}`) })),
          ]}
        />
        <NumberInput
          label={t("bank:draw.pointsEach")}
          hint={draft.pointsEach === null ? t("bank:draw.pointsKeep") : undefined}
          value={draft.pointsEach}
          min={0.5}
          max={100}
          step={0.5}
          decimals={1}
          disabled={readOnly}
          onChange={(v) => set({ pointsEach: v })}
        />
        <ChipInput
          label={t("bank:draw.tags")}
          values={draft.tags}
          onChange={(tags) => set({ tags })}
          max={10}
          disabled={readOnly}
        />
      </div>
      <div className="flex flex-wrap gap-x-6 gap-y-2">
        <Checkbox
          checked={draft.includeSubcategories}
          disabled={readOnly}
          onChange={(e) => set({ includeSubcategories: e.target.checked })}
          label={t("bank:draw.subcategories")}
        />
        <Switch
          checked={draft.balanceDifficulty}
          disabled={readOnly}
          onChange={(v) => set({ balanceDifficulty: v })}
          label={t("bank:draw.balance")}
          description={t("bank:draw.balanceHint")}
        />
      </div>
    </li>
  );
}
