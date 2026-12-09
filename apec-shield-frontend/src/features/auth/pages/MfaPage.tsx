import { useRef, useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useSearchParams } from "react-router";

import { Button } from "@/components/ui/Button";
import { Input } from "@/components/ui/Input";
import { isApiError } from "@/lib/api";
import { describeError } from "@/lib/errors";
import { setLanguage } from "@/lib/i18n";
import { useCooldown } from "@/lib/useCooldown";

import { useVerifyMfa } from "../api";
import { AuthHeading } from "../components/AuthHeading";
import { AuthLayout } from "../components/AuthLayout";
import { CodeInput, type CodeInputHandle } from "../components/CodeInput";
import { FormError } from "../components/FormError";
import { homeFor, nextStepFor, withReturnTo } from "../routing";

export function MfaPage() {
  const { t } = useTranslation(["auth", "errors"]);
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const returnTo = params.get("returnTo");
  const verify = useVerifyMfa();
  const cooldown = useCooldown();
  const codeRef = useRef<CodeInputHandle>(null);

  const [mode, setMode] = useState<"app" | "recovery">("app");
  const [code, setCode] = useState("");
  const [recovery, setRecovery] = useState("");
  const [error, setError] = useState<unknown>(null);

  const submit = async (body: { code?: string; recoveryCode?: string }) => {
    if (verify.isPending || cooldown.remaining > 0) return;
    setError(null);
    try {
      const result = await verify.mutateAsync(body);
      const step = nextStepFor(result.status);
      if (step) {
        navigate(withReturnTo(step, returnTo), { replace: true });
      } else if (result.user) {
        await setLanguage(result.user.preferredLanguage);
        navigate(homeFor(result.user.role, returnTo), { replace: true });
      }
    } catch (err) {
      setError(err);
      if (isApiError(err) && err.status === 429) cooldown.start(err.retryAfter ?? 60);
      if (body.code) {
        setCode("");
        codeRef.current?.shake();
        codeRef.current?.focusFirst();
      }
    }
  };

  const onRecoverySubmit = (event: FormEvent) => {
    event.preventDefault();
    const value = recovery.trim();
    if (!value) {
      setError(new Error("required"));
      return;
    }
    void submit({ recoveryCode: value });
  };

  // The ticket cookie expired or is missing: the user has to start over.
  const ticketGone = isApiError(error) && error.status === 401;
  const message =
    cooldown.remaining > 0
      ? t("errors:codes.RATE_LIMITED", { seconds: cooldown.remaining })
      : error instanceof Error && error.message === "required"
        ? t("errors:field.REQUIRED")
        : error
          ? describeError(error).message
          : undefined;

  return (
    <AuthLayout>
      <div className="flex flex-col gap-6">
        <div className="flex flex-col gap-1.5">
          <AuthHeading text={t("auth:mfa.title")} />
          <p className="text-sm text-muted">{mode === "app" ? t("auth:mfa.subtitle") : t("auth:mfa.recoveryHint")}</p>
        </div>

        {mode === "app" ? (
          <form
            className="flex flex-col gap-4"
            noValidate
            onSubmit={(event) => {
              event.preventDefault();
              if (code.length === 6) void submit({ code });
            }}
          >
            <CodeInput
              ref={codeRef}
              label={t("auth:mfa.codeLabel")}
              value={code}
              onChange={setCode}
              onComplete={(value) => void submit({ code: value })}
              error={ticketGone ? undefined : message}
              disabled={verify.isPending || cooldown.remaining > 0}
              focusOnMount
            />
            {ticketGone ? <FormError error={error} /> : null}
            <Button
              type="submit"
              size="lg"
              loading={verify.isPending}
              disabled={code.length !== 6 || cooldown.remaining > 0}
            >
              {t("auth:mfa.submit")}
            </Button>
          </form>
        ) : (
          <form className="flex flex-col gap-4" noValidate onSubmit={onRecoverySubmit}>
            {ticketGone ? <FormError error={error} /> : null}
            <Input
              label={t("auth:mfa.recoveryLabel")}
              value={recovery}
              onChange={(event) => setRecovery(event.target.value)}
              autoComplete="off"
              autoCapitalize="none"
              spellCheck={false}
              className="font-mono"
              maxLength={32}
              error={ticketGone ? undefined : message}
              required
            />
            <Button type="submit" size="lg" loading={verify.isPending} disabled={cooldown.remaining > 0}>
              {t("auth:mfa.submit")}
            </Button>
          </form>
        )}

        <div className="flex flex-col items-center gap-2 text-sm">
          <button
            type="button"
            className="font-medium text-primary underline-offset-4 hover:underline"
            onClick={() => {
              setMode((m) => (m === "app" ? "recovery" : "app"));
              setError(null);
            }}
          >
            {mode === "app" ? t("auth:mfa.useRecovery") : t("auth:mfa.useApp")}
          </button>
          <Link to={withReturnTo("/login", returnTo)} className="text-muted underline-offset-4 hover:underline">
            {t("auth:mfa.back")}
          </Link>
        </div>
      </div>
    </AuthLayout>
  );
}
