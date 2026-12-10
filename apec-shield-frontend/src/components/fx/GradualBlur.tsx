import { cn } from "@/lib/cn";

const LAYERS = [0.5, 1, 2, 4] as const;

/**
 * Soft blur where a scrolling list meets its edge (idea of React Bits "Gradual Blur", rebuilt with a few
 * stacked backdrop-filter layers, each masked to a band). Place inside a `relative` scroll frame; decorative.
 */
export function GradualBlur({
  position = "bottom",
  height = 40,
  className,
}: {
  position?: "top" | "bottom";
  height?: number;
  className?: string;
}) {
  const dir = position === "bottom" ? "to bottom" : "to top";
  return (
    <div
      aria-hidden="true"
      className={cn(
        "pointer-events-none sticky z-10 -mb-px w-full",
        position === "bottom" ? "bottom-0" : "top-0",
        className,
      )}
      style={{ height, marginTop: position === "bottom" ? -height : 0, marginBottom: position === "top" ? -height : 0 }}
    >
      {LAYERS.map((blur, i) => {
        const start = (i / LAYERS.length) * 100;
        const end = ((i + 2) / LAYERS.length) * 100;
        const mask = `linear-gradient(${dir}, transparent ${start}%, black ${Math.min(end, 100)}%)`;
        return (
          <span
            key={blur}
            className="absolute inset-0"
            style={{
              backdropFilter: `blur(${blur}px)`,
              WebkitBackdropFilter: `blur(${blur}px)`,
              maskImage: mask,
              WebkitMaskImage: mask,
            }}
          />
        );
      })}
      <span
        className="absolute inset-0"
        style={{
          background: `linear-gradient(${dir}, transparent, color-mix(in oklab, var(--color-surface) 70%, transparent))`,
        }}
      />
    </div>
  );
}
