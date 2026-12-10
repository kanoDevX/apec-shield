import "./locales";

import { CalendarClock } from "lucide-react";
import { useTranslation } from "react-i18next";

import { Badge } from "@/components/ui/Badge";

import { timeBadge } from "./api";

/** "+50 % time" badge for results and term tables (icon + text, ТЗ 10 §4). */
export function TimeAdjustmentBadge({ multiplier, extraMinutes }: { multiplier: number; extraMinutes: number }) {
  const { t } = useTranslation("sessions");
  const badge = timeBadge(multiplier, extraMinutes);
  if (!badge) return null;
  const parts = [
    badge.percent > 0 ? t("badge.percent", { value: badge.percent }) : null,
    badge.minutes > 0 ? t("badge.minutes", { count: badge.minutes }) : null,
  ].filter(Boolean);
  return (
    <Badge tone="brand" icon={CalendarClock}>
      {parts.join(", ")}
    </Badge>
  );
}
