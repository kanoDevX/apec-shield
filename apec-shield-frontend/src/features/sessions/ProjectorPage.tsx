import "./locales";

import { useQuery } from "@tanstack/react-query";
import { Maximize, Users } from "lucide-react";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { useParams } from "react-router";

import { Logo } from "@/components/ui/Logo";
import { useTest } from "@/features/teacher/api";
import { enterFullscreen } from "@/lib/fullscreen";

import { activeParticipants, pinSecondsLeft, sessionKeys, sessionsApi, useSession } from "./api";

/**
 * `/teacher/tests/:testId/sessions/:sessionId/projector` (ТЗ 10 §1): the room PIN for the classroom screen.
 * Ink background, huge mono digits, a linear 30-second ring; nothing sensitive, nothing else moves.
 */
export function ProjectorPage() {
  const { testId = "", sessionId = "" } = useParams();
  const { t } = useTranslation("sessions");
  const session = useSession(testId, sessionId);
  const test = useTest(testId);
  const [now, setNow] = useState(() => Date.now());

  const pin = useQuery({
    queryKey: sessionKeys.pin(testId, sessionId),
    queryFn: () => sessionsApi.pin(testId, sessionId),
    enabled: session.data?.status !== "Closed",
    refetchOnWindowFocus: true,
  });

  // One clock for the ring and the countdown; a new PIN is fetched the moment the old one runs out.
  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), 250);
    return () => window.clearInterval(id);
  }, []);
  const left = pin.data ? pinSecondsLeft(pin.data.validUntil, now) : 0;
  const step = pin.data?.stepSeconds ?? 30;
  const { refetch, isFetching } = pin;
  useEffect(() => {
    if (pin.data && left <= 0 && !isFetching) void refetch();
  }, [left, pin.data, isFetching, refetch]);

  const joined = session.data ? activeParticipants(session.data).length : 0;
  const closed = session.data?.status === "Closed";
  const digits = (pin.data?.pin ?? "").padEnd(6, "·");

  const r = 54;
  const c = 2 * Math.PI * r;
  const fraction = pin.data ? Math.min(1, (Date.parse(pin.data.validUntil) - now) / 1000 / step) : 0;

  return (
    <main
      data-shell="exam"
      className="flex min-h-dvh flex-col bg-[#111412] px-8 py-6 text-white [color-scheme:dark] [forced-color-adjust:auto]"
    >
      <header className="flex items-center justify-between gap-4">
        <span className="text-white [&_*]:text-white">
          <Logo size="sm" tone="onDark" />
        </span>
        <button
          type="button"
          onClick={() => void enterFullscreen().catch(() => undefined)}
          className="inline-flex items-center gap-2 rounded-full border border-white/25 px-4 py-2 text-sm hover:bg-white/10 focus-visible:outline-2 focus-visible:outline-white"
        >
          <Maximize className="size-4" aria-hidden="true" />
          {t("projector.fullscreen")}
        </button>
      </header>

      <div className="flex flex-1 flex-col items-center justify-center gap-10 text-center">
        <div>
          <p className="text-2xl font-semibold text-white/80">{test.data?.title ?? " "}</p>
          {session.data ? <p className="mt-1 text-lg text-white/60">{session.data.room}</p> : null}
        </div>

        {closed ? (
          <p className="text-5xl font-semibold">{t("projector.closed")}</p>
        ) : (
          <>
            <p className="max-w-3xl text-2xl leading-relaxed text-white/90">{t("projector.instructions")}</p>
            <div className="flex flex-wrap items-center justify-center gap-12">
              <p
                className="font-mono text-[clamp(4rem,14vw,11rem)] leading-none font-semibold tracking-[0.18em] tabular-nums"
                aria-live="polite"
              >
                {/* Read digit by digit; the big 3+3 split is only for the eyes. */}
                <span className="sr-only">
                  {t("projector.pinLabel", { pin: (pin.data?.pin ?? "").split("").join(" ") })}
                </span>
                <span aria-hidden="true">
                  {digits.slice(0, 3)}
                  <span className="inline-block w-[0.35em]" />
                  {digits.slice(3)}
                </span>
              </p>
              <figure className="relative size-40" aria-label={t("projector.secondsLeft", { count: left })}>
                <svg viewBox="0 0 120 120" className="size-full -rotate-90" aria-hidden="true">
                  <circle cx="60" cy="60" r={r} fill="none" stroke="rgb(255 255 255 / 0.15)" strokeWidth="8" />
                  <circle
                    cx="60"
                    cy="60"
                    r={r}
                    fill="none"
                    stroke="#4ade80"
                    strokeWidth="8"
                    strokeLinecap="round"
                    strokeDasharray={c}
                    strokeDashoffset={c * (1 - fraction)}
                    style={{ transition: "stroke-dashoffset 250ms linear" }}
                  />
                </svg>
                <figcaption className="absolute inset-0 flex items-center justify-center font-mono text-5xl tabular-nums">
                  {left}
                </figcaption>
              </figure>
            </div>
          </>
        )}

        <p className="inline-flex items-center gap-3 text-3xl" aria-live="polite">
          <Users className="size-8" aria-hidden="true" />
          {t("projector.joined", { count: joined })}
        </p>
      </div>
    </main>
  );
}
