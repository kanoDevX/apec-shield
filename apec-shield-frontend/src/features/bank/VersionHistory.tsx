import { useQuery } from "@tanstack/react-query";
import { GitCompareArrows, History, RotateCcw } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Drawer } from "@/components/ui/Dialog";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useFormatDateTime } from "@/features/shared/hooks";
import { i18n } from "@/lib/i18n";
import { describeError } from "@/lib/errors";

import { bankApi, bankKeys, type BankQuestion } from "./api";
import { displayValue, wordDiff } from "./diff";

function DiffText({ before, after }: { before: string; after: string }) {
  const { t } = useTranslation("bank");
  const parts = wordDiff(before, after);
  return (
    <p className="text-sm leading-relaxed whitespace-pre-wrap">
      {parts.map((p, i) =>
        p.op === "same" ? (
          <span key={i}>{p.text}</span>
        ) : p.op === "add" ? (
          <ins key={i} className="diff-add no-underline">
            <span className="sr-only">{t("history.added")}: </span>
            {p.text}
          </ins>
        ) : (
          <del key={i} className="diff-del">
            <span className="sr-only">{t("history.removed")}: </span>
            {p.text}
          </del>
        ),
      )}
    </p>
  );
}

/** Version list, a word-level diff against the current version, and "Restore as new version". */
export function VersionHistory({
  question,
  open,
  onClose,
  onRestore,
}: {
  question: BankQuestion;
  open: boolean;
  onClose: () => void;
  onRestore: (versionNo: number) => Promise<void>;
}) {
  const { t } = useTranslation(["bank", "common"]);
  const format = useFormatDateTime();
  const [from, setFrom] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const versions = useQuery({
    queryKey: bankKeys.versions(question.id),
    queryFn: ({ signal }) => bankApi.versions(question.id, signal),
    enabled: open,
  });
  const to = question.currentVersionNo;
  const diff = useQuery({
    queryKey: [...bankKeys.versions(question.id), "diff", from, to],
    queryFn: ({ signal }) => bankApi.diff(question.id, from ?? to, to, signal),
    enabled: open && from !== null && from !== to,
  });

  const fieldName = (field: string) => {
    const key = `bank:history.fields.${field.charAt(0).toLowerCase()}${field.slice(1)}`;
    return i18n.exists(key) ? t(key as never) : t("bank:history.fields.other", { field });
  };

  return (
    <Drawer open={open} onClose={onClose} size="lg" title={t("bank:history.title")}>
      {versions.isError ? (
        <ErrorState message={describeError(versions.error).message} onRetry={() => void versions.refetch()} />
      ) : !versions.data ? (
        <Skeleton className="h-40 w-full" />
      ) : (
        <div className="flex flex-col gap-5">
          <ol className="relative flex flex-col gap-1 border-l border-line pl-4">
            {[...versions.data]
              .sort((a, b) => b.versionNo - a.versionNo)
              .map((v) => (
                <li key={v.id} className="relative">
                  <span
                    className={
                      v.isCurrent
                        ? "absolute top-3 -left-[21px] size-2.5 rounded-full bg-primary ring-4 ring-primary-tint"
                        : "absolute top-3 -left-[20px] size-2 rounded-full bg-line-strong"
                    }
                    aria-hidden="true"
                  />
                  <div
                    className={`flex flex-wrap items-center gap-2 rounded-[var(--radius-control)] px-2 py-1.5 ${from === v.versionNo ? "bg-primary-tint" : ""}`}
                  >
                    <span className="font-medium tabular">{t("bank:detail.version", { number: v.versionNo })}</span>
                    <span className="text-xs text-muted">{format.dateTime(v.createdAt)}</span>
                    {v.isCurrent ? (
                      <Badge tone="brand" icon={History}>
                        {t("bank:history.current")}
                      </Badge>
                    ) : (
                      <span className="ml-auto flex gap-1">
                        <Button
                          size="sm"
                          variant="ghost"
                          aria-pressed={from === v.versionNo}
                          leftIcon={<GitCompareArrows className="size-4" aria-hidden="true" />}
                          onClick={() => setFrom(v.versionNo)}
                        >
                          {t("bank:history.compare")}
                        </Button>
                        {question.canEdit ? (
                          <Button
                            size="sm"
                            variant="ghost"
                            loading={busy && from === v.versionNo}
                            leftIcon={<RotateCcw className="size-4" aria-hidden="true" />}
                            onClick={async () => {
                              setFrom(v.versionNo);
                              setBusy(true);
                              try {
                                await onRestore(v.versionNo);
                              } finally {
                                setBusy(false);
                              }
                            }}
                          >
                            {t("bank:history.restore")}
                          </Button>
                        ) : null}
                      </span>
                    )}
                  </div>
                </li>
              ))}
          </ol>

          {from !== null && from !== to ? (
            <section aria-labelledby="diff-title" className="flex flex-col gap-3">
              <h3 id="diff-title" className="text-sm font-semibold">
                {t("bank:history.comparing", { from, to })}
              </h3>
              {diff.isError ? (
                <ErrorState message={describeError(diff.error).message} />
              ) : !diff.data ? (
                <Skeleton className="h-24 w-full" />
              ) : diff.data.changes.length === 0 ? (
                <EmptyState title={t("bank:history.noChanges")} />
              ) : (
                <dl className="flex flex-col gap-3">
                  {diff.data.changes.map((c) => (
                    <div
                      key={c.field}
                      className="animate-[rise-in_var(--duration-medium)_var(--ease-entrance)_both] rounded-[var(--radius-control)] border border-line p-3"
                    >
                      <dt className="mb-1 text-xs font-semibold tracking-wide text-muted uppercase">
                        {fieldName(c.field)}
                      </dt>
                      <dd>
                        <DiffText before={displayValue(c.before)} after={displayValue(c.after)} />
                      </dd>
                    </div>
                  ))}
                </dl>
              )}
            </section>
          ) : null}
        </div>
      )}
    </Drawer>
  );
}
