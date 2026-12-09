import { ArrowDown, ArrowUp, ArrowUpDown, ChevronDown, ChevronRight, X } from "lucide-react";
import { Fragment, type ReactNode } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";

import { Skeleton } from "./States";

export type SortDirection = "asc" | "desc";
export type SortState = { key: string; direction: SortDirection } | null;

export type Column<Row> = {
  key: string;
  header: ReactNode;
  /** Plain-text header for aria labels (sort buttons). Defaults to header when it is a string. */
  headerText?: string;
  cell: (row: Row) => ReactNode;
  sortable?: boolean;
  align?: "left" | "right" | "center";
  className?: string;
  /** Hide on narrow screens. */
  hideBelow?: "sm" | "md" | "lg";
};

type Props<Row> = {
  caption: string;
  columns: readonly Column<Row>[];
  rows: readonly Row[];
  getRowId: (row: Row) => string;
  loading?: boolean;
  empty?: ReactNode;
  sort?: SortState;
  onSortChange?: (sort: SortState) => void;
  /** Row selection with a floating bulk-action bar (R2). */
  selection?: { selected: ReadonlySet<string>; onChange: (next: Set<string>) => void; actions: ReactNode };
  /** Expandable row details (R6). */
  expanded?: { ids: ReadonlySet<string>; onToggle: (id: string) => void; render: (row: Row) => ReactNode };
  onRowClick?: (row: Row) => void;
  toolbar?: ReactNode;
  footer?: ReactNode;
  stickyHeader?: boolean;
  dense?: boolean;
};

const HIDE = { sm: "hidden sm:table-cell", md: "hidden md:table-cell", lg: "hidden lg:table-cell" } as const;
const ALIGN = { left: "text-left", right: "text-right", center: "text-center" } as const;

export function nextSort(current: SortState, key: string): SortState {
  if (!current || current.key !== key) return { key, direction: "asc" };
  if (current.direction === "asc") return { key, direction: "desc" };
  return null;
}

export function Table<Row>({
  caption,
  columns,
  rows,
  getRowId,
  loading,
  empty,
  sort,
  onSortChange,
  selection,
  expanded,
  onRowClick,
  toolbar,
  footer,
  stickyHeader = true,
  dense,
}: Props<Row>) {
  const { t } = useTranslation();
  const pageIds = rows.map(getRowId);
  const selectedOnPage = selection ? pageIds.filter((id) => selection.selected.has(id)) : [];
  const allSelected = selection && pageIds.length > 0 && selectedOnPage.length === pageIds.length;
  const someSelected = selection && selectedOnPage.length > 0 && !allSelected;
  const colCount = columns.length + (selection ? 1 : 0) + (expanded ? 1 : 0);
  const cellPad = dense ? "px-3 py-2" : "px-4 py-3";

  const toggleAll = () => {
    if (!selection) return;
    const next = new Set(selection.selected);
    if (allSelected) pageIds.forEach((id) => next.delete(id));
    else pageIds.forEach((id) => next.add(id));
    selection.onChange(next);
  };

  const toggleOne = (id: string) => {
    if (!selection) return;
    const next = new Set(selection.selected);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    selection.onChange(next);
  };

  return (
    <div className="relative flex flex-col gap-3">
      {toolbar ? <div className="flex flex-wrap items-center gap-2">{toolbar}</div> : null}

      <div className="card overflow-x-auto">
        <table className="w-full border-collapse text-sm" aria-busy={loading || undefined}>
          <caption className="sr-only">{caption}</caption>
          <thead
            className={cn(
              "bg-sunken/60 text-left text-xs font-semibold text-muted",
              stickyHeader && "sticky top-0 z-10",
            )}
          >
            <tr className="border-b border-line">
              {expanded ? <th className="w-10" aria-hidden="true" /> : null}
              {selection ? (
                <th scope="col" className={cn("w-10", cellPad)}>
                  <input
                    type="checkbox"
                    className="size-4 accent-[var(--app-primary)]"
                    checked={!!allSelected}
                    ref={(el) => {
                      if (el) el.indeterminate = !!someSelected;
                    }}
                    onChange={toggleAll}
                    aria-label={t("table.selectAll")}
                  />
                </th>
              ) : null}
              {columns.map((col) => {
                const active = sort?.key === col.key ? sort.direction : null;
                const label = col.headerText ?? (typeof col.header === "string" ? col.header : col.key);
                return (
                  <th
                    key={col.key}
                    scope="col"
                    aria-sort={active === "asc" ? "ascending" : active === "desc" ? "descending" : undefined}
                    className={cn(
                      cellPad,
                      "whitespace-nowrap",
                      ALIGN[col.align ?? "left"],
                      col.hideBelow && HIDE[col.hideBelow],
                      col.className,
                    )}
                  >
                    {col.sortable && onSortChange ? (
                      <button
                        type="button"
                        onClick={() => onSortChange(nextSort(sort ?? null, col.key))}
                        className="-mx-1 inline-flex items-center gap-1 rounded px-1 hover:text-fg"
                        aria-label={t("table.sortBy", { column: label })}
                      >
                        {col.header}
                        {active === "asc" ? (
                          <ArrowUp className="size-3.5 text-primary" aria-hidden="true" />
                        ) : active === "desc" ? (
                          <ArrowDown className="size-3.5 text-primary" aria-hidden="true" />
                        ) : (
                          <ArrowUpDown className="size-3.5 opacity-50" aria-hidden="true" />
                        )}
                      </button>
                    ) : (
                      col.header
                    )}
                  </th>
                );
              })}
            </tr>
          </thead>
          <tbody>
            {loading ? (
              Array.from({ length: 5 }, (_, i) => (
                <tr key={`s${i}`} className="border-b border-line last:border-0">
                  <td colSpan={colCount} className={cellPad}>
                    <Skeleton className="h-4 w-full" />
                  </td>
                </tr>
              ))
            ) : rows.length === 0 ? (
              <tr>
                <td colSpan={colCount} className="p-0">
                  {empty ?? <p className="px-4 py-10 text-center text-sm text-muted">{t("table.empty")}</p>}
                </td>
              </tr>
            ) : (
              rows.map((row) => {
                const id = getRowId(row);
                const isSelected = selection?.selected.has(id) ?? false;
                const isOpen = expanded?.ids.has(id) ?? false;
                return (
                  <Fragment key={id}>
                    <tr
                      className={cn(
                        "border-b border-line last:border-0",
                        isSelected ? "bg-primary-tint" : "hover:bg-sunken/50",
                        onRowClick && "cursor-pointer",
                        isOpen && "border-b-0",
                      )}
                      onClick={onRowClick ? () => onRowClick(row) : undefined}
                    >
                      {expanded ? (
                        <td className="w-10 pl-3">
                          <button
                            type="button"
                            onClick={(e) => {
                              e.stopPropagation();
                              expanded.onToggle(id);
                            }}
                            aria-expanded={isOpen}
                            aria-label={isOpen ? t("table.collapseRow") : t("table.expandRow")}
                            className="rounded p-1 text-muted hover:bg-surface hover:text-fg"
                          >
                            {isOpen ? (
                              <ChevronDown className="size-4" aria-hidden="true" />
                            ) : (
                              <ChevronRight className="size-4" aria-hidden="true" />
                            )}
                          </button>
                        </td>
                      ) : null}
                      {selection ? (
                        <td className={cn("w-10", cellPad)} onClick={(e) => e.stopPropagation()}>
                          <input
                            type="checkbox"
                            className="size-4 accent-[var(--app-primary)]"
                            checked={isSelected}
                            onChange={() => toggleOne(id)}
                            aria-label={t("table.selectRow")}
                          />
                        </td>
                      ) : null}
                      {columns.map((col) => (
                        <td
                          key={col.key}
                          className={cn(
                            cellPad,
                            "text-fg",
                            ALIGN[col.align ?? "left"],
                            col.hideBelow && HIDE[col.hideBelow],
                            col.className,
                          )}
                        >
                          {col.cell(row)}
                        </td>
                      ))}
                    </tr>
                    {isOpen && expanded ? (
                      <tr className="border-b border-line bg-sunken/40 last:border-0">
                        <td colSpan={colCount} className="px-4 pt-1 pb-4 sm:pl-14">
                          {expanded.render(row)}
                        </td>
                      </tr>
                    ) : null}
                  </Fragment>
                );
              })
            )}
          </tbody>
        </table>
      </div>

      {footer}

      {selection && selection.selected.size > 0 ? (
        <div
          role="region"
          aria-label={t("table.bulkActions")}
          className="sticky bottom-4 z-20 mx-auto flex w-fit max-w-full flex-wrap items-center gap-2 rounded-full border border-line bg-raised py-1.5 pr-1.5 pl-4 text-sm shadow-high animate-[toast-in_var(--duration-medium-min)_var(--ease-entrance)]"
        >
          <span className="font-medium text-fg tabular-nums">
            {t("table.selected", { count: selection.selected.size })}
          </span>
          <span className="h-5 w-px bg-line" aria-hidden="true" />
          {selection.actions}
          <button
            type="button"
            onClick={() => selection.onChange(new Set())}
            className="rounded-full p-1.5 text-muted hover:bg-sunken hover:text-fg"
            aria-label={t("table.clearSelection")}
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </div>
      ) : null}
    </div>
  );
}
