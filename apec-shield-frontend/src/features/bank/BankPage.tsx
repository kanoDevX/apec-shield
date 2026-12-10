import "./locales";

import { useQueryClient } from "@tanstack/react-query";
import {
  Archive,
  ArchiveRestore,
  Download,
  FolderInput,
  FolderPlus,
  ListPlus,
  Plus,
  Search,
  Sparkles,
  Tag,
  Tags,
  Upload,
  X,
} from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useSearchParams } from "react-router";

import { Folder } from "@/components/fx/Folder";
import { GradualBlur } from "@/components/fx/GradualBlur";
import { Badge } from "@/components/ui/Badge";
import { Button, buttonClasses } from "@/components/ui/Button";
import { Checkbox, Switch } from "@/components/ui/Choice";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { PageHeader } from "@/components/ui/Header";
import { Input, Select } from "@/components/ui/Input";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { useFeature } from "@/features/shared/features";
import { type Difficulty, EDITABLE_TYPES, type QuestionType } from "@/features/teacher/api";
import { ChipInput } from "@/features/teacher/builder/editors";
import { AddQuestionMenu } from "@/features/teacher/builder/QuestionList";
import { QuestionTypeIcon } from "@/features/teacher/builder/QuestionTypeIcon";
import { cn } from "@/lib/cn";
import { describeError } from "@/lib/errors";
import { useFlipList } from "@/lib/motion/useFlipList";

import { AddToTestDialog } from "./AddToTestDialog";
import {
  type BankCategory,
  bankApi,
  bankKeys,
  type BankQuestionSummary,
  type BankSearch,
  type BulkBankAction,
  isAiSource,
  useBankSearch,
  useCategories,
} from "./api";
import { BankQuestionPanel, type PanelMode } from "./BankQuestionPanel";
import { canWrite, CategorySelect } from "./CategorySelect";
import { type CategoryAction, CategoryTree } from "./CategoryTree";
import { CategoryNameDialog, ExportDialog, ShareDialog } from "./dialogs";
import { ImportWizard } from "./ImportWizard";
import { AiPill, Highlight } from "./parts";

const PAGE = 30;
const DIFF_TONE = { Easy: "success", Medium: "info", Hard: "danger" } as const;

type Filters = {
  query: string;
  type: QuestionType | "";
  difficulty: Difficulty | "";
  tags: string;
  ai: boolean;
  unused: boolean;
  archived: boolean;
  sub: boolean;
};
const NO_FILTERS: Filters = {
  query: "",
  type: "",
  difficulty: "",
  tags: "",
  ai: false,
  unused: false,
  archived: false,
  sub: true,
};

function useDebounced<T>(value: T, ms = 300): T {
  const [v, setV] = useState(value);
  useEffect(() => {
    const id = window.setTimeout(() => setV(value), ms);
    return () => window.clearTimeout(id);
  }, [value, ms]);
  return v;
}

type Dialog =
  | { kind: "create"; parent: BankCategory | null }
  | { kind: "rename"; category: BankCategory }
  | { kind: "share"; category: BankCategory }
  | { kind: "export"; category: BankCategory }
  | { kind: "delete"; category: BankCategory }
  | { kind: "import" }
  | { kind: "bulk"; action: "Move" | "AddTags" | "RemoveTags" }
  | { kind: "addToTest" }
  | null;

/** Question bank: categories (left), questions (middle), the selected question (right). */
export function BankPage() {
  const { t } = useTranslation(["bank", "teacher", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const [params, setParams] = useSearchParams();
  const categoryId = params.get("category");
  const categories = useCategories();
  const aiOn = useFeature("AiQuestionGeneration");
  const [filters, setFilters] = useState<Filters>(NO_FILTERS);
  const [pages, setPages] = useState(1);
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [panel, setPanel] = useState<PanelMode | null>(null);
  const [dialog, setDialog] = useState<Dialog>(null);
  const listRef = useRef<HTMLUListElement>(null);

  const query = useDebounced(filters.query);
  const tagsText = useDebounced(filters.tags);
  const search: BankSearch = useMemo(
    () => ({
      categoryId,
      includeSubcategories: filters.sub,
      query: query.trim() || null,
      type: filters.type || null,
      difficulty: filters.difficulty || null,
      tags: tagsText
        .split(",")
        .map((x) => x.trim())
        .filter(Boolean),
      usedInTest: filters.unused ? false : null,
      createdByAi: filters.ai ? true : null,
      includeArchived: filters.archived,
      page: 1,
      pageSize: PAGE * pages,
    }),
    [categoryId, filters, query, tagsText, pages],
  );
  const results = useBankSearch(search);
  const items = results.data?.items ?? [];
  const { capture } = useFlipList(listRef, "[data-flip-id]", [results.data]);

  const changeFilters = (patch: Partial<Filters>) => {
    capture();
    setPages(1);
    setFilters((f) => ({ ...f, ...patch }));
  };
  const selectCategory = (id: string | null) => {
    capture();
    setPages(1);
    setSelected(new Set());
    setParams(id ? { category: id } : {}, { replace: true });
  };

  const list = categories.data ?? [];
  const current = list.find((c) => c.id === categoryId) ?? null;
  const refreshAll = () => void queryClient.invalidateQueries({ queryKey: bankKeys.all });

  const onAction = (action: CategoryAction, c: BankCategory) => {
    if (action === "newSub") setDialog({ kind: "create", parent: c });
    else if (action === "rename") setDialog({ kind: "rename", category: c });
    else if (action === "share") setDialog({ kind: "share", category: c });
    else if (action === "export") setDialog({ kind: "export", category: c });
    else setDialog({ kind: "delete", category: c });
  };

  const move = async (id: string, parentId: string | null) => {
    try {
      await bankApi.moveCategory(id, parentId);
      toast.show({ title: t("bank:tree.moved"), tone: "success" });
      refreshAll();
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    }
  };

  const bulk = async (action: BulkBankAction, extra: { categoryId?: string; tags?: string[] } = {}) => {
    try {
      const { affected } = await bankApi.bulk([...selected], action, extra);
      toast.show({ title: t("bank:bulk.done", { count: affected }), tone: "success" });
      capture();
      setSelected(new Set());
      setDialog(null);
      refreshAll();
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    }
  };

  const filtered =
    !!filters.query || !!filters.type || !!filters.difficulty || !!filters.tags || filters.ai || filters.unused;
  const writable = current ? canWrite(current) : list.some(canWrite);
  const allShown = items.length > 0 && items.every((i) => selected.has(i.id));

  return (
    <div className="flex flex-col gap-4">
      <PageHeader
        title={t("bank:title")}
        description={t("bank:description")}
        actions={
          <>
            {aiOn ? (
              <Link
                to={`/teacher/ai/generate${categoryId ? `?categoryId=${categoryId}` : ""}`}
                className={buttonClasses("ghost", "sm")}
              >
                <Sparkles className="size-4" aria-hidden="true" />
                {t("bank:toolbar.generate")}
              </Link>
            ) : null}
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<Upload className="size-4" aria-hidden="true" />}
              onClick={() => setDialog({ kind: "import" })}
            >
              {t("bank:toolbar.import")}
            </Button>
            {current ? (
              <Button
                size="sm"
                variant="secondary"
                leftIcon={<Download className="size-4" aria-hidden="true" />}
                onClick={() => setDialog({ kind: "export", category: current })}
              >
                {t("bank:toolbar.export")}
              </Button>
            ) : null}
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<FolderPlus className="size-4" aria-hidden="true" />}
              onClick={() => setDialog({ kind: "create", parent: null })}
            >
              {t("bank:toolbar.newCategory")}
            </Button>
          </>
        }
      />

      <div className="grid items-start gap-4 lg:grid-cols-[16rem_minmax(0,1fr)] xl:grid-cols-[16rem_minmax(0,1fr)_minmax(0,1.15fr)]">
        {/* Categories */}
        <aside className="card p-3 lg:sticky lg:top-4">
          <h2 className="mb-2 px-2 text-xs font-semibold tracking-wide text-muted uppercase">{t("bank:tree.title")}</h2>
          {categories.isError ? (
            <ErrorState message={describeError(categories.error).message} onRetry={() => void categories.refetch()} />
          ) : !categories.data ? (
            <Skeleton className="h-48 w-full" />
          ) : list.length === 0 ? (
            <div className="flex flex-col items-center gap-3 px-2 py-6 text-center">
              <p className="text-sm text-muted">{t("bank:tree.empty")}</p>
              <Button size="sm" onClick={() => setDialog({ kind: "create", parent: null })}>
                {t("bank:tree.createFirst")}
              </Button>
            </div>
          ) : (
            <CategoryTree
              categories={list}
              selectedId={categoryId}
              onSelect={selectCategory}
              onMove={(id, parent) => void move(id, parent)}
              onAction={onAction}
            />
          )}
        </aside>

        {/* Questions */}
        <section aria-labelledby="bank-list" className="card flex min-w-0 flex-col">
          <div className="flex flex-col gap-3 border-b border-line p-3">
            <div className="flex items-center gap-2">
              <h2 id="bank-list" className="flex-1 truncate text-sm font-semibold">
                {current ? current.name : t("bank:tree.all")}
                <span className="ml-2 font-normal text-muted tabular">
                  {results.data ? t("bank:list.count", { count: results.data.totalCount }) : ""}
                </span>
              </h2>
              {writable ? (
                <div className="w-44">
                  <AddQuestionMenu
                    label={t("bank:toolbar.newQuestion")}
                    onAdd={(type) =>
                      setPanel({
                        kind: "new",
                        type,
                        categoryId: current && canWrite(current) ? current.id : (list.find(canWrite)?.id ?? null),
                      })
                    }
                  />
                </div>
              ) : null}
            </div>
            <Input
              label={t("bank:list.search")}
              hideLabel
              type="search"
              placeholder={t("bank:list.search")}
              leftIcon={<Search />}
              value={filters.query}
              onChange={(e) => changeFilters({ query: e.target.value })}
            />
            <details className="group">
              <summary className="cursor-pointer text-xs font-medium text-muted select-none">
                {t("bank:list.filters")}
              </summary>
              <div className="mt-3 grid gap-3 sm:grid-cols-3">
                <Select
                  label={t("bank:list.type")}
                  value={filters.type}
                  onChange={(e) => changeFilters({ type: e.target.value as QuestionType | "" })}
                  options={[
                    { value: "", label: t("bank:list.anyType") },
                    ...EDITABLE_TYPES.map((type) => ({ value: type, label: t(`teacher:types.${type}.name`) })),
                  ]}
                />
                <Select
                  label={t("bank:list.difficulty")}
                  value={filters.difficulty}
                  onChange={(e) => changeFilters({ difficulty: e.target.value as Difficulty | "" })}
                  options={[
                    { value: "", label: t("bank:list.anyDifficulty") },
                    ...(["Easy", "Medium", "Hard"] as const).map((d) => ({
                      value: d,
                      label: t(`teacher:difficulty.${d}`),
                    })),
                  ]}
                />
                <Input
                  label={t("bank:list.tags")}
                  hint={t("bank:list.tagsHint")}
                  value={filters.tags}
                  onChange={(e) => changeFilters({ tags: e.target.value })}
                />
                <Switch checked={filters.ai} onChange={(v) => changeFilters({ ai: v })} label={t("bank:list.aiOnly")} />
                <Switch
                  checked={filters.unused}
                  onChange={(v) => changeFilters({ unused: v })}
                  label={t("bank:list.unused")}
                />
                <Switch
                  checked={filters.archived}
                  onChange={(v) => changeFilters({ archived: v })}
                  label={t("bank:list.archived")}
                />
                {current ? (
                  <Switch
                    checked={filters.sub}
                    onChange={(v) => changeFilters({ sub: v })}
                    label={t("bank:list.subcategories")}
                  />
                ) : null}
              </div>
            </details>
            {items.length > 0 ? (
              <Checkbox
                checked={allShown}
                onChange={(e) => setSelected(e.target.checked ? new Set(items.map((i) => i.id)) : new Set())}
                label={<span className="text-xs text-muted">{t("bank:list.selectAll")}</span>}
              />
            ) : null}
          </div>

          <div className="relative max-h-[calc(100dvh-16rem)] min-h-64 overflow-y-auto" aria-busy={results.isFetching}>
            <GradualBlur position="top" height={24} />
            {results.isError ? (
              <ErrorState message={describeError(results.error).message} onRetry={() => void results.refetch()} />
            ) : !results.data ? (
              <div className="flex flex-col gap-2 p-3" aria-label={t("bank:list.loading")}>
                {Array.from({ length: 6 }, (_, i) => (
                  <Skeleton key={i} className="h-16 w-full" />
                ))}
              </div>
            ) : items.length === 0 ? (
              filtered ? (
                <EmptyState icon={Search} title={t("bank:list.noResults")} />
              ) : (
                <div className="group flex flex-col items-center gap-4 px-6 py-12 text-center" tabIndex={-1}>
                  <Folder size={104} />
                  <div className="flex max-w-sm flex-col gap-1">
                    <p className="text-base font-semibold">{t("bank:list.emptyTitle")}</p>
                    <p className="text-sm text-muted">{t("bank:list.emptyText")}</p>
                  </div>
                  <Button
                    size="sm"
                    variant="secondary"
                    leftIcon={<Upload className="size-4" aria-hidden="true" />}
                    onClick={() => setDialog({ kind: "import" })}
                  >
                    {t("bank:toolbar.import")}
                  </Button>
                </div>
              )
            ) : (
              <ul ref={listRef} className="flex flex-col divide-y divide-line">
                {items.map((q, i) => (
                  <Row
                    key={q.id}
                    q={q}
                    number={i + 1}
                    query={query}
                    active={panel?.kind === "view" && panel.id === q.id}
                    checked={selected.has(q.id)}
                    onCheck={(on) =>
                      setSelected((s) => {
                        const next = new Set(s);
                        if (on) next.add(q.id);
                        else next.delete(q.id);
                        return next;
                      })
                    }
                    onOpen={() => setPanel({ kind: "view", id: q.id })}
                  />
                ))}
              </ul>
            )}
            {results.data && results.data.totalCount > items.length ? (
              <div className="flex justify-center p-3">
                <Button size="sm" variant="ghost" loading={results.isFetching} onClick={() => setPages((p) => p + 1)}>
                  {t("bank:list.loadMore")}
                </Button>
              </div>
            ) : null}
            <GradualBlur position="bottom" height={32} />
          </div>
        </section>

        {/* Detail */}
        <div className="min-w-0 lg:col-span-2 xl:col-span-1">
          {panel ? (
            <BankQuestionPanel
              mode={panel}
              categories={list}
              onCreated={(q) => setPanel({ kind: "view", id: q.id })}
              onArchived={() => setPanel(null)}
            />
          ) : (
            <div className="card hidden xl:block">
              <EmptyState icon={ListPlus} title={t("bank:detail.empty")} />
            </div>
          )}
        </div>
      </div>

      {/* Floating bulk bar (R2) */}
      {selected.size > 0 ? (
        <div
          role="toolbar"
          aria-label={t("bank:bulk.selected", { count: selected.size })}
          className="fixed inset-x-0 bottom-4 z-40 mx-auto flex w-fit max-w-[calc(100%-2rem)] animate-[toast-in_var(--duration-medium)_var(--ease-entrance)] flex-wrap items-center gap-2 rounded-full border border-line bg-surface px-4 py-2 shadow-high"
        >
          <span className="pr-2 text-sm font-semibold tabular">
            {t("bank:bulk.selected", { count: selected.size })}
          </span>
          <Button
            size="sm"
            variant="ghost"
            leftIcon={<FolderInput className="size-4" aria-hidden="true" />}
            onClick={() => setDialog({ kind: "bulk", action: "Move" })}
          >
            {t("bank:bulk.move")}
          </Button>
          <Button
            size="sm"
            variant="ghost"
            leftIcon={<Tag className="size-4" aria-hidden="true" />}
            onClick={() => setDialog({ kind: "bulk", action: "AddTags" })}
          >
            {t("bank:bulk.tag")}
          </Button>
          <Button
            size="sm"
            variant="ghost"
            leftIcon={<Tags className="size-4" aria-hidden="true" />}
            onClick={() => setDialog({ kind: "bulk", action: "RemoveTags" })}
          >
            {t("bank:bulk.untag")}
          </Button>
          {filters.archived ? (
            <Button
              size="sm"
              variant="ghost"
              leftIcon={<ArchiveRestore className="size-4" aria-hidden="true" />}
              onClick={() => void bulk("Restore")}
            >
              {t("bank:bulk.restore")}
            </Button>
          ) : null}
          <Button
            size="sm"
            variant="ghost"
            leftIcon={<Archive className="size-4" aria-hidden="true" />}
            onClick={() => void bulk("Archive")}
          >
            {t("bank:bulk.archive")}
          </Button>
          <Button
            size="sm"
            leftIcon={<Plus className="size-4" aria-hidden="true" />}
            onClick={() => setDialog({ kind: "addToTest" })}
          >
            {t("bank:bulk.addToTest")}
          </Button>
          <button
            type="button"
            aria-label={t("bank:bulk.clear")}
            onClick={() => setSelected(new Set())}
            className="ml-1 flex size-8 items-center justify-center rounded-full text-muted hover:bg-sunken hover:text-fg"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </div>
      ) : null}

      {dialog?.kind === "create" || dialog?.kind === "rename" ? (
        <CategoryNameDialog
          mode={dialog.kind}
          category={dialog.kind === "rename" ? dialog.category : undefined}
          parent={dialog.kind === "create" ? dialog.parent : undefined}
          onClose={() => setDialog(null)}
          onDone={(c) => {
            setDialog(null);
            refreshAll();
            selectCategory(c.id);
          }}
        />
      ) : null}
      {dialog?.kind === "share" ? <ShareDialog category={dialog.category} onClose={() => setDialog(null)} /> : null}
      {dialog?.kind === "export" ? <ExportDialog category={dialog.category} onClose={() => setDialog(null)} /> : null}
      {dialog?.kind === "import" ? (
        <ImportWizard
          categories={list}
          defaultCategoryId={current && canWrite(current) ? current.id : null}
          onClose={() => setDialog(null)}
          onImported={(id) => {
            setDialog(null);
            selectCategory(id);
          }}
        />
      ) : null}
      {dialog?.kind === "addToTest" ? (
        <AddToTestDialog questionIds={[...selected]} onClose={() => setDialog(null)} />
      ) : null}
      {dialog?.kind === "bulk" ? (
        <BulkDialog
          action={dialog.action}
          count={selected.size}
          categories={list}
          onClose={() => setDialog(null)}
          onRun={(extra) => bulk(dialog.action, extra)}
        />
      ) : null}
      <ConfirmDialog
        open={dialog?.kind === "delete"}
        onClose={() => setDialog(null)}
        title={dialog?.kind === "delete" ? t("bank:tree.deleteTitle", { name: dialog.category.name }) : ""}
        message={t("bank:tree.deleteText")}
        confirmLabel={t("bank:tree.archive")}
        onConfirm={async () => {
          if (dialog?.kind !== "delete") return;
          try {
            await bankApi.deleteCategory(dialog.category.id);
            toast.show({ title: t("bank:tree.deleted"), tone: "success" });
            if (categoryId === dialog.category.id) selectCategory(null);
            setDialog(null);
            refreshAll();
          } catch (e) {
            toast.show({ title: describeError(e).message, tone: "danger" });
          }
        }}
      />
    </div>
  );
}

function Row({
  q,
  number,
  query,
  active,
  checked,
  onCheck,
  onOpen,
}: {
  q: BankQuestionSummary;
  number: number;
  query: string;
  active: boolean;
  checked: boolean;
  onCheck: (on: boolean) => void;
  onOpen: () => void;
}) {
  const { t } = useTranslation(["bank", "teacher"]);
  return (
    <li
      data-flip-id={q.id}
      className={cn(
        "flex items-start gap-3 px-3 py-3 transition-colors",
        active ? "bg-primary-tint" : "hover:bg-sunken/70",
        q.isArchived && "opacity-60",
      )}
    >
      <Checkbox
        checked={checked}
        onChange={(e) => onCheck(e.target.checked)}
        label={<span className="sr-only">{t("bank:list.select", { number })}</span>}
      />
      <button type="button" onClick={onOpen} className="flex min-w-0 flex-1 flex-col gap-1.5 text-left">
        <span className="line-clamp-2 text-sm text-fg">
          <Highlight text={q.preview} query={query} />
        </span>
        <span className="flex flex-wrap items-center gap-1.5 text-xs text-muted">
          <span className="inline-flex items-center gap-1">
            <QuestionTypeIcon type={q.type} className="size-3.5 text-primary" />
            {t(`teacher:types.${q.type}.name`)}
          </span>
          <Badge tone={DIFF_TONE[q.difficulty]} dot>
            {t(`teacher:difficulty.${q.difficulty}`)}
          </Badge>
          <span className="tabular">{t("bank:list.version", { number: q.currentVersionNo })}</span>
          {isAiSource(q.source) ? <AiPill /> : null}
          {q.isArchived ? <Badge tone="neutral">{t("bank:list.archivedBadge")}</Badge> : null}
          {q.tags.slice(0, 4).map((tag) => (
            <span key={tag} className="rounded-full bg-sunken px-2 py-0.5">
              #{tag}
            </span>
          ))}
        </span>
      </button>
    </li>
  );
}

function BulkDialog({
  action,
  count,
  categories,
  onClose,
  onRun,
}: {
  action: "Move" | "AddTags" | "RemoveTags";
  count: number;
  categories: readonly BankCategory[];
  onClose: () => void;
  onRun: (extra: { categoryId?: string; tags?: string[] }) => Promise<void>;
}) {
  const { t } = useTranslation(["bank", "common"]);
  const [categoryId, setCategoryId] = useState<string | null>(null);
  const [tags, setTags] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const title =
    action === "Move"
      ? t("bank:bulk.moveTitle", { count })
      : action === "AddTags"
        ? t("bank:bulk.tagTitle", { count })
        : t("bank:bulk.untagTitle", { count });
  const ready = action === "Move" ? !!categoryId : tags.length > 0;
  return (
    <Modal
      open
      onClose={onClose}
      size="sm"
      dismissible={!busy}
      title={title}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            loading={busy}
            disabled={!ready}
            onClick={async () => {
              setBusy(true);
              try {
                await onRun(action === "Move" ? { categoryId: categoryId ?? "" } : { tags });
              } finally {
                setBusy(false);
              }
            }}
          >
            {action === "Move" ? t("bank:bulk.move") : action === "AddTags" ? t("bank:bulk.tag") : t("bank:bulk.untag")}
          </Button>
        </>
      }
    >
      {action === "Move" ? (
        <CategorySelect
          label={t("bank:bulk.target")}
          categories={categories}
          value={categoryId}
          onChange={setCategoryId}
          writableOnly
        />
      ) : (
        <ChipInput label={t("bank:detail.tags")} values={tags} onChange={setTags} max={20} />
      )}
    </Modal>
  );
}
