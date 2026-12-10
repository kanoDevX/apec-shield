import "./locales";

import { ArrowLeft, DoorOpen } from "lucide-react";
import { useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate } from "react-router";

import { Button } from "@/components/ui/Button";
import { CodeInput, type CodeInputHandle } from "@/features/auth/components/CodeInput";
import { describeError } from "@/lib/errors";

import { PIN_LENGTH, sessionsApi } from "./api";

/** `/student/join` (ТЗ 10 §2): the 6-digit room PIN from the projector, then the waiting room. */
export function JoinSessionPage() {
  const { t } = useTranslation("sessions");
  const navigate = useNavigate();
  const codeRef = useRef<CodeInputHandle>(null);
  const [pin, setPin] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const join = async (value: string) => {
    if (value.length !== PIN_LENGTH || busy) return;
    setBusy(true);
    setError(null);
    try {
      const session = await sessionsApi.join(value);
      navigate(`/student/sessions/${session.sessionId}`, { replace: true });
    } catch (e) {
      setError(describeError(e).message);
      setBusy(false);
      codeRef.current?.shake();
      codeRef.current?.focusFirst();
    }
  };

  return (
    <div className="mx-auto flex w-full max-w-md flex-col gap-6 py-6">
      <Link to="/student" className="inline-flex items-center gap-1 self-start text-sm text-muted hover:text-fg">
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t("join.back")}
      </Link>
      <form
        className="card flex flex-col items-center gap-5 p-6 text-center sm:p-8"
        onSubmit={(e) => {
          e.preventDefault();
          void join(pin);
        }}
      >
        <span className="inline-flex size-14 items-center justify-center rounded-full bg-primary-tint text-primary">
          <DoorOpen className="size-7" aria-hidden="true" />
        </span>
        <div className="flex flex-col gap-1">
          <h1 className="text-2xl font-semibold text-fg">{t("join.title")}</h1>
          <p className="text-sm text-muted">{t("join.text")}</p>
        </div>
        <div className="w-full">
          <CodeInput
            ref={codeRef}
            label={t("join.code")}
            value={pin}
            onChange={(v) => {
              if (v !== pin) setError(null);
              setPin(v);
            }}
            onComplete={(v) => void join(v)}
            error={error ?? undefined}
            disabled={busy}
            focusOnMount
          />
        </div>
        <Button type="submit" className="w-full" loading={busy} disabled={pin.length !== PIN_LENGTH}>
          {t("join.submit")}
        </Button>
      </form>
    </div>
  );
}
