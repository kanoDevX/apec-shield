import { useTranslation } from "react-i18next";
import { useParams } from "react-router";

import { ExamShell } from "@/components/layout/ExamShell";
import { Logo } from "@/components/ui/Logo";
import { Skeleton } from "@/components/ui/States";

/** `/exam/:attemptId` placeholder in ExamShell; the exam itself is prompt 06. */
export function ExamPage() {
  const { t } = useTranslation("exam");
  const { attemptId } = useParams();
  return (
    <ExamShell header={<Logo size="sm" />}>
      <div className="flex flex-col gap-3" aria-busy="true" data-attempt={attemptId}>
        <p className="text-sm text-muted">{t("loading")}</p>
        <Skeleton className="h-8 w-2/3" />
        <Skeleton className="h-40 w-full" />
      </div>
    </ExamShell>
  );
}
