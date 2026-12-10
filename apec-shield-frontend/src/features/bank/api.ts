import { keepPreviousData, useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api";

import type {
  AnswerKey,
  Difficulty,
  OptionInput,
  Paged,
  Question,
  QuestionType,
  SaveQuestionRequest,
} from "../teacher/api";

/* Hand-written mirrors of the backend DTOs (Application/Features/{Bank,Interop,Questions}). */

export type BankShareRole = "Viewer" | "Editor";
export type QuestionSource = "Manual" | "AiImport" | "FileImport" | "AiGenerated" | "AiTranslated";

export type BankCategory = {
  id: string;
  parentId: string | null;
  name: string;
  depth: number;
  isOwner: boolean;
  sharedRole: BankShareRole | null;
  ownerName: string | null;
  questionCount: number;
  rowVersion: string;
};

export type BankQuestionSummary = {
  id: string;
  categoryId: string;
  type: QuestionType;
  difficulty: Difficulty;
  preview: string;
  tags: string[];
  currentVersionNo: number;
  source: QuestionSource;
  isArchived: boolean;
  updatedAt: string;
};

export type BankVersion = {
  id: string;
  versionNo: number;
  type: QuestionType;
  text: string;
  points: number;
  difficulty: Difficulty;
  options: { text: string; isCorrect: boolean }[];
  answerKey: AnswerKey | null;
  explanation: string | null;
  imageFileId: string | null;
  imageAltText: string | null;
  source: QuestionSource;
  aiConfidence: number | null;
  createdByUserId: string;
  createdAt: string;
  timeLimitSeconds: number | null;
};

export type BankQuestion = {
  id: string;
  categoryId: string;
  tags: string[];
  currentVersionNo: number;
  isArchived: boolean;
  canEdit: boolean;
  current: BankVersion;
  rowVersion: string;
};

export type BankVersionSummary = {
  id: string;
  versionNo: number;
  createdByUserId: string;
  createdAt: string;
  isCurrent: boolean;
};
export type FieldChange = { field: string; before: unknown; after: unknown };
export type VersionDiff = { fromVersion: number; toVersion: number; changes: FieldChange[] };

export type BankUsage = {
  tests: { testId: string; title: string; versionNo: number | null; inDrawPool: boolean }[];
  timesServed: number;
  pValue: number | null;
  versions: { versionNo: number; timesServed: number; pValue: number | null }[];
};

export type BankShare = { id: string; categoryId: string; teacherId: string; teacherName: string; role: BankShareRole };
export type TeacherLookup = { id: string; fullName: string };

export type BankSearch = {
  categoryId?: string | null;
  includeSubcategories?: boolean;
  query?: string | null;
  type?: QuestionType | null;
  difficulty?: Difficulty | null;
  tags?: string[];
  usedInTest?: boolean | null;
  createdByAi?: boolean | null;
  includeArchived?: boolean;
  page: number;
  pageSize: number;
};

export type SaveBankQuestion = {
  categoryId: string;
  question: SaveQuestionRequest;
  tags: string[];
  rowVersion?: string;
  source?: QuestionSource | null;
};

export type BulkBankAction = "Move" | "AddTags" | "RemoveTags" | "Archive" | "Restore";

export type DrawRule = {
  id: string;
  categoryId: string;
  categoryName: string | null;
  count: number;
  includeSubcategories: boolean;
  difficulty: Difficulty | null;
  tags: string[];
  pointsEach: number | null;
  balanceDifficulty: boolean;
  orderIndex: number;
  poolSize: number;
  warning: string | null;
};
export type SaveDrawRule = Omit<DrawRule, "id" | "categoryName" | "orderIndex" | "poolSize" | "warning">;

export const QUESTION_FORMATS = ["ApecJson", "MoodleXml", "Gift", "Aiken", "Qti21"] as const;
export type QuestionFormat = (typeof QUESTION_FORMATS)[number];
export type ImportItemStatus = "Ok" | "ConvertedWithLoss" | "Unsupported";
export type ImportPreviewItem = {
  index: number;
  title: string | null;
  type: QuestionType | null;
  status: ImportItemStatus;
  notes: string[];
  categoryPath: string | null;
  preview: string | null;
};
export type ImportPreview = {
  format: QuestionFormat;
  total: number;
  ok: number;
  convertedWithLoss: number;
  unsupported: number;
  items: ImportPreviewItem[];
};
export type ImportResult = { imported: number; skipped: number; categoriesCreated: number; questionIds: string[] };

/** File extension → most likely format (the teacher can still change it). */
export function guessFormat(fileName: string): QuestionFormat {
  const name = fileName.toLowerCase();
  if (name.endsWith(".xml")) return name.includes("qti") || name.includes("imsmanifest") ? "Qti21" : "MoodleXml";
  if (name.endsWith(".zip")) return "Qti21";
  if (name.endsWith(".gift")) return "Gift";
  if (name.endsWith(".json")) return "ApecJson";
  if (name.endsWith(".txt")) return "Aiken";
  return "MoodleXml";
}

/* ---------- calculated questions (BE11) ---------- */

export type ToleranceType = "Absolute" | "Relative";
export type CalculatedVariable = {
  name: string;
  min: number;
  max: number;
  step: number;
  decimals: number;
  unit: string | null;
};
export type CalculatedDefinition = {
  variables: CalculatedVariable[];
  formula: string;
  tolerance: { type: ToleranceType; value: number };
  answerDecimals: number;
  unit: string | null;
  sharedVariableGroup: string | null;
};
export type CalculatedSample = {
  values: Record<string, number>;
  expected: number;
  expectedText: string;
  text: string | null;
};
export type CalculatedPreview = { samples: CalculatedSample[]; stable: boolean; unusedVariables: string[] };
export type ContentLanguage = "En" | "Ru" | "Kk";

/* ---------- keys and calls ---------- */

export const bankKeys = {
  all: ["bank"] as const,
  categories: () => ["bank", "categories"] as const,
  search: (q: BankSearch) => ["bank", "search", q] as const,
  searchAll: () => ["bank", "search"] as const,
  question: (id: string) => ["bank", "question", id] as const,
  versions: (id: string) => ["bank", "question", id, "versions"] as const,
  usage: (id: string) => ["bank", "question", id, "usage"] as const,
  shares: (id: string) => ["bank", "shares", id] as const,
  drawRules: (testId: string) => ["bank", "draw", testId] as const,
};

export const bankApi = {
  categories: (signal?: AbortSignal) => api<BankCategory[]>("/bank/categories", { signal }),
  createCategory: (name: string, parentId: string | null) =>
    api<BankCategory>("/bank/categories", { method: "POST", body: { name, parentId } }),
  renameCategory: (c: BankCategory, name: string) =>
    api<BankCategory>(`/bank/categories/${c.id}`, {
      method: "PUT",
      body: { name, parentId: c.parentId, rowVersion: c.rowVersion },
    }),
  moveCategory: (id: string, parentId: string | null) =>
    api<BankCategory>(`/bank/categories/${id}/move`, { method: "POST", body: { parentId } }),
  deleteCategory: (id: string) => api(`/bank/categories/${id}`, { method: "DELETE" }),
  shares: (id: string, signal?: AbortSignal) => api<BankShare[]>(`/bank/categories/${id}/shares`, { signal }),
  share: (id: string, teacherId: string, role: BankShareRole) =>
    api<BankShare>(`/bank/categories/${id}/shares`, { method: "PUT", body: { teacherId, role } }),
  unshare: (id: string, teacherId: string) => api(`/bank/categories/${id}/shares/${teacherId}`, { method: "DELETE" }),
  teachers: (search: string, signal?: AbortSignal) =>
    api<TeacherLookup[]>("/bank/teachers", { query: { search }, signal }),

  search: (body: BankSearch, signal?: AbortSignal) =>
    api<Paged<BankQuestionSummary>>("/bank/questions/search", { method: "POST", body, signal }),
  question: (id: string, signal?: AbortSignal) => api<BankQuestion>(`/bank/questions/${id}`, { signal }),
  create: (body: SaveBankQuestion) => api<BankQuestion>("/bank/questions", { method: "POST", body }),
  update: (id: string, body: SaveBankQuestion) => api<BankQuestion>(`/bank/questions/${id}`, { method: "PUT", body }),
  archive: (id: string) => api(`/bank/questions/${id}`, { method: "DELETE" }),
  bulk: (questionIds: string[], action: BulkBankAction, extra: { categoryId?: string; tags?: string[] } = {}) =>
    api<{ affected: number }>("/bank/questions/bulk", { method: "POST", body: { questionIds, action, ...extra } }),
  versions: (id: string, signal?: AbortSignal) =>
    api<BankVersionSummary[]>(`/bank/questions/${id}/versions`, { signal }),
  version: (id: string, versionNo: number, signal?: AbortSignal) =>
    api<BankVersion>(`/bank/questions/${id}/versions/${versionNo}`, { signal }),
  diff: (id: string, from: number, to: number, signal?: AbortSignal) =>
    api<VersionDiff>(`/bank/questions/${id}/diff`, { query: { from, to }, signal }),
  usage: (id: string, signal?: AbortSignal) => api<BankUsage>(`/bank/questions/${id}/usage`, { signal }),

  importPreview: (file: File, format: QuestionFormat) => {
    const form = new FormData();
    form.append("file", file);
    return api<ImportPreview>("/bank/import/preview", { method: "POST", query: { format }, body: form });
  },
  importFile: (file: File, format: QuestionFormat, categoryId: string, createSubcategories: boolean) => {
    const form = new FormData();
    form.append("file", file);
    return api<ImportResult>("/bank/import", {
      method: "POST",
      query: { format, categoryId, createSubcategories },
      body: form,
    });
  },
  exportCategory: (categoryId: string, format: QuestionFormat, includeSubcategories: boolean) =>
    api<Response>(`/bank/categories/${categoryId}/export`, { query: { format, includeSubcategories }, raw: true }),

  addFromBank: (testId: string, bankQuestionIds: string[]) =>
    api<Question[]>(`/tests/${testId}/questions/from-bank`, { method: "POST", body: { bankQuestionIds } }),
  saveToBank: (testId: string, questionId: string, categoryId: string, tags: string[]) =>
    api<BankQuestion>(`/tests/${testId}/questions/${questionId}/save-to-bank`, {
      method: "POST",
      body: { categoryId, tags },
    }),
  updateFromBank: (testId: string, questionId: string) =>
    api<Question>(`/tests/${testId}/questions/${questionId}/update-from-bank`, { method: "POST" }),
  drawRules: (testId: string, signal?: AbortSignal) => api<DrawRule[]>(`/tests/${testId}/draw-rules`, { signal }),
  addDrawRule: (testId: string, body: SaveDrawRule) =>
    api<DrawRule>(`/tests/${testId}/draw-rules`, { method: "POST", body }),
  updateDrawRule: (testId: string, ruleId: string, body: SaveDrawRule) =>
    api<DrawRule>(`/tests/${testId}/draw-rules/${ruleId}`, { method: "PUT", body }),
  deleteDrawRule: (testId: string, ruleId: string) =>
    api(`/tests/${testId}/draw-rules/${ruleId}`, { method: "DELETE" }),

  calculatedPreview: (definition: CalculatedDefinition, text: string, language: ContentLanguage, samples = 5) =>
    api<CalculatedPreview>("/questions/calculated/preview", {
      method: "POST",
      body: { definition, text, language, samples },
    }),
};

export function useCategories() {
  return useQuery({
    queryKey: bankKeys.categories(),
    queryFn: ({ signal }) => bankApi.categories(signal),
    staleTime: 30_000,
  });
}

export function useBankSearch(q: BankSearch, enabled = true) {
  return useQuery({
    queryKey: bankKeys.search(q),
    queryFn: ({ signal }) => bankApi.search(q, signal),
    placeholderData: keepPreviousData,
    enabled,
  });
}

export function useBankQuestion(id: string | null) {
  return useQuery({
    queryKey: bankKeys.question(id ?? ""),
    queryFn: ({ signal }) => bankApi.question(id ?? "", signal),
    enabled: !!id,
  });
}

export function useBankUsage(id: string | null) {
  return useQuery({
    queryKey: bankKeys.usage(id ?? ""),
    queryFn: ({ signal }) => bankApi.usage(id ?? "", signal),
    enabled: !!id,
  });
}

export function useDrawRules(testId: string) {
  return useQuery({ queryKey: bankKeys.drawRules(testId), queryFn: ({ signal }) => bankApi.drawRules(testId, signal) });
}

/* ---------- pure helpers (unit-tested) ---------- */

export type CategoryNode = BankCategory & { children: CategoryNode[] };

/** Flat list → tree, children sorted by name; categories whose parent is not visible become roots. */
export function buildTree(list: readonly BankCategory[]): CategoryNode[] {
  const nodes = new Map<string, CategoryNode>(list.map((c) => [c.id, { ...c, children: [] }]));
  const roots: CategoryNode[] = [];
  for (const node of nodes.values()) {
    const parent = node.parentId ? nodes.get(node.parentId) : undefined;
    (parent ? parent.children : roots).push(node);
  }
  const sort = (items: CategoryNode[]) => {
    items.sort((a, b) => a.name.localeCompare(b.name));
    items.forEach((n) => sort(n.children));
  };
  sort(roots);
  return roots;
}

/** Ids of a category and everything below it (a category cannot move into its own subtree). */
export function subtreeIds(list: readonly BankCategory[], id: string): Set<string> {
  const ids = new Set([id]);
  let grew = true;
  while (grew) {
    grew = false;
    for (const c of list) {
      if (c.parentId && ids.has(c.parentId) && !ids.has(c.id)) {
        ids.add(c.id);
        grew = true;
      }
    }
  }
  return ids;
}

/** "Drilling ▸ Mud" for draw-rule cards and pickers. */
export function categoryPath(list: readonly BankCategory[], id: string): string {
  const byId = new Map(list.map((c) => [c.id, c]));
  const parts: string[] = [];
  let current = byId.get(id);
  const seen = new Set<string>();
  while (current && !seen.has(current.id)) {
    seen.add(current.id);
    parts.unshift(current.name);
    current = current.parentId ? byId.get(current.parentId) : undefined;
  }
  return parts.join(" ▸ ");
}

/** n choose k as a float (exact enough for "~ 600 combinations"); 0 when k > n. */
export function choose(n: number, k: number): number {
  if (k < 0 || k > n) return 0;
  const m = Math.min(k, n - k);
  let r = 1;
  for (let i = 1; i <= m; i++) r = (r * (n - m + i)) / i;
  return Math.round(r);
}

/** Bank version → the builder's question shape, so the prompt-04 editors can show and edit it. */
export function versionAsQuestion(v: BankVersion, id = ""): Question {
  return {
    id,
    type: v.type,
    text: v.text,
    points: v.points,
    difficulty: v.difficulty,
    orderIndex: 0,
    options: v.options.map((o, i) => ({ id: `o${i}`, text: o.text, isCorrect: o.isCorrect, orderIndex: i })),
    answerKey: v.answerKey,
    explanation: v.explanation,
    imageFileId: v.imageFileId,
    imageAltText: v.imageAltText,
    source: v.source,
    aiConfidence: v.aiConfidence,
    rowVersion: "",
    bankQuestionId: null,
    bankVersionNo: v.versionNo,
    timeLimitSeconds: v.timeLimitSeconds,
  };
}

export const isAiSource = (source: string | null | undefined) =>
  source === "AiImport" || source === "AiGenerated" || source === "AiTranslated";

export type { OptionInput };
