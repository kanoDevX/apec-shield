/**
 * Server clock from the `X-Server-Time` header (spec §6.3.8). `serverNow()` advances with the monotonic
 * `performance.now()` from the last sync, so changing the PC clock does not change the remaining exam time.
 * Kept in memory only.
 */
let offsetMs = 0;
let syncServer: number | null = null;
let syncPerf = 0;
const listeners = new Set<() => void>();

export function recordServerTime(iso: string, receivedAt = Date.now()): void {
  const server = Date.parse(iso);
  if (Number.isNaN(server)) return;
  const next = server - receivedAt;
  const first = syncServer === null;
  // Re-anchor the monotonic clock: server time at the moment the response arrived.
  syncServer = server;
  syncPerf = performance.now() - (Date.now() - receivedAt);
  if (!first && Math.abs(next - offsetMs) < 250) return; // ignore jitter for subscribers
  offsetMs = next;
  for (const listener of listeners) listener();
}

export function getServerOffsetMs(): number {
  return offsetMs;
}

/** Current server time (epoch ms), independent of later changes to the PC clock. */
export function serverNow(): number {
  return syncServer === null ? Date.now() + offsetMs : syncServer + (performance.now() - syncPerf);
}

export function subscribeServerOffset(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
