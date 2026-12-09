import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { useNavigate, useSearchParams } from "react-router";

import { Button } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { Stepper } from "@/components/ui/Progress";
import { Skeleton } from "@/components/ui/States";
import { describeError } from "@/lib/errors";
import { setLanguage } from "@/lib/i18n";

import { authApi, authKeys, useEnableMfa, type MfaEnableResponse } from "../api";
import { AuthHeading } from "../components/AuthHeading";
import { AuthLayout } from "../components/AuthLayout";
import { CodeInput, type CodeInputHandle } from "../components/CodeInput";
import { FormError } from "../components/FormError";
import { RecoveryCodes } from "../components/RecoveryCodes";
import { homeFor } from "../routing";

/** Groups the base32 key in fours so it can be typed by hand. */
function groupKey(key: string): string {
  return key
    .replace(/\s+/g, "")
    .replace(/(.{4})/g, "$1 ")
    .trim();
}

export function MfaEnrollPage() {
  const { t } = useTranslation(["auth", "errors"]);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [params] = useSearchParams();
  const returnTo = params.get("returnTo");
  const codeRef = useRef<CodeInputHandle>(null);

  // POST, but idempotent per visit: the query cache makes StrictMode's double mount share one call.
  const setup = useQuery({
    queryKey: [...authKeys.all, "mfa-setup"],
    queryFn: authApi.beginMfaSetup,
    staleTime: Infinity,
    gcTime: 0,
    retry: false,
  });
  const enable = useEnableMfa();

  const [qr, setQr] = useState<string | null>(null);
  const [code, setCode] = useState("");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<MfaEnableResponse | null>(null);
  const [saved, setSaved] = useState(false);

  useEffect(() => {
    const uri = setup.data?.otpauthUri;
    if (!uri) return;
    let cancelled = false;
    // Rendered locally: the secret never goes to an external QR service.
    void import("qrcode").then(({ toDataURL }) =>
      toDataURL(uri, {
        errorCorrectionLevel: "M",
        margin: 1,
        width: 208,
        color: { dark: "#111412", light: "#FFFFFF" },
      }).then((url) => {
        if (!cancelled) setQr(url);
      }),
    );
    return () => {
      cancelled = true;
    };
  }, [setup.data?.otpauthUri]);

  const verify = async (value: string) => {
    if (enable.isPending) return;
    setError(null);
    try {
      setDone(await enable.mutateAsync({ code: value }));
    } catch (err) {
      setError(err);
      setCode("");
      codeRef.current?.shake();
      codeRef.current?.focusFirst();
    }
  };

  const finish = async () => {
    if (!done) return;
    queryClient.removeQueries({ queryKey: [...authKeys.all, "mfa-setup"] });
    await queryClient.invalidateQueries({ queryKey: authKeys.me() });
    await setLanguage(done.user.preferredLanguage);
    navigate(homeFor(done.user.role, returnTo), { replace: true });
  };

  const step = done ? 2 : code.length > 0 || error ? 1 : 0;

  return (
    <AuthLayout>
      <div className="flex flex-col gap-6">
        <div className="flex flex-col gap-1.5">
          <AuthHeading text={done ? t("auth:enroll.recoveryTitle") : t("auth:enroll.title")} />
          <p className="text-sm text-muted">{done ? t("auth:enroll.recoveryText") : t("auth:enroll.subtitle")}</p>
        </div>

        <Stepper
          current={step}
          steps={[
            { label: t("auth:enroll.steps.scan") },
            { label: t("auth:enroll.steps.verify") },
            { label: t("auth:enroll.steps.save") },
          ]}
        />

        {done ? (
          <div className="flex flex-col gap-4">
            <RecoveryCodes codes={done.recoveryCodes} userName={done.user.userName} />
            <Checkbox
              label={t("auth:enroll.saved")}
              checked={saved}
              onChange={(event) => setSaved(event.target.checked)}
            />
            <Button size="lg" disabled={!saved} onClick={() => void finish()}>
              {t("auth:enroll.continue")}
            </Button>
          </div>
        ) : (
          <div className="flex flex-col gap-5">
            {setup.isError ? <FormError error={setup.error} /> : null}
            <section className="flex flex-col gap-3 sm:flex-row sm:items-start">
              <div className="flex size-[13.5rem] shrink-0 items-center justify-center rounded-[var(--radius-card)] border border-line bg-white p-2">
                {qr ? (
                  <img src={qr} alt={t("auth:enroll.qrAlt")} width={208} height={208} />
                ) : (
                  <Skeleton className="size-full" />
                )}
              </div>
              <div className="flex flex-col gap-2">
                <h2 className="text-sm font-semibold text-fg">{t("auth:enroll.scanTitle")}</h2>
                <p className="text-sm text-muted">{t("auth:enroll.scanText")}</p>
                <p className="text-xs text-muted">{t("auth:enroll.manualKey")}</p>
                <code className="rounded-md bg-sunken px-2 py-1 font-mono text-sm tracking-wide break-all text-fg select-all">
                  {setup.data ? groupKey(setup.data.sharedKey) : t("auth:enroll.loadingKey")}
                </code>
              </div>
            </section>

            <form
              className="flex flex-col gap-4"
              noValidate
              onSubmit={(event) => {
                event.preventDefault();
                if (code.length === 6) void verify(code);
              }}
            >
              <CodeInput
                ref={codeRef}
                label={t("auth:enroll.codeLabel")}
                value={code}
                onChange={setCode}
                onComplete={(value) => void verify(value)}
                error={error ? describeError(error).message : undefined}
                disabled={!setup.data || enable.isPending}
              />
              <Button type="submit" size="lg" loading={enable.isPending} disabled={code.length !== 6}>
                {t("auth:enroll.verify")}
              </Button>
            </form>
          </div>
        )}
      </div>
    </AuthLayout>
  );
}
