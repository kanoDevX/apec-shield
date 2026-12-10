import { useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api";

/** Feature flags (Admin → settings; backend `FeatureNames`). Unknown or not loaded = off. */
export type FeatureName =
  | "AiQuestionGeneration"
  | "AiTranslation"
  | "AiQualityReview"
  | "AiEssayAssist"
  | "ExamSessions"
  | "QtiImport"
  | "EmailNotifications";

export function useFeatures() {
  return useQuery({
    queryKey: ["features"],
    queryFn: ({ signal }) => api<{ enabled: string[] }>("/features", { signal }),
    staleTime: 60_000,
  });
}

/** `true` only once the flag list has loaded and contains `name`: AI buttons never flash in. */
export function useFeature(name: FeatureName): boolean {
  const features = useFeatures();
  return features.data?.enabled.includes(name) ?? false;
}
