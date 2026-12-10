import { Sparkles } from "lucide-react";
import { Fragment } from "react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";

/** "AI" pill: icon + text; the tooltip says what it means (ТЗ 09). */
export function AiPill() {
  const { t } = useTranslation("bank");
  return (
    <Badge tone="brand" icon={Sparkles} title={t("aiBadgeHint")}>
      {t("aiBadge")}
      <span className="sr-only">: {t("aiBadgeHint")}</span>
    </Badge>
  );
}

/** Splits `text` around case-insensitive matches of `query` (plain text, no HTML). */
export function highlightParts(text: string, query: string): { text: string; hit: boolean }[] {
  const q = query.trim();
  if (!q) return [{ text, hit: false }];
  const escaped = q.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
  return text
    .split(new RegExp(`(${escaped})`, "gi"))
    .filter((p) => p !== "")
    .map((p) => ({ text: p, hit: p.toLowerCase() === q.toLowerCase() }));
}

export function Highlight({ text, query }: { text: string; query: string }) {
  return (
    <>
      {highlightParts(text, query).map((p, i) =>
        p.hit ? (
          <mark key={i} className="rounded-sm bg-warning-tint px-0.5 text-fg">
            {p.text}
          </mark>
        ) : (
          <Fragment key={i}>{p.text}</Fragment>
        ),
      )}
    </>
  );
}
