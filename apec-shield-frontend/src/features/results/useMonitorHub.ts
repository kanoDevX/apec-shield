import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import { useEffect, useRef, useState } from "react";

import type { AttemptStatus, LiveAttempt, ViolationAction } from "./api";

export type ProgressMessage = {
  attemptId: string;
  answered: number;
  questionCount: number;
  currentPosition: number | null;
};
export type ViolationMessage = { attemptId: string; type: string; action: ViolationAction; at: string };
export type EndedMessage = { attemptId: string; status: AttemptStatus; reason: string | null; percent: number | null };
export type HeartbeatMessage = { attemptId: string; online: boolean; at: string };

export type MonitorHandlers = {
  onAttemptChanged: (a: LiveAttempt) => void;
  onProgress: (m: ProgressMessage) => void;
  onViolation: (m: ViolationMessage) => void;
  onEnded: (m: EndedMessage) => void;
  onHeartbeat: (m: HeartbeatMessage) => void;
  /** Joined (or re-joined after a reconnect): reload the snapshot. */
  onJoined: () => void;
};

export type MonitorStatus = "connecting" | "live" | "reconnecting" | "offline" | "denied";

/** `/hubs/monitor` + `JoinTest(testId)` (prompt 07 §3), re-joined after every reconnect. */
export function useMonitorHub(testId: string, handlers: MonitorHandlers): MonitorStatus {
  const [status, setStatus] = useState<MonitorStatus>("connecting");
  const ref = useRef(handlers);
  useEffect(() => {
    ref.current = handlers;
  });

  useEffect(() => {
    let disposed = false;
    const hub = new HubConnectionBuilder()
      .withUrl("/hubs/monitor", { withCredentials: true })
      .withAutomaticReconnect([0, 1000, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.None)
      .build();

    const join = async () => {
      const ok = await hub.invoke<boolean>("JoinTest", testId).catch(() => false);
      if (disposed) return;
      setStatus(ok ? "live" : "denied");
      if (ok) ref.current.onJoined();
    };

    hub.on("AttemptChanged", (a: LiveAttempt) => ref.current.onAttemptChanged(a));
    hub.on("Progress", (m: ProgressMessage) => ref.current.onProgress(m));
    hub.on("Violation", (m: ViolationMessage) => ref.current.onViolation(m));
    hub.on("AttemptEnded", (m: EndedMessage) => ref.current.onEnded(m));
    hub.on("HeartbeatState", (m: HeartbeatMessage) => ref.current.onHeartbeat(m));
    hub.onreconnecting(() => !disposed && setStatus("reconnecting"));
    hub.onreconnected(() => void join());
    hub.onclose(() => !disposed && setStatus("offline"));

    hub
      .start()
      .then(join)
      .catch(() => !disposed && setStatus("offline"));

    return () => {
      disposed = true;
      if (hub.state === HubConnectionState.Connected) void hub.invoke("LeaveTest", testId).catch(() => undefined);
      void hub.stop();
    };
  }, [testId]);

  return status;
}
