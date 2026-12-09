import { useTranslation } from "react-i18next";

import { Badge, type Tone } from "@/components/ui/Badge";

import type { TestStatus } from "./api";

const TONES: Record<TestStatus, Tone> = { Draft: "neutral", Published: "success", Closed: "info", Archived: "neutral" };

export function TestStatusBadge({ status }: { status: TestStatus }) {
  const { t } = useTranslation("teacher");
  return (
    <Badge tone={TONES[status]} dot={status === "Published"}>
      {t(`status.${status}`)}
    </Badge>
  );
}

/** EN / RU / KZ marker (Kazakh is shown as KZ, the code stays `kk`). */
export function LanguageBadge({ language }: { language: string }) {
  return <Badge className="font-mono">{language === "kk" ? "KZ" : language.toUpperCase()}</Badge>;
}
