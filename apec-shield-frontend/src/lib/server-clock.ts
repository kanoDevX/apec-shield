/**
 * Offset between the server clock and this PC, from the `X-Server-Time` header (spec §6.3.8).
 * Remaining exam time is always `deadline − (Date.now() + offset)`, so changing the PC clock
 * has no effect. Kept in memory only.
 */
let offsetMs = 0;
const listeners = new Set<() => void>();

export function recordServerTime(iso: string, receivedAt = Date.now()): void {
  const server = Date.parse(iso);
  if (Number.isNaN(server)) return;
  const next = server - receivedAt;
  if (Math.abs(next - offsetMs) < 250) return; // ignore jitter
  offsetMs = next;
  for (const listener of listeners) listener();
}

export function getServerOffsetMs(): number {
  return offsetMs;
}

export function serverNow(): number {
  return Date.now() + offsetMs;
}

export function subscribeServerOffset(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
