import { useEffect, useState } from "react";

const TILES = 24;

function clock(): string {
  return new Date().toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });
}

/**
 * Repeated name + current time across the question card (prompt 06 §3). React re-renders it every
 * 30 s, so removing it with a quick CSS toggle in DevTools does not last.
 */
export function Watermark({ text }: { text: string }) {
  const [time, setTime] = useState(clock);
  useEffect(() => {
    const id = window.setInterval(() => setTime(clock()), 30_000);
    return () => window.clearInterval(id);
  }, []);
  const label = `${text} · ${time}`;
  return (
    <div
      aria-hidden="true"
      data-watermark
      className="pointer-events-none absolute inset-0 z-10 grid select-none grid-cols-3 content-around gap-y-16 overflow-hidden text-xs font-medium text-fg opacity-[0.07]"
    >
      {Array.from({ length: TILES }, (_, i) => (
        <span key={`${i}-${time}`} className="-rotate-[20deg] whitespace-nowrap text-center">
          {label}
        </span>
      ))}
    </div>
  );
}
