import { Copy, ImageOff, SquareDashed, Trash2 } from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { type RichTextApi, RichTextEditor } from "@/components/editor/RichTextEditor";
import { Button } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { Modal } from "@/components/ui/Dialog";
import { FileDropzone } from "@/components/ui/FileDropzone";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { type FieldError, isApiError } from "@/lib/api";
import { describeError } from "@/lib/errors";

import {
  type Difficulty,
  EDITABLE_TYPES,
  fileUrl,
  type Question,
  type QuestionType,
  teacherApi,
  type Test,
} from "../api";
import { BankLink } from "./BankLink";
import { CalculatedEditor } from "./CalculatedEditor";
import { NumericAiSuggest } from "./NumericAiSuggest";
import {
  BlanksEditor,
  EssayEditor,
  MatchingEditor,
  message,
  NumericEditor,
  OptionsEditor,
  ShortAnswerEditor,
  TrueFalseEditor,
} from "./editors";
import {
  changeType,
  fromQuestion,
  LIMITS,
  nextBlankId,
  normaliseServerField,
  problemFor,
  type QuestionDraft,
  type StarterTexts,
  syncBlanks,
  toRequest,
  validateDraft,
} from "./questionModel";
import { QuestionTypeIcon } from "./QuestionTypeIcon";
import { type SaveStatus, useAutosave } from "./useAutosave";

const IMAGE_TYPES = [".png", ".jpg", ".jpeg", ".webp"] as const;
const MAX_IMAGE = 2 * 1024 * 1024;

export function useStarterTexts(): StarterTexts {
  const { t } = useTranslation("teacher");
  return useMemo(
    () => ({
      question: t("builder.starter.question"),
      option: (n: number) => t("builder.starter.option", { number: n }),
      answer: t("builder.starter.answer"),
      blankSentence: t("builder.starter.blankSentence"),
      left: (n: number) => t("builder.starter.left", { number: n }),
      right: (n: number) => t("builder.starter.right", { number: n }),
      trueLabel: t("builder.true"),
    }),
    [t],
  );
}

type Props = {
  testId: string;
  /** Navigation mode decides whether the per-question time limit is offered (Linear only). */
  test?: Pick<Test, "navigationMode"> | undefined;
  question: Question;
  number: number;
  readOnly: boolean;
  onSaved: (question: Question) => void;
  onStatus: (status: SaveStatus, error?: unknown) => void;
  onProblems: (questionId: string, count: number) => void;
  onDuplicate: (draft: QuestionDraft) => void;
  onDelete: () => void;
};

export function QuestionEditor({
  testId,
  test,
  question,
  number,
  readOnly: lockedReadOnly,
  onSaved,
  onStatus,
  onProblems,
  onDuplicate,
  onDelete,
}: Props) {
  const { t } = useTranslation(["teacher", "common"]);
  const starters = useStarterTexts();
  const [draft, setDraft] = useState<QuestionDraft>(() => fromQuestion(question));
  const [serverProblems, setServerProblems] = useState<FieldError[]>([]);
  const [conflict, setConflict] = useState(false);
  const [conflictBusy, setConflictBusy] = useState(false);
  const rowVersion = useRef(question.rowVersion);
  const editor = useRef<RichTextApi | null>(null);
  const readOnly = lockedReadOnly;

  const clientProblems = useMemo(() => validateDraft(draft), [draft]);
  const problems = clientProblems.length > 0 ? clientProblems : serverProblems;

  useEffect(() => onProblems(question.id, problems.length), [question.id, problems.length, onProblems]);

  const autosave = useAutosave(draft, {
    valid: clientProblems.length === 0,
    enabled: !readOnly,
    onStatus: (status, error) => {
      if (status === "conflict") setConflict(true);
      onStatus(status, error);
    },
    save: async (value) => {
      try {
        const saved = await teacherApi.updateQuestion(testId, question.id, toRequest(value, rowVersion.current));
        rowVersion.current = saved.rowVersion;
        setServerProblems([]);
        onSaved(saved);
      } catch (error) {
        if (isApiError(error) && error.status === 400 && error.fieldErrors.length > 0) {
          setServerProblems(error.fieldErrors.map((f) => ({ ...f, field: normaliseServerField(f.field) })));
        }
        throw error;
      }
    },
  });

  const patch = (next: Partial<QuestionDraft>) =>
    setDraft((current) => {
      const merged = { ...current, ...next };
      if (merged.type === "FillInTheBlanks" && next.text !== undefined)
        merged.blanks = syncBlanks(merged.text, merged.blanks);
      return merged;
    });

  const reload = async () => {
    setConflictBusy(true);
    try {
      const latest = await teacherApi.question(testId, question.id);
      autosave.reset();
      rowVersion.current = latest.rowVersion;
      setDraft(fromQuestion(latest));
      onSaved(latest);
      autosave.resume(false);
      onStatus("saved");
      setConflict(false);
    } finally {
      setConflictBusy(false);
    }
  };

  const overwrite = async () => {
    setConflictBusy(true);
    try {
      const latest = await teacherApi.question(testId, question.id);
      rowVersion.current = latest.rowVersion;
      setConflict(false);
      autosave.resume(true);
    } finally {
      setConflictBusy(false);
    }
  };

  const typeOptions = EDITABLE_TYPES.map((type) => ({
    value: type,
    label: t(`teacher:types.${type}.name`),
  }));

  const insertBlank = () => {
    const id = nextBlankId(draft.text);
    if (editor.current) editor.current.insertText(`[[${id}]]`);
    else patch({ text: `${draft.text}<p>[[${id}]]</p>` });
  };

  return (
    <article aria-labelledby={`question-${question.id}-heading`} className="card flex flex-col">
      <BankLink
        testId={testId}
        question={question}
        number={number}
        readOnly={lockedReadOnly}
        onReplaced={(next) => {
          rowVersion.current = next.rowVersion;
          autosave.reset();
          setDraft(fromQuestion(next));
          onSaved(next);
          autosave.resume(false);
        }}
      />
      <header className="flex flex-wrap items-center gap-3 border-b border-line px-5 py-3">
        <span className="inline-flex size-8 items-center justify-center rounded-[var(--radius-control)] bg-brand-50 text-primary dark:bg-primary/15">
          <QuestionTypeIcon type={draft.type} className="size-4" />
        </span>
        <h2 id={`question-${question.id}-heading`} className="text-base font-semibold">
          {t("teacher:builder.questionN", { number })}
        </h2>
        <div className="ml-auto w-56">
          <Select
            label={t("teacher:builder.type")}
            hideLabel
            value={draft.type}
            options={typeOptions}
            disabled={readOnly}
            onChange={(e) => setDraft((d) => changeType(d, e.target.value as QuestionType, starters))}
          />
        </div>
      </header>

      <div className="flex flex-col gap-5 px-5 py-4">
        <RichTextEditor
          label={t("teacher:builder.text")}
          required
          value={draft.text}
          onChange={(text) => patch({ text })}
          error={message(problemFor(problems, "text"))}
          disabled={readOnly}
          editorRef={(api) => {
            editor.current = api;
          }}
          hint={draft.type === "FillInTheBlanks" ? t("teacher:builder.blanksHint") : undefined}
          extraTools={
            draft.type === "FillInTheBlanks" ? (
              <Button
                size="sm"
                variant="ghost"
                leftIcon={<SquareDashed className="size-4" aria-hidden="true" />}
                onMouseDown={(e) => e.preventDefault()}
                onClick={insertBlank}
              >
                {t("teacher:builder.insertBlank")}
              </Button>
            ) : undefined
          }
        />

        <ImageField draft={draft} onChange={patch} problems={problems} readOnly={readOnly} />

        <TypeEditor
          draft={draft}
          onChange={patch}
          problems={problems}
          readOnly={readOnly}
          insertText={(text) => editor.current?.insertText(text)}
        />
        {draft.type === "Numeric" && !readOnly ? (
          <NumericAiSuggest questionId={question.id} onApply={(next) => setDraft((d) => ({ ...d, ...next }))} />
        ) : null}

        <Textarea
          label={t("teacher:builder.explanation")}
          hint={t("teacher:builder.explanationHint")}
          optional
          rows={2}
          maxLength={LIMITS.explanation}
          value={draft.explanation}
          onChange={(e) => patch({ explanation: e.target.value })}
          error={message(problemFor(problems, "explanation"))}
          disabled={readOnly}
        />
      </div>

      <footer className="flex flex-wrap items-end gap-3 border-t border-line bg-sunken/50 px-5 py-3">
        <div className="w-32">
          <NumberInput
            label={t("teacher:builder.points")}
            value={draft.points}
            onChange={(v) => patch({ points: v ?? 0 })}
            min={0.5}
            max={100}
            step={0.5}
            decimals={1}
            error={message(problemFor(problems, "points"))}
            disabled={readOnly}
          />
        </div>
        <div className="w-40">
          <Select
            label={t("teacher:builder.difficulty")}
            value={draft.difficulty}
            options={(["Easy", "Medium", "Hard"] as Difficulty[]).map((d) => ({
              value: d,
              label: t(`teacher:difficulty.${d}`),
            }))}
            onChange={(e) => patch({ difficulty: e.target.value as Difficulty })}
            disabled={readOnly}
          />
        </div>
        {test && test.navigationMode !== "Linear" && draft.timeLimitSeconds === null ? null : (
          <div className="w-40">
            <NumberInput
              label={t("teacher:builder.timeLimit")}
              hint={t("teacher:builder.timeLimitHint")}
              value={draft.timeLimitSeconds}
              onChange={(v) => patch({ timeLimitSeconds: v })}
              min={10}
              max={3600}
              step={10}
              unit={t("teacher:builder.seconds")}
              error={message(problemFor(problems, "timeLimitSeconds"))}
              disabled={readOnly}
            />
          </div>
        )}
        {lockedReadOnly ? null : (
          <div className="ml-auto flex gap-1">
            <IconButton
              label={t("teacher:builder.duplicate")}
              icon={<Copy className="size-4" aria-hidden="true" />}
              onClick={() => onDuplicate(draft)}
            />
            <IconButton
              label={t("teacher:builder.delete")}
              variant="danger"
              icon={<Trash2 className="size-4" aria-hidden="true" />}
              onClick={onDelete}
            />
          </div>
        )}
      </footer>

      <Modal
        open={conflict}
        onClose={() => undefined}
        dismissible={false}
        title={t("teacher:builder.conflictTitle")}
        description={t("teacher:builder.conflictText")}
        size="sm"
        footer={
          <>
            <Button variant="secondary" onClick={() => void reload()} disabled={conflictBusy}>
              {t("teacher:builder.reload")}
            </Button>
            <Button variant="danger" onClick={() => void overwrite()} loading={conflictBusy}>
              {t("teacher:builder.overwrite")}
            </Button>
          </>
        }
      >
        <p className="text-sm text-muted">{t("teacher:builder.conflictHint")}</p>
      </Modal>
    </article>
  );
}

type EditorProps = {
  draft: QuestionDraft;
  onChange: (patch: Partial<QuestionDraft>) => void;
  problems: readonly FieldError[];
  readOnly: boolean;
  insertText?: ((text: string) => void) | undefined;
};

/** The answer part of a question (options, key…) for its type; shared by the builder and the AI review. */
export function TypeEditor(props: EditorProps) {
  const { t } = useTranslation("teacher");
  switch (props.draft.type) {
    case "SingleChoice":
    case "MultipleChoice":
    case "Ordering":
      return <OptionsEditor {...props} />;
    case "TrueFalse":
      return <TrueFalseEditor {...props} />;
    case "ShortAnswer":
      return <ShortAnswerEditor {...props} />;
    case "Numeric":
      return <NumericEditor {...props} />;
    case "FillInTheBlanks":
      return <BlanksEditor {...props} />;
    case "Matching":
      return <MatchingEditor {...props} />;
    case "Essay":
      return <EssayEditor {...props} />;
    case "Calculated":
      return <CalculatedEditor {...props} />;
    default:
      return (
        <p className="rounded-[var(--radius-control)] bg-sunken p-3 text-sm text-muted">
          {t("builder.calculatedReadOnly")}
        </p>
      );
  }
}

function ImageField({
  draft,
  onChange,
  problems,
  readOnly,
}: {
  draft: QuestionDraft;
  onChange: (patch: Partial<QuestionDraft>) => void;
  problems: readonly FieldError[];
  readOnly: boolean;
}) {
  const { t } = useTranslation("teacher");
  const [file, setFile] = useState<File | null>(null);
  const [rights, setRights] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | undefined>();

  if (draft.imageFileId) {
    return (
      <div className="flex flex-col gap-3 sm:flex-row sm:items-start">
        <img
          src={fileUrl(draft.imageFileId)}
          alt={draft.imageAltText}
          className="max-h-48 w-auto max-w-full rounded-[var(--radius-control)] border border-line"
        />
        <div className="flex flex-1 flex-col gap-2">
          <Input
            label={t("builder.altText")}
            hint={t("builder.altTextHint")}
            required
            maxLength={LIMITS.altMax}
            value={draft.imageAltText}
            onChange={(e) => onChange({ imageAltText: e.target.value })}
            error={message(problemFor(problems, "imageAltText"))}
            disabled={readOnly}
          />
          {readOnly ? null : (
            <Button
              variant="ghost"
              size="sm"
              className="self-start"
              leftIcon={<ImageOff className="size-4" aria-hidden="true" />}
              onClick={() => onChange({ imageFileId: null, imageAltText: "" })}
            >
              {t("builder.removeImage")}
            </Button>
          )}
        </div>
      </div>
    );
  }

  if (readOnly) return null;

  const upload = async () => {
    if (!file || !rights) return;
    setBusy(true);
    setError(undefined);
    try {
      const stored = await teacherApi.uploadImage(file);
      onChange({ imageFileId: stored.id, imageAltText: "" });
      setFile(null);
      setRights(false);
    } catch (e) {
      setError(describeError(e).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <details className="group rounded-[var(--radius-control)] border border-line px-4 py-3">
      <summary className="cursor-pointer text-sm font-medium text-fg">{t("builder.addImage")}</summary>
      <div className="mt-3 flex flex-col gap-3">
        <FileDropzone
          label={t("builder.image")}
          accept={IMAGE_TYPES}
          maxBytes={MAX_IMAGE}
          file={file}
          onFile={setFile}
          hint={t("builder.imageHint")}
          error={error}
        />
        <Checkbox checked={rights} onChange={(e) => setRights(e.target.checked)} label={t("builder.imageRights")} />
        <Button
          size="sm"
          className="self-start"
          onClick={() => void upload()}
          disabled={!file || !rights}
          loading={busy}
        >
          {t("builder.uploadImage")}
        </Button>
      </div>
    </details>
  );
}
