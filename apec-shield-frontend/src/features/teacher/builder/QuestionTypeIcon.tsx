import {
  ArrowDownUp,
  Calculator,
  CircleDot,
  FileText,
  Hash,
  type LucideIcon,
  ListChecks,
  Shuffle,
  SquareDashed,
  ToggleLeft,
  Type,
} from "lucide-react";

import type { QuestionType } from "../api";

export const TYPE_ICONS: Record<QuestionType, LucideIcon> = {
  SingleChoice: CircleDot,
  MultipleChoice: ListChecks,
  TrueFalse: ToggleLeft,
  ShortAnswer: Type,
  Numeric: Hash,
  FillInTheBlanks: SquareDashed,
  Matching: Shuffle,
  Ordering: ArrowDownUp,
  Essay: FileText,
  Calculated: Calculator,
};

export function QuestionTypeIcon({ type, className }: { type: QuestionType; className?: string }) {
  const Icon = TYPE_ICONS[type];
  return <Icon className={className} aria-hidden="true" />;
}
