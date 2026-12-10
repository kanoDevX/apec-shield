import "./locales";

import { Search } from "lucide-react";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { Modal } from "@/components/ui/Dialog";
import { Input } from "@/components/ui/Input";
import { EmptyState, Skeleton } from "@/components/ui/States";
import type { Question } from "@/features/teacher/api";
import { QuestionTypeIcon } from "@/features/teacher/builder/QuestionTypeIcon";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";
import { richTextToPlain } from "@/lib/sanitize";

import { bankApi, isAiSource, useBankQuestion, useBankSearch, useCategories } from "./api";
import { CategorySelect } from "./CategorySelect";
import { AiPill, Highlight } from "./parts";

/** Builder → "Add from bank": pick questions (category + search), preview one, copy them into the test. */
export function AddFromBankModal({
  testId,
  onClose,
  onAdded,
}: {
  testId: string;
  onClose: () => void;
  onAdded: (created: Question[]) => void;
}) {
  const { t } = useTranslation(["bank", "teacher", "common"]);
  const categories = useCategories();
  const [categoryId, setCategoryId] = useState<string | null>(null);
  const [text, setText] = useState("");
  const [query, setQuery] = useState("");
  const [picked, setPicked] = useState<string[]>([]);
  const [focus, setFocus] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const id = window.setTimeout(() => setQuery(text), 300);
    return () => window.clearTimeout(id);
  }, [text]);

  const results = useBankSearch({
    categoryId,
    includeSubcategories: true,
    query: query.trim() || null,
    page: 1,
    pageSize: 50,
  });
  const preview = useBankQuestion(focus);

  const add = async () => {
    setBusy(true);
    setError(null);
    try {
      onAdded(await bankApi.addFromBank(testId, picked));
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const toggle = (id: string, on: boolean) => setPicked((p) => (on ? [...p, id] : p.filter((x) => x !== id)));

  return (
    <Modal
      open
      onClose={onClose}
      size="xl"
      dismissible={!busy}
      title={t("bank:fromBank.title")}
      footer={
        <>
          {error ? (
            <p role="alert" className="mr-auto self-center text-sm text-danger">
              {error}
            </p>
          ) : null}
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button onClick={() => void add()} loading={busy} disabled={picked.length === 0}>
            {t("bank:fromBank.add", { count: picked.length })}
          </Button>
        </>
      }
    >
      <div className="grid gap-4 md:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]">
        <div className="flex min-w-0 flex-col gap-3">
          <div className="grid gap-3 sm:grid-cols-2">
            <CategorySelect
              label={t("bank:fromBank.category")}
              categories={categories.data ?? []}
              value={categoryId}
              onChange={setCategoryId}
              allLabel={t("bank:fromBank.allCategories")}
            />
            <Input
              label={t("bank:list.search")}
              type="search"
              leftIcon={<Search />}
              value={text}
              onChange={(e) => setText(e.target.value)}
            />
          </div>
          <div className="max-h-[50dvh] overflow-y-auto rounded-[var(--radius-control)] border border-line">
            {!results.data ? (
              <Skeleton className="m-3 h-32" />
            ) : results.data.items.length === 0 ? (
              <EmptyState icon={Search} title={t("bank:list.noResults")} />
            ) : (
              <ul className="divide-y divide-line">
                {results.data.items.map((q, i) => (
                  <li
                    key={q.id}
                    className={cn(
                      "flex items-start gap-2 px-3 py-2",
                      focus === q.id ? "bg-primary-tint" : "hover:bg-sunken/70",
                    )}
                  >
                    <Checkbox
                      checked={picked.includes(q.id)}
                      onChange={(e) => toggle(q.id, e.target.checked)}
                      label={<span className="sr-only">{t("bank:list.select", { number: i + 1 })}</span>}
                    />
                    <button
                      type="button"
                      className="flex min-w-0 flex-1 flex-col gap-1 text-left"
                      onClick={() => setFocus(q.id)}
                    >
                      <span className="line-clamp-2 text-sm">
                        <Highlight text={q.preview} query={query} />
                      </span>
                      <span className="flex items-center gap-2 text-xs text-muted">
                        <QuestionTypeIcon type={q.type} className="size-3.5 text-primary" />
                        {t(`teacher:types.${q.type}.name`)} · {t(`teacher:difficulty.${q.difficulty}`)} ·{" "}
                        {t("bank:list.version", { number: q.currentVersionNo })}
                        {isAiSource(q.source) ? <AiPill /> : null}
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
        <section
          aria-label={t("bank:fromBank.preview")}
          className="rounded-[var(--radius-card)] border border-line bg-sunken/40 p-4"
        >
          {!focus ? (
            <p className="text-sm text-muted">{t("bank:fromBank.pick")}</p>
          ) : !preview.data ? (
            <Skeleton className="h-40 w-full" />
          ) : (
            <div className="flex flex-col gap-3">
              <div className="flex items-center gap-2 text-sm font-semibold">
                <QuestionTypeIcon type={preview.data.current.type} className="size-4 text-primary" />
                {t(`teacher:types.${preview.data.current.type}.name`)}
                <Badge tone="neutral">{t("bank:detail.version", { number: preview.data.currentVersionNo })}</Badge>
              </div>
              <p className="text-sm whitespace-pre-line">{richTextToPlain(preview.data.current.text)}</p>
              {preview.data.current.options.length > 0 ? (
                <ul className="flex flex-col gap-1 text-sm">
                  {preview.data.current.options.map((o, i) => (
                    <li
                      key={i}
                      className={cn("rounded px-2 py-1", o.isCorrect ? "bg-success-tint text-success" : "bg-surface")}
                    >
                      {o.isCorrect ? "✓ " : ""}
                      {richTextToPlain(o.text)}
                    </li>
                  ))}
                </ul>
              ) : null}
              <p className="text-xs text-muted">
                {t("teacher:builder.points")}: {preview.data.current.points}
              </p>
            </div>
          )}
        </section>
      </div>
    </Modal>
  );
}
