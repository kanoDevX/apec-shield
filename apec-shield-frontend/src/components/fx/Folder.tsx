import { cn } from "@/lib/cn";

/**
 * Empty-category illustration: a brand-coloured folder whose papers peek out on hover/focus of the parent
 * `.group` (idea of React Bits "Folder", rebuilt small with CSS only). Decorative; static under reduced motion.
 */
export function Folder({ className, size = 96 }: { className?: string; size?: number }) {
  const paper =
    "absolute left-1/2 w-[70%] -translate-x-1/2 rounded-md border border-line bg-surface shadow-sm transition-transform duration-[var(--duration-medium)] ease-[var(--ease-standard)] motion-reduce:transition-none";
  return (
    <span
      aria-hidden="true"
      className={cn("relative inline-block", className)}
      style={{ width: size, height: size * 0.8 }}
    >
      {/* back plate with tab */}
      <span className="absolute inset-x-0 bottom-0 h-[85%] rounded-lg rounded-tl-none bg-primary/70" />
      <span className="absolute top-[4%] left-0 h-[16%] w-[42%] rounded-t-lg bg-primary/70" />
      {/* papers */}
      <span
        className={cn(
          paper,
          "bottom-[18%] h-[62%] group-hover:-translate-y-[22%] group-focus-within:-translate-y-[22%]",
        )}
      />
      <span
        className={cn(
          paper,
          "bottom-[14%] h-[58%] w-[78%] rotate-[-4deg] group-hover:-translate-y-[12%] group-hover:rotate-[-9deg] group-focus-within:-translate-y-[12%]",
        )}
      >
        <span className="absolute top-[22%] left-[12%] h-[8%] w-[60%] rounded-full bg-line" />
        <span className="absolute top-[42%] left-[12%] h-[8%] w-[44%] rounded-full bg-line" />
      </span>
      {/* front flap */}
      <span className="absolute inset-x-0 bottom-0 h-[66%] origin-bottom rounded-lg bg-gradient-to-b from-primary to-[color-mix(in_oklab,var(--color-primary)_80%,black)] shadow-md transition-transform duration-[var(--duration-medium)] ease-[var(--ease-standard)] group-hover:[transform:perspective(400px)_rotateX(-24deg)] group-focus-within:[transform:perspective(400px)_rotateX(-24deg)] motion-reduce:transition-none" />
    </span>
  );
}
