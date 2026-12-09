import { useEffect, useRef } from "react";

/**
 * Slowly drifting contour lines for the AuthShell brand panel (design-factor: React Bits
 * "Topography", rewritten in canvas with the brand colours). Decorative only: `aria-hidden`
 * on the parent. Load it lazily and only via {@link shouldShowFx}.
 */
export default function Topography({ lines = 22 }: { lines?: number }) {
  const canvasRef = useRef<HTMLCanvasElement>(null);

  useEffect(() => {
    const canvas = canvasRef.current;
    const ctx = canvas?.getContext("2d");
    if (!canvas || !ctx) return;

    let frame = 0;
    let last = 0;
    let width = 0;
    let height = 0;
    const dpr = Math.min(window.devicePixelRatio || 1, 2);

    const resize = () => {
      width = canvas.clientWidth;
      height = canvas.clientHeight;
      canvas.width = Math.round(width * dpr);
      canvas.height = Math.round(height * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    };
    resize();
    const observer = new ResizeObserver(resize);
    observer.observe(canvas);

    const draw = (now: number) => {
      frame = requestAnimationFrame(draw);
      if (document.hidden || now - last < 1000 / 30) return; // 30 fps is plenty for drift
      last = now;
      const t = now / 9000;
      ctx.clearRect(0, 0, width, height);
      const gap = height / (lines - 1);
      for (let i = 0; i < lines; i++) {
        const base = i * gap;
        // Every fifth line is an "index contour": brighter, like on a survey map.
        ctx.strokeStyle = i % 5 === 0 ? "rgb(76 195 138 / 0.32)" : "rgb(76 195 138 / 0.14)";
        ctx.lineWidth = i % 5 === 0 ? 1.2 : 0.8;
        ctx.beginPath();
        for (let x = 0; x <= width + 8; x += 8) {
          const u = x / Math.max(width, 1);
          const y =
            base +
            Math.sin(u * 5.2 + t + i * 0.35) * gap * 0.9 +
            Math.sin(u * 11.7 - t * 1.6 + i * 0.12) * gap * 0.35 +
            Math.cos(u * 2.1 + t * 0.7 - i * 0.2) * gap * 1.4;
          if (x === 0) ctx.moveTo(x, y);
          else ctx.lineTo(x, y);
        }
        ctx.stroke();
      }
    };
    frame = requestAnimationFrame(draw);

    return () => {
      cancelAnimationFrame(frame);
      observer.disconnect();
    };
  }, [lines]);

  return <canvas ref={canvasRef} className="size-full" />;
}

/** Off under reduced motion and on weak devices (prompt 02 design inputs). */
export function shouldShowFx(): boolean {
  if (typeof window === "undefined") return false;
  if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return false;
  const cores = navigator.hardwareConcurrency;
  return !(typeof cores === "number" && cores <= 4);
}
