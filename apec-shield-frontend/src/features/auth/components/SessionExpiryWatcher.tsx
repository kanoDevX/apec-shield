import { useEffect, useState, useSyncExternalStore } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { Modal } from "@/components/ui/Dialog";
import { refreshSession } from "@/lib/api";

import { sessionExpiresAt, subscribeSession, WARNING_BEFORE_MS } from "../session";

/** Staff only: a modal one minute before the session ends, with "Stay signed in". */
export function SessionExpiryWatcher({ onExpired, onSignOut }: { onExpired: () => void; onSignOut: () => void }) {
  const { t } = useTranslation("auth");
  const expiresAt = useSyncExternalStore(subscribeSession, sessionExpiresAt);
  const [now, setNow] = useState(() => Date.now());
  const [extending, setExtending] = useState(false);
  const warnAt = expiresAt - WARNING_BEFORE_MS;
  const open = now >= warnAt;

  useEffect(() => {
    // Sleep until the warning, then tick every second (setTimeout is capped at ~24.8 days).
    const delay = Math.min(Math.max(warnAt - Date.now(), 0), 2_000_000_000);
    if (delay > 0) {
      const timer = window.setTimeout(() => setNow(Date.now()), delay);
      return () => window.clearTimeout(timer);
    }
    const tick = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(tick);
  }, [warnAt, now]);

  useEffect(() => {
    if (now >= expiresAt) onExpired();
  }, [now, expiresAt, onExpired]);

  const extend = async () => {
    setExtending(true);
    const ok = await refreshSession(); // a successful refresh renews the clock via onRefreshed
    setExtending(false);
    setNow(Date.now());
    if (!ok) onExpired();
  };

  const seconds = Math.max(0, Math.ceil((expiresAt - now) / 1000));

  return (
    <Modal
      open={open && seconds > 0}
      onClose={() => void extend()}
      title={t("session.expiringTitle")}
      description={t("session.expiringText", { seconds })}
      size="sm"
      dismissible={!extending}
      footer={
        <>
          <Button variant="secondary" onClick={onSignOut} disabled={extending}>
            {t("session.signOut")}
          </Button>
          <Button onClick={() => void extend()} loading={extending}>
            {t("session.extend")}
          </Button>
        </>
      }
    />
  );
}
