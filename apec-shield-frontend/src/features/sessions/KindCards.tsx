import "./locales";

import { BookOpenCheck, GraduationCap, type LucideIcon, ShieldCheck } from "lucide-react";
import { useId } from "react";
import { useTranslation } from "react-i18next";

import { Checkbox } from "@/components/ui/Choice";
import type { SaveTestRequest, TestKind } from "@/features/teacher/api";
import { cn } from "@/lib/cn";

import { type KindPreset, type Network, useKindPresets, useNetworks } from "./api";

const KINDS: readonly { kind: TestKind; icon: LucideIcon }[] = [
  { kind: "Exam", icon: ShieldCheck },
  { kind: "Quiz", icon: GraduationCap },
  { kind: "Practice", icon: BookOpenCheck },
];

/** Settings a kind preset sets (the teacher can still change the allowed ones afterwards). */
export function applyPreset(settings: SaveTestRequest, preset: KindPreset): SaveTestRequest {
  return {
    ...settings,
    kind: preset.kind,
    antiCheat: { ...preset.antiCheat },
    maxAttempts: preset.maxAttempts,
    resultVisibility: preset.resultVisibility,
    ...(preset.allowsSessionsAndNetworks ? {} : { requireSession: false, allowedNetworkIds: null }),
  };
}

/** Three cards Exam / Quiz / Practice with what changes (ТЗ 10 §5). A radio group underneath. */
export function KindCards({
  value,
  onChange,
  disabled,
}: {
  value: TestKind;
  onChange: (preset: KindPreset) => void;
  disabled?: boolean;
}) {
  const { t } = useTranslation("sessions");
  const name = useId();
  const presets = useKindPresets();

  return (
    <fieldset className="flex flex-col gap-3" disabled={disabled || !presets.data}>
      <legend className="mb-1 text-sm font-semibold text-fg">{t("kind.legend")}</legend>
      <div className="grid gap-3 sm:grid-cols-3">
        {KINDS.map(({ kind, icon: Icon }) => {
          const checked = value === kind;
          const preset = presets.data?.find((p) => p.kind === kind);
          return (
            <label
              key={kind}
              className={cn(
                "relative flex cursor-pointer flex-col gap-2 rounded-[var(--radius-card)] border p-4 transition-colors duration-[var(--duration-fast)]",
                "has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-primary",
                "has-[:disabled]:cursor-not-allowed has-[:disabled]:opacity-60",
                checked ? "border-primary bg-primary-tint" : "border-line bg-surface hover:border-line-strong",
              )}
            >
              <input
                type="radio"
                name={name}
                value={kind}
                checked={checked}
                onChange={() => preset && onChange(preset)}
                className="sr-only"
              />
              <span className="flex items-center gap-2 font-semibold text-fg">
                <Icon className={cn("size-5", checked ? "text-primary" : "text-muted")} aria-hidden="true" />
                {t(`kind.${kind}.name`)}
              </span>
              <span className="text-xs leading-relaxed text-muted">{t(`kind.${kind}.text`)}</span>
            </label>
          );
        })}
      </div>
    </fieldset>
  );
}

/** Classroom session and network restriction for Exam / Quiz (F07–F08). */
export function SessionNetworkSettings({
  requireSession,
  networkIds,
  onChange,
  disabled,
}: {
  requireSession: boolean;
  networkIds: string[] | null;
  onChange: (patch: { requireSession?: boolean; allowedNetworkIds?: string[] | null }) => void;
  disabled?: boolean;
}) {
  const { t } = useTranslation("sessions");
  const networks = useNetworks();
  const selected = new Set(networkIds ?? []);
  const toggle = (n: Network, on: boolean) => {
    const next = new Set(selected);
    if (on) next.add(n.id);
    else next.delete(n.id);
    onChange({ allowedNetworkIds: next.size ? [...next] : null });
  };

  return (
    <div className="flex flex-col gap-4">
      <Checkbox
        checked={requireSession}
        disabled={disabled}
        onChange={(e) => onChange({ requireSession: e.target.checked })}
        label={t("settings.requireSession")}
        description={t("settings.requireSessionHint")}
      />
      <fieldset className="flex flex-col gap-2" disabled={disabled}>
        <legend className="text-sm font-medium text-fg">{t("settings.networks")}</legend>
        <p className="text-xs text-muted">{t("settings.networksHint")}</p>
        {networks.data?.length ? (
          <ul className="flex flex-col gap-1">
            {networks.data.map((n) => (
              <li key={n.id}>
                <Checkbox checked={selected.has(n.id)} onChange={(e) => toggle(n, e.target.checked)} label={n.name} />
              </li>
            ))}
          </ul>
        ) : (
          <p className="text-sm text-muted">{networks.isPending ? "…" : t("settings.noNetworks")}</p>
        )}
      </fieldset>
    </div>
  );
}
