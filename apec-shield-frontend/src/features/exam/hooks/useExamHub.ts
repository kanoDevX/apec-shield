import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from "@microsoft/signalr";
import { useEffect, useRef, useState } from "react";

import type { AttemptStatus, ViolationType } from "@/features/student/api";

import type { ViolationOutcome, ViolationReport } from "../api";

/* Server → client messages (ApecShield.Api/Hubs/IExamClient). */
export type TerminatedMessage = { attemptId: string; reason: AttemptStatus; code: string };
export type WarningMessage = { attemptId: string; type: ViolationType; warningsLeft: number };
export type TimeAdjustedMessage = { attemptId: string; deadlineAt: string };
export type QuestionExpiredMessage = { attemptId: string; position: number };
export type SessionPausedMessage = {
  attemptId: string;
  paused: boolean;
  deadlineAt: string;
  remainingSeconds: number;
  /** The teacher's optional note, only while paused. */
  reason?: string | null;
};

export type HubHandlers = {
  onTerminated: (m: TerminatedMessage) => void;
  onWarning: (m: WarningMessage) => void;
  onTimeAdjusted: (m: TimeAdjustedMessage) => void;
  onForceSubmit: () => void;
  onQuestionExpired: (m: QuestionExpiredMessage) => void;
  onSessionPaused: (m: SessionPausedMessage) => void;
  /** The connection is gone for good (all reconnect attempts failed). */
  onClosed: () => void;
};

export type Heartbeat = {
  visible: boolean;
  focused: boolean;
  fullscreen: boolean;
  position: number | null;
  clientTime: string;
};

export type HubStatus = "connecting" | "connected" | "reconnecting" | "disconnected";

export const RECONNECT_DELAYS = [0, 1000, 2000, 5000];

type Options = {
  attemptId: string;
  tabId: string;
  enabled: boolean;
  heartbeatSeconds: number;
  heartbeat: () => Heartbeat;
  handlers: HubHandlers;
};

/**
 * `/hubs/exam` connection: cookie auth, automatic reconnect [0, 1, 2, 5 s], a heartbeat every
 * few seconds and the server pushes. `report` prefers the hub and returns `null` when it is not connected so
 * the caller can fall back to REST.
 */
export function useExamHub({ attemptId, tabId, enabled, heartbeatSeconds, heartbeat, handlers }: Options) {
  const [status, setStatus] = useState<HubStatus>("connecting");
  const connection = useRef<HubConnection | null>(null);
  const handlersRef = useRef(handlers);
  const heartbeatRef = useRef(heartbeat);
  useEffect(() => {
    handlersRef.current = handlers;
    heartbeatRef.current = heartbeat;
  });

  useEffect(() => {
    if (!enabled) return;
    let disposed = false;
    const hub = new HubConnectionBuilder()
      .withUrl(`/hubs/exam?attemptId=${encodeURIComponent(attemptId)}&tabId=${encodeURIComponent(tabId)}`, {
        withCredentials: true,
      })
      .withAutomaticReconnect(RECONNECT_DELAYS)
      .configureLogging(LogLevel.None)
      .build();
    connection.current = hub;

    hub.on("AttemptTerminated", (m: TerminatedMessage) => handlersRef.current.onTerminated(m));
    hub.on("Warning", (m: WarningMessage) => handlersRef.current.onWarning(m));
    hub.on("TimeAdjusted", (m: TimeAdjustedMessage) => handlersRef.current.onTimeAdjusted(m));
    hub.on("ForceSubmit", () => handlersRef.current.onForceSubmit());
    hub.on("QuestionExpired", (m: QuestionExpiredMessage) => handlersRef.current.onQuestionExpired(m));
    hub.on("SessionPaused", (m: SessionPausedMessage) => handlersRef.current.onSessionPaused(m));
    hub.onreconnecting(() => !disposed && setStatus("reconnecting"));
    hub.onreconnected(() => !disposed && setStatus("connected"));
    hub.onclose(() => {
      if (disposed) return;
      setStatus("disconnected");
      handlersRef.current.onClosed();
    });

    setStatus("connecting");
    hub
      .start()
      .then(() => !disposed && setStatus("connected"))
      .catch(() => {
        if (disposed) return;
        setStatus("disconnected");
        handlersRef.current.onClosed();
      });

    const beat = window.setInterval(
      () => {
        if (hub.state === HubConnectionState.Connected) {
          hub.invoke("Heartbeat", heartbeatRef.current()).catch(() => undefined);
        }
      },
      Math.max(2, heartbeatSeconds) * 1000,
    );

    return () => {
      disposed = true;
      window.clearInterval(beat);
      connection.current = null;
      void hub.stop();
    };
  }, [attemptId, tabId, enabled, heartbeatSeconds]);

  const report = async (body: ViolationReport): Promise<ViolationOutcome | null | undefined> => {
    const hub = connection.current;
    if (!hub || hub.state !== HubConnectionState.Connected) return undefined;
    return hub.invoke<ViolationOutcome | null>("ReportViolation", body);
  };

  const stop = () => {
    const hub = connection.current;
    connection.current = null;
    if (hub) void hub.stop();
  };

  return { status, report, stop };
}
