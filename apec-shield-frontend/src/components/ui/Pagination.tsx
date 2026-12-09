import { ChevronLeft, ChevronRight, ChevronsLeft, ChevronsRight } from "lucide-react";
import { useId, useState } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";

import { controlBase } from "./Field";

type Props = {
  page: number; // 1-based
  pageSize: number;
  total: number;
  onPageChange: (page: number) => void;
  onPageSizeChange?: (size: number) => void;
  pageSizeOptions?: readonly number[];
};

/** Page numbers with ellipses: 1 … 4 5 [6] 7 8 … 16 */
export function pageWindow(page: number, pages: number): (number | "gap")[] {
  if (pages <= 7) return Array.from({ length: pages }, (_, i) => i + 1);
  const out: (number | "gap")[] = [1];
  const start = Math.max(2, page - 1);
  const end = Math.min(pages - 1, page + 1);
  if (start > 2) out.push("gap");
  for (let p = start; p <= end; p++) out.push(p);
  if (end < pages - 1) out.push("gap");
  out.push(pages);
  return out;
}

export function Pagination({
  page,
  pageSize,
  total,
  onPageChange,
  onPageSizeChange,
  pageSizeOptions = [10, 25, 50, 100],
}: Props) {
  const { t, i18n } = useTranslation();
  const pages = Math.max(1, Math.ceil(total / pageSize));
  const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(total, page * pageSize);
  const [jump, setJump] = useState("");
  const sizeId = useId();
  const jumpId = useId();
  const nf = new Intl.NumberFormat(i18n.language);

  const go = (p: number) => onPageChange(Math.min(pages, Math.max(1, p)));
  const navBtn =
    "inline-flex size-8 items-center justify-center rounded-lg text-muted hover:bg-sunken hover:text-fg disabled:opacity-40 disabled:hover:bg-transparent";

  return (
    <nav aria-label={t("pagination.label")} className="flex flex-wrap items-center justify-between gap-3 text-sm">
      <div className="flex items-center gap-3 text-muted">
        {onPageSizeChange ? (
          <span className="flex items-center gap-2">
            <label htmlFor={sizeId}>{t("pagination.show")}</label>
            <select
              id={sizeId}
              value={pageSize}
              onChange={(e) => onPageSizeChange(Number(e.target.value))}
              className={cn(controlBase, "h-8 w-auto pr-2")}
            >
              {pageSizeOptions.map((n) => (
                <option key={n} value={n}>
                  {n}
                </option>
              ))}
            </select>
          </span>
        ) : null}
        <span className="tabular-nums" aria-live="polite">
          {t("pagination.range", { from: nf.format(from), to: nf.format(to), total: nf.format(total) })}
        </span>
      </div>

      <div className="flex items-center gap-1">
        <button
          type="button"
          className={navBtn}
          onClick={() => go(1)}
          disabled={page <= 1}
          aria-label={t("pagination.first")}
        >
          <ChevronsLeft className="size-4" aria-hidden="true" />
        </button>
        <button
          type="button"
          className={navBtn}
          onClick={() => go(page - 1)}
          disabled={page <= 1}
          aria-label={t("pagination.previous")}
        >
          <ChevronLeft className="size-4" aria-hidden="true" />
        </button>
        <ul className="flex items-center gap-1">
          {pageWindow(page, pages).map((p, i) =>
            p === "gap" ? (
              <li key={`gap${i}`} className="px-1 text-muted" aria-hidden="true">
                …
              </li>
            ) : (
              <li key={p}>
                <button
                  type="button"
                  onClick={() => go(p)}
                  aria-current={p === page ? "page" : undefined}
                  aria-label={t("pagination.page", { page: p })}
                  className={cn(
                    "inline-flex h-8 min-w-8 items-center justify-center rounded-lg px-2 tabular-nums",
                    p === page
                      ? "border border-primary bg-primary-tint font-semibold text-primary"
                      : "text-fg hover:bg-sunken",
                  )}
                >
                  {p}
                </button>
              </li>
            ),
          )}
        </ul>
        <button
          type="button"
          className={navBtn}
          onClick={() => go(page + 1)}
          disabled={page >= pages}
          aria-label={t("pagination.next")}
        >
          <ChevronRight className="size-4" aria-hidden="true" />
        </button>
        <button
          type="button"
          className={navBtn}
          onClick={() => go(pages)}
          disabled={page >= pages}
          aria-label={t("pagination.last")}
        >
          <ChevronsRight className="size-4" aria-hidden="true" />
        </button>
        {pages > 7 ? (
          <form
            className="ml-2 flex items-center gap-2 text-muted"
            onSubmit={(e) => {
              e.preventDefault();
              const n = Number.parseInt(jump, 10);
              if (Number.isFinite(n)) go(n);
              setJump("");
            }}
          >
            <label htmlFor={jumpId}>{t("pagination.jumpTo")}</label>
            <input
              id={jumpId}
              inputMode="numeric"
              value={jump}
              onChange={(e) => setJump(e.target.value.replace(/\D/g, ""))}
              className={cn(controlBase, "h-8 w-14 text-center tabular-nums")}
            />
          </form>
        ) : null}
      </div>
    </nav>
  );
}
