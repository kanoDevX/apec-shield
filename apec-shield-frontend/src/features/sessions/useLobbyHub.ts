import { type HubConnection, HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { useEffect, useRef } from "react";

import type { ExamSessionStatus } from "./api";

export type LobbySessionMessage = { sessionId: string; status: ExamSessionStatus; isPaused: boolean };

/**
 * Student lobby hub (`/hubs/lobby`): pushes "session changed" and "you were removed". The waiting room also
 * polls the session, so a lost connection only makes it a few seconds slower.
 */
export function useLobbyHub(
  sessionId: string,
  enabled: boolean,
  handlers: { onChanged: (m: LobbySessionMessage) => void; onKicked: () => void },
): void {
  const ref = useRef(handlers);
  useEffect(() => {
    ref.current = handlers;
  });

  useEffect(() => {
    if (!enabled || !sessionId) return;
    let disposed = false;
    let hub: HubConnection;
    try {
      hub = new HubConnectionBuilder()
        .withUrl("/hubs/lobby", { withCredentials: true })
        .withAutomaticReconnect()
        .configureLogging(LogLevel.Warning)
        .build();
    } catch {
      return; // no realtime (e.g. no window location): the waiting room keeps polling
    }
    hub.on("SessionChanged", (m: LobbySessionMessage) => ref.current.onChanged(m));
    hub.on("Kicked", () => ref.current.onKicked());
    const join = () => hub.invoke<boolean>("JoinSession", sessionId).catch(() => false);
    hub.onreconnected(() => void join());
    void hub
      .start()
      .then(() => (disposed ? undefined : join()))
      .catch(() => undefined);
    return () => {
      disposed = true;
      void hub.stop();
    };
  }, [enabled, sessionId]);
}
