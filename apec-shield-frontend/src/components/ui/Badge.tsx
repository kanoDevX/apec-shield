import {
  AlertTriangle,
  Ban,
  CheckCircle2,
  CircleDashed,
  CirclePause,
  Clock,
  Loader,
  PlayCircle,
  RotateCcw,
  ShieldAlert,
  ShieldCheck,
  ShieldQuestion,
  UserX,
  WifiOff,
  type LucideIcon,
} from "lucide-react";
import type { HTMLAttributes, ReactNode } from "react";
import { useTranslation } from "react-i18next";

import { cn } from "@/lib/cn";

export type Tone = "neutral" | "brand" | "success" | "warning" | "danger" | "info";

const TONES: Record<Tone, string> = {
  neutral: "bg-sunken text-muted border-line",
  brand: "bg-primary-tint text-primary border-transparent",
  success: "bg-success-tint text-success border-transparent",
  warning: "bg-warning-tint text-warning border-transparent",
  danger: "bg-danger-tint text-danger border-transparent",
  info: "bg-info-tint text-info border-transparent",
};

type BadgeProps = HTMLAttributes<HTMLSpanElement> & {
  tone?: Tone;
  icon?: LucideIcon;
  dot?: boolean;
  children: ReactNode;
};

/** Pill with an icon or dot + text: meaning is never carried by colour alone. */
export function Badge({ tone = "neutral", icon: Icon, dot, className, children, ...rest }: BadgeProps) {
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs font-medium whitespace-nowrap",
        TONES[tone],
        className,
      )}
      {...rest}
    >
      {Icon ? <Icon className="size-3.5 shrink-0" aria-hidden="true" /> : null}
      {!Icon && dot ? <span className="size-1.5 rounded-full bg-current" aria-hidden="true" /> : null}
      {children}
    </span>
  );
}

export type AttemptStatus =
  | "NotStarted"
  | "InProgress"
  | "Paused"
  | "Submitted"
  | "AutoSubmittedTimeout"
  | "TerminatedViolation"
  | "TerminatedConnectionLost"
  | "TerminatedByTeacher"
  | "ResumeAllowed"
  | "Voided";

const STATUS: Record<AttemptStatus, { tone: Tone; icon: LucideIcon; key: string }> = {
  NotStarted: { tone: "neutral", icon: CircleDashed, key: "notStarted" },
  InProgress: { tone: "info", icon: PlayCircle, key: "inProgress" },
  Paused: { tone: "warning", icon: CirclePause, key: "paused" },
  Submitted: { tone: "success", icon: CheckCircle2, key: "submitted" },
  AutoSubmittedTimeout: { tone: "success", icon: Clock, key: "autoSubmittedTimeout" },
  TerminatedViolation: { tone: "danger", icon: ShieldAlert, key: "terminatedViolation" },
  TerminatedConnectionLost: { tone: "danger", icon: WifiOff, key: "terminatedConnectionLost" },
  TerminatedByTeacher: { tone: "danger", icon: UserX, key: "terminatedByTeacher" },
  ResumeAllowed: { tone: "brand", icon: RotateCcw, key: "resumeAllowed" },
  Voided: { tone: "neutral", icon: Ban, key: "voided" },
};

export function StatusBadge({ status, className }: { status: AttemptStatus; className?: string }) {
  const { t } = useTranslation();
  const s = STATUS[status];
  return (
    <Badge tone={s.tone} icon={s.icon} className={className}>
      {t(`attemptStatus.${s.key}` as "attemptStatus.submitted")}
    </Badge>
  );
}

export type RiskLevel = "Low" | "Medium" | "High" | "NotAnalysed" | "Pending";

const RISK: Record<RiskLevel, { tone: Tone; icon: LucideIcon; key: string }> = {
  Low: { tone: "success", icon: ShieldCheck, key: "low" },
  Medium: { tone: "warning", icon: AlertTriangle, key: "medium" },
  High: { tone: "danger", icon: ShieldAlert, key: "high" },
  NotAnalysed: { tone: "neutral", icon: ShieldQuestion, key: "notAnalysed" },
  Pending: { tone: "info", icon: Loader, key: "pending" },
};

export function RiskBadge({ level, className }: { level: RiskLevel; className?: string }) {
  const { t } = useTranslation();
  const r = RISK[level];
  return (
    <Badge tone={r.tone} icon={r.icon} className={className}>
      {t(`risk.${r.key}` as "risk.low")}
    </Badge>
  );
}
