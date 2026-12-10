import { Braces, CheckCircle2, FlaskConical, Plus, RefreshCw, Trash2, TriangleAlert } from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/Dialog";
import { Field } from "@/components/ui/Field";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { bankApi, type CalculatedDefinition, type CalculatedPreview, type ContentLanguage } from "@/features/bank/api";
import "@/features/bank/locales";
import { type FieldError, isApiError } from "@/lib/api";
import { cn } from "@/lib/cn";
import { describeError, fieldErrorMessage } from "@/lib/errors";
import { currentLanguage } from "@/lib/i18n";
import { escapeHtml, richTextToPlain } from "@/lib/sanitize";

import {
  CALC_CONSTANTS,
  CALC_FUNCTIONS,
  CALC_TEMPLATES,
  type CalcTemplateId,
  insertAt,
  MAX_VARIABLES,
  missingPlaceholders,
  toDefinition,
  tokenizeFormula,
  toKey,
  variable,
  variableProblems,
} from "./calculatedModel";
import type { QuestionDraft } from "./questionModel";

type Props = {
  draft: QuestionDraft;
  onChange: (patch: Partial<QuestionDraft>) => void;
  readOnly: boolean;
  /** Inserts text at the caret of the question text editor (for `{name}` placeholders). */
  insertText?: ((text: string) => void) | undefined;
};

const LANG: Record<string, ContentLanguage> = { en: "En", ru: "Ru", kk: "Kk" };
const TOKEN_CLASS = {
  variable: "font-semibold text-primary",
  function: "text-info",
  constant: "text-info italic",
  number: "text-fg",
  operator: "text-muted",
  space: "",
  unknown: "text-danger underline decoration-wavy",
} as const;

/** Formula with syntax colours drawn behind a transparent textarea (same font and box). */
function FormulaInput({
  value,
  names,
  errorAt,
  onChange,
  disabled,
  inputRef,
  a11y,
}: {
  value: string;
  names: readonly string[];
  errorAt: number | null;
  onChange: (v: string) => void;
  disabled: boolean;
  inputRef: React.RefObject<HTMLTextAreaElement | null>;
  a11y: Record<string, unknown>;
}) {
  const backdrop = useRef<HTMLDivElement>(null);
  const tokens = useMemo(() => tokenizeFormula(value, names), [value, names]);
  let offset = 0;
  const box =
    "min-h-16 w-full whitespace-pre-wrap break-all rounded-[var(--radius-control)] border px-3 py-2 font-mono text-[15px] leading-7";
  return (
    <div className="relative">
      <div
        ref={backdrop}
        aria-hidden="true"
        className={cn(box, "pointer-events-none absolute inset-0 overflow-hidden border-transparent")}
      >
        {tokens.map((tok, i) => {
          const start = offset;
          offset += tok.text.length;
          const hit = errorAt !== null && errorAt >= start && errorAt < offset;
          return (
            <span
              key={i}
              className={cn(TOKEN_CLASS[tok.kind], hit && "rounded-sm bg-danger-tint text-danger ring-1 ring-danger")}
            >
              {tok.text}
            </span>
          );
        })}
        {errorAt !== null && errorAt >= value.length ? (
          <span className="ml-0.5 inline-block h-5 w-2 translate-y-1 rounded-sm bg-danger/60" />
        ) : null}
        {"\n"}
      </div>
      <textarea
        ref={inputRef}
        rows={2}
        spellCheck={false}
        autoCapitalize="off"
        autoComplete="off"
        value={value}
        disabled={disabled}
        onChange={(e) => onChange(e.target.value)}
        onScroll={(e) => {
          if (backdrop.current) backdrop.current.scrollTop = e.currentTarget.scrollTop;
        }}
        className={cn(
          box,
          "relative resize-none border-line bg-transparent text-transparent caret-fg outline-none selection:bg-primary/25 focus-visible:border-primary focus-visible:ring-2 focus-visible:ring-primary/30 disabled:opacity-60",
          errorAt !== null && "border-danger",
        )}
        {...a11y}
      />
    </div>
  );
}

export function CalculatedEditor({ draft, onChange, readOnly, insertText }: Props) {
  const { t } = useTranslation(["bank", "teacher", "common"]);
  const def = useMemo(() => toDefinition(draft.rawKey), [draft.rawKey]);
  const set = (next: Partial<CalculatedDefinition>) => onChange({ rawKey: toKey({ ...def, ...next }) });
  const formulaRef = useRef<HTMLTextAreaElement>(null);
  const names = useMemo(() => def.variables.map((v) => v.name), [def.variables]);
  const rowProblems = variableProblems(def.variables);
  const missing = missingPlaceholders(draft.text, def.variables);
  const [template, setTemplate] = useState<CalcTemplateId | null>(null);

  const [preview, setPreview] = useState<CalculatedPreview | null>(null);
  const [previewError, setPreviewError] = useState<FieldError | null>(null);
  const [otherError, setOtherError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [round, setRound] = useState(0);
  const keyJson = JSON.stringify(draft.rawKey);
  const clientOk = rowProblems.every((p) => p === null) && def.variables.length > 0 && def.formula.trim() !== "";

  useEffect(() => {
    if (!clientOk) {
      setPreview(null);
      setPreviewError(null);
      return;
    }
    let live = true;
    const timer = window.setTimeout(() => {
      setLoading(true);
      bankApi
        .calculatedPreview(toDefinition(draft.rawKey), draft.text, LANG[currentLanguage()] ?? "En", 5)
        .then((result) => {
          if (!live) return;
          setPreview(result);
          setPreviewError(null);
          setOtherError(null);
        })
        .catch((error: unknown) => {
          if (!live) return;
          setPreview(null);
          const fe = isApiError(error) ? error.fieldErrors[0] : undefined;
          setPreviewError(fe ?? null);
          setOtherError(fe ? null : describeError(error).message);
        })
        .finally(() => live && setLoading(false));
    }, 450);
    return () => {
      live = false;
      window.clearTimeout(timer);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- keyJson/text describe the request
  }, [keyJson, draft.text, clientOk, round]);

  const errorAt = previewError?.values?.position ?? null;
  const formulaError = previewError
    ? errorAt !== null
      ? t("bank:calc.errorAt", { message: fieldErrorMessage(previewError), position: errorAt + 1 })
      : fieldErrorMessage(previewError)
    : undefined;

  const insertIntoFormula = (snippet: string) => {
    const el = formulaRef.current;
    const { value, caret } = insertAt(
      def.formula,
      snippet,
      el?.selectionStart ?? def.formula.length,
      el?.selectionEnd ?? undefined,
    );
    set({ formula: value });
    requestAnimationFrame(() => {
      el?.focus();
      el?.setSelectionRange(caret, caret);
    });
  };

  const applyTemplate = (id: CalcTemplateId) => {
    onChange({
      text: `<p>${escapeHtml(t(`bank:calc.templateText.${id}`))}</p>`,
      rawKey: toKey(CALC_TEMPLATES[id]),
    });
    setTemplate(null);
  };

  return (
    <section className="flex flex-col gap-5" aria-label={t("bank:calc.type")}>
      <p className="flex items-start gap-2 rounded-[var(--radius-control)] bg-brand-50 px-3 py-2 text-sm text-fg dark:bg-primary/15">
        <Braces className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
        {t("bank:calc.intro")}
      </p>

      {readOnly ? null : (
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-sm font-medium text-muted">{t("bank:calc.templates")}:</span>
          {(Object.keys(CALC_TEMPLATES) as CalcTemplateId[]).map((id) => (
            <Button
              key={id}
              size="sm"
              variant="secondary"
              leftIcon={<FlaskConical className="size-4" aria-hidden="true" />}
              onClick={() => setTemplate(id)}
            >
              {t(`bank:calc.template.${id}`)}
            </Button>
          ))}
        </div>
      )}

      <fieldset className="flex flex-col gap-2">
        <legend className="mb-2 text-sm font-semibold text-fg">{t("bank:calc.variables")}</legend>
        <div className="overflow-x-auto rounded-[var(--radius-control)] border border-line">
          <table className="w-full min-w-[600px] table-fixed text-sm">
            <thead className="bg-sunken text-left text-xs text-muted">
              <tr>
                {(["name", "min", "max", "step", "decimals", "unit"] as const).map((c) => (
                  <th
                    key={c}
                    scope="col"
                    className={cn(
                      "px-2 py-2 font-medium",
                      c === "name" ? "w-[22%]" : c === "decimals" ? "w-[11%]" : "w-[15%]",
                    )}
                  >
                    {t(`bank:calc.columns.${c}`)}
                  </th>
                ))}
                <th scope="col" className="w-10">
                  <span className="sr-only">{t("common:actions.delete")}</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {def.variables.map((v, i) => {
                const problem = rowProblems[i];
                const patchVar = (p: Partial<typeof v>) =>
                  set({ variables: def.variables.map((x, j) => (j === i ? { ...x, ...p } : x)) });
                return (
                  <tr key={i} className="border-t border-line align-top">
                    <td className="px-2 py-2">
                      <Input
                        label={t("bank:calc.columns.name")}
                        hideLabel
                        className="font-mono"
                        value={v.name}
                        maxLength={16}
                        disabled={readOnly}
                        onChange={(e) => patchVar({ name: e.target.value.replace(/\s/g, "") })}
                        error={
                          problem === "nameInvalid" || problem === "nameDuplicate"
                            ? t(`bank:calc.errors.${problem}`)
                            : undefined
                        }
                      />
                    </td>
                    {(["min", "max", "step"] as const).map((f) => (
                      <td key={f} className="px-2 py-2">
                        <NumberInput
                          label={`${t(`bank:calc.columns.${f}`)} ${v.name}`}
                          value={v[f]}
                          compact
                          decimals={6}
                          step={v.step || 1}
                          disabled={readOnly}
                          onChange={(n) => patchVar({ [f]: n ?? 0 })}
                          error={
                            (f === "max" && problem === "range") || (f === "step" && problem === "step")
                              ? t(`bank:calc.errors.${problem}`)
                              : undefined
                          }
                        />
                      </td>
                    ))}
                    <td className="px-2 py-2">
                      <NumberInput
                        label={`${t("bank:calc.columns.decimals")} ${v.name}`}
                        value={v.decimals}
                        compact
                        min={0}
                        max={6}
                        disabled={readOnly}
                        onChange={(n) => patchVar({ decimals: n ?? 0 })}
                        error={problem === "decimals" ? t("bank:calc.errors.decimals") : undefined}
                      />
                    </td>
                    <td className="px-2 py-2">
                      <Input
                        label={`${t("bank:calc.columns.unit")} ${v.name}`}
                        hideLabel
                        value={v.unit ?? ""}
                        maxLength={20}
                        disabled={readOnly}
                        onChange={(e) => patchVar({ unit: e.target.value || null })}
                      />
                    </td>
                    <td className="px-1 py-2">
                      {readOnly ? null : (
                        <IconButton
                          size="sm"
                          variant="danger"
                          label={t("bank:calc.removeVariable", { name: v.name })}
                          icon={<Trash2 className="size-4" aria-hidden="true" />}
                          disabled={def.variables.length <= 1}
                          onClick={() => set({ variables: def.variables.filter((_, j) => j !== i) })}
                        />
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        {readOnly ? null : (
          <Button
            size="sm"
            variant="ghost"
            className="self-start"
            leftIcon={<Plus className="size-4" aria-hidden="true" />}
            disabled={def.variables.length >= MAX_VARIABLES}
            onClick={() => {
              const used = new Set(names);
              const name = "xyzuvwpq".split("").find((c) => !used.has(c)) ?? `v${def.variables.length + 1}`;
              set({ variables: [...def.variables, variable(name)] });
            }}
          >
            {t("bank:calc.addVariable")}
          </Button>
        )}
      </fieldset>

      {names.length > 0 ? (
        <div className="flex flex-wrap items-center gap-2" role="group" aria-label={t("bank:calc.insertVariable")}>
          <span className="text-sm text-muted">{t("bank:calc.insertVariable")}:</span>
          {names.map((name) => (
            <button
              key={name}
              type="button"
              disabled={readOnly || !insertText}
              onMouseDown={(e) => e.preventDefault()}
              onClick={() => insertText?.(`{${name}}`)}
              className="rounded-full border border-primary/30 bg-brand-50 px-2.5 py-0.5 font-mono text-sm text-primary transition-colors hover:bg-primary hover:text-on-primary disabled:opacity-50 dark:bg-primary/15"
            >
              {`{${name}}`}
            </button>
          ))}
        </div>
      ) : null}
      {missing.length > 0 ? (
        <p className="flex items-center gap-2 text-sm text-warning" role="status">
          <TriangleAlert className="size-4" aria-hidden="true" />
          {t("bank:calc.errors.missingInText", { names: missing.map((n) => `{${n}}`).join(", ") })}
        </p>
      ) : null}

      <Field label={t("bank:calc.formula")} hint={t("bank:calc.formulaHint")} error={formulaError} required>
        {(a11y) => (
          <FormulaInput
            value={def.formula}
            names={names}
            errorAt={errorAt}
            onChange={(formula) => set({ formula })}
            disabled={readOnly}
            inputRef={formulaRef}
            a11y={a11y}
          />
        )}
      </Field>
      {readOnly ? null : (
        <div className="flex flex-wrap gap-1.5" role="group" aria-label={t("bank:calc.functions")}>
          {names.map((name) => (
            <button
              key={`v-${name}`}
              type="button"
              onClick={() => insertIntoFormula(name)}
              className="rounded-[var(--radius-control)] border border-primary/30 px-2 py-0.5 font-mono text-xs font-semibold text-primary hover:bg-brand-50 dark:hover:bg-primary/15"
            >
              {name}
            </button>
          ))}
          {CALC_FUNCTIONS.map((fn) => (
            <button
              key={fn}
              type="button"
              aria-label={t("bank:calc.insertFunction", { name: fn })}
              onClick={() => insertIntoFormula(`${fn}(`)}
              className="rounded-[var(--radius-control)] border border-line px-2 py-0.5 font-mono text-xs text-info hover:bg-sunken"
            >
              {fn}()
            </button>
          ))}
          {CALC_CONSTANTS.map((c) => (
            <button
              key={c}
              type="button"
              onClick={() => insertIntoFormula(c)}
              className="rounded-[var(--radius-control)] border border-line px-2 py-0.5 font-mono text-xs italic text-info hover:bg-sunken"
            >
              {c}
            </button>
          ))}
        </div>
      )}

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        <Select
          label={t("bank:calc.tolerance")}
          value={def.tolerance.type}
          disabled={readOnly}
          options={(["Absolute", "Relative"] as const).map((v) => ({
            value: v,
            label: t(`bank:calc.toleranceType.${v}`),
          }))}
          onChange={(e) =>
            set({
              tolerance: {
                type: e.target.value as "Absolute" | "Relative",
                value: e.target.value === "Relative" ? Math.min(def.tolerance.value, 1) : def.tolerance.value,
              },
            })
          }
        />
        <NumberInput
          label={def.tolerance.type === "Relative" ? "± %" : "±"}
          value={def.tolerance.type === "Relative" ? def.tolerance.value * 100 : def.tolerance.value}
          min={0}
          {...(def.tolerance.type === "Relative" ? { max: 100 } : {})}
          decimals={4}
          step={def.tolerance.type === "Relative" ? 0.5 : 0.01}
          disabled={readOnly}
          onChange={(n) =>
            set({
              tolerance: { ...def.tolerance, value: def.tolerance.type === "Relative" ? (n ?? 0) / 100 : (n ?? 0) },
            })
          }
        />
        <NumberInput
          label={t("bank:calc.answerDecimals")}
          value={def.answerDecimals}
          min={0}
          max={10}
          disabled={readOnly}
          onChange={(n) => set({ answerDecimals: n ?? 0 })}
        />
        <Input
          label={t("bank:calc.unit")}
          optional
          value={def.unit ?? ""}
          maxLength={20}
          disabled={readOnly}
          onChange={(e) => set({ unit: e.target.value || null })}
        />
      </div>
      <Input
        label={t("bank:calc.group")}
        hint={t("bank:calc.groupHint")}
        optional
        className="font-mono"
        value={def.sharedVariableGroup ?? ""}
        maxLength={32}
        disabled={readOnly}
        onChange={(e) => set({ sharedVariableGroup: e.target.value.replace(/[^A-Za-z0-9_-]/g, "") || null })}
      />

      <section
        className="rounded-[var(--radius-card)] border border-line"
        aria-labelledby="calc-preview"
        aria-busy={loading}
      >
        <header className="flex flex-wrap items-center gap-2 border-b border-line px-4 py-2">
          <h3 id="calc-preview" className="text-sm font-semibold">
            {t("bank:calc.preview")}
          </h3>
          <span className="text-xs text-muted">{t("bank:calc.previewHint")}</span>
          <Button
            size="sm"
            variant="ghost"
            className="ml-auto"
            disabled={!clientOk}
            loading={loading}
            leftIcon={<RefreshCw className="size-4" aria-hidden="true" />}
            onClick={() => setRound((r) => r + 1)}
          >
            {t("bank:calc.refresh")}
          </Button>
        </header>
        {otherError ? <p className="px-4 py-3 text-sm text-danger">{otherError}</p> : null}
        {preview ? (
          <>
            <ol className="divide-y divide-line">
              {preview.samples.map((s, i) => (
                <li
                  key={`${round}-${i}`}
                  className="grid animate-[rise-in_var(--duration-medium)_var(--ease-entrance)_both] gap-2 px-4 py-3 sm:grid-cols-[7rem_1fr_auto]"
                  style={{ animationDelay: `${i * 50}ms` }}
                >
                  <span className="text-xs font-medium text-muted">{t("bank:calc.sample", { number: i + 1 })}</span>
                  <div className="flex min-w-0 flex-col gap-1">
                    <span className="flex flex-wrap gap-x-3 gap-y-1 font-mono text-xs tabular text-muted">
                      {Object.entries(s.values).map(([k, v]) => (
                        <span key={k}>
                          <span className="text-primary">{k}</span> = {v}
                        </span>
                      ))}
                    </span>
                    {s.text ? <p className="text-sm text-fg">{richTextToPlain(s.text)}</p> : null}
                  </div>
                  <span className="font-mono text-base font-semibold tabular text-fg sm:text-right">
                    {s.expectedText}
                    {def.unit ? <span className="ml-1 text-sm font-normal text-muted">{def.unit}</span> : null}
                  </span>
                </li>
              ))}
            </ol>
            <footer className="flex flex-col gap-1 border-t border-line px-4 py-2 text-sm">
              {preview.stable ? (
                <span className="flex items-center gap-2 text-success">
                  <CheckCircle2 className="size-4" aria-hidden="true" />
                  {t("bank:calc.stable")}
                </span>
              ) : (
                <span className="flex items-center gap-2 text-warning">
                  <TriangleAlert className="size-4" aria-hidden="true" />
                  {t("bank:calc.unstable")}
                </span>
              )}
              {preview.unusedVariables.length > 0 ? (
                <span className="text-muted">
                  {t("bank:calc.unused", { names: preview.unusedVariables.join(", ") })}
                </span>
              ) : null}
            </footer>
          </>
        ) : null}
      </section>

      <ConfirmDialog
        open={template !== null}
        onClose={() => setTemplate(null)}
        onConfirm={() => {
          if (template) applyTemplate(template);
        }}
        title={template ? t(`bank:calc.template.${template}`) : ""}
        message={t("bank:calc.templateReplace")}
        confirmLabel={t("bank:calc.useTemplate")}
        tone="primary"
      />
    </section>
  );
}
