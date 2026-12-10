import { lazy, Suspense } from "react";

import { useFeature } from "@/features/shared/features";

import type { QuestionDraft } from "./questionModel";

/** Loaded only when the AI flag is on: with AI off, the AI chunk is never downloaded (ТЗ 09). */
const CalculatedSuggest = lazy(async () => ({
  default: (await import("@/features/ai/tools/CalculatedSuggest")).CalculatedSuggest,
}));

export function NumericAiSuggest({
  questionId,
  onApply,
}: {
  questionId: string;
  onApply: (patch: Partial<QuestionDraft>) => void;
}) {
  const enabled = useFeature("AiQuestionGeneration");
  if (!enabled) return null;
  return (
    <Suspense fallback={null}>
      <CalculatedSuggest questionId={questionId} onApply={onApply} />
    </Suspense>
  );
}
