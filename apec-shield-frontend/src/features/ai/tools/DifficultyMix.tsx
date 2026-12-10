import { useTranslation } from "react-i18next";

import type { DifficultyMix as Mix } from "../api";

/** Three-way split of 100 % with two handles (easy | medium | hard). Both handles are native range inputs. */
export function DifficultyMix({ value, onChange }: { value: Mix; onChange: (next: Mix) => void }) {
  const { t } = useTranslation("ai");
  const a = value.easy;
  const b = value.easy + value.medium;
  const set = (nextA: number, nextB: number) => {
    const lo = Math.max(0, Math.min(nextA, nextB));
    const hi = Math.min(100, Math.max(nextA, nextB));
    onChange({ easy: lo, medium: hi - lo, hard: 100 - hi });
  };
  const thumb =
    "pointer-events-none absolute inset-x-0 top-0 h-8 w-full appearance-none bg-transparent [&::-moz-range-thumb]:pointer-events-auto [&::-moz-range-thumb]:size-5 [&::-moz-range-thumb]:cursor-grab [&::-moz-range-thumb]:rounded-full [&::-moz-range-thumb]:border-2 [&::-moz-range-thumb]:border-surface [&::-moz-range-thumb]:bg-fg [&::-webkit-slider-thumb]:pointer-events-auto [&::-webkit-slider-thumb]:size-5 [&::-webkit-slider-thumb]:cursor-grab [&::-webkit-slider-thumb]:appearance-none [&::-webkit-slider-thumb]:rounded-full [&::-webkit-slider-thumb]:border-2 [&::-webkit-slider-thumb]:border-surface [&::-webkit-slider-thumb]:bg-fg [&::-webkit-slider-thumb]:shadow-md focus-visible:outline-none focus-visible:[&::-webkit-slider-thumb]:ring-4 focus-visible:[&::-webkit-slider-thumb]:ring-primary/40";
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="text-sm font-medium text-fg">{t("tools.generate.mix")}</legend>
      <p className="text-xs text-muted">{t("tools.generate.mixHint")}</p>
      <div className="relative h-8">
        <div
          className="absolute inset-x-0 top-1/2 flex h-3 -translate-y-1/2 overflow-hidden rounded-full"
          aria-hidden="true"
        >
          <span className="h-full bg-success transition-[width] duration-150" style={{ width: `${value.easy}%` }} />
          <span className="h-full bg-info transition-[width] duration-150" style={{ width: `${value.medium}%` }} />
          <span className="h-full bg-danger transition-[width] duration-150" style={{ width: `${value.hard}%` }} />
        </div>
        <input
          type="range"
          min={0}
          max={100}
          step={5}
          value={a}
          aria-label={t("tools.generate.easyUntil")}
          aria-valuetext={t("tools.generate.easy", { percent: value.easy })}
          onChange={(e) => set(Number(e.target.value), b)}
          className={thumb}
        />
        <input
          type="range"
          min={0}
          max={100}
          step={5}
          value={b}
          aria-label={t("tools.generate.hardFrom")}
          aria-valuetext={t("tools.generate.hard", { percent: value.hard })}
          onChange={(e) => set(a, Number(e.target.value))}
          className={thumb}
        />
      </div>
      <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm tabular" aria-live="polite">
        <span className="inline-flex items-center gap-1.5">
          <span className="size-2.5 rounded-full bg-success" aria-hidden="true" />
          {t("tools.generate.easy", { percent: value.easy })}
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="size-2.5 rounded-full bg-info" aria-hidden="true" />
          {t("tools.generate.medium", { percent: value.medium })}
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="size-2.5 rounded-full bg-danger" aria-hidden="true" />
          {t("tools.generate.hard", { percent: value.hard })}
        </span>
      </p>
    </fieldset>
  );
}
