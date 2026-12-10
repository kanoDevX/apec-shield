import { zodResolver } from "@hookform/resolvers/zod";
import { useState } from "react";
import { useForm, type FieldError } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useSearchParams } from "react-router";
import { z } from "zod";

import { Button } from "@/components/ui/Button";
import { Input } from "@/components/ui/Input";
import { isApiError } from "@/lib/api";
import { applyFieldErrors } from "@/lib/errors";
import { setLanguage } from "@/lib/i18n";
import { useCooldown } from "@/lib/useCooldown";

import { useLogin, useSetupStatus } from "../api";
import { AuthHeading } from "../components/AuthHeading";
import { AuthLayout } from "../components/AuthLayout";
import { FormError } from "../components/FormError";
import { PasswordInput } from "../components/PasswordInput";
import { homeFor, nextStepFor, withReturnTo } from "../routing";

const schema = z.object({
  userName: z.string().trim().min(1).max(64),
  password: z.string().min(1).max(128),
});
type Values = z.infer<typeof schema>;

export function LoginPage() {
  const { t } = useTranslation(["auth", "errors"]);
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const returnTo = params.get("returnTo");
  const login = useLogin();
  const setup = useSetupStatus();
  const cooldown = useCooldown();
  const [formError, setFormError] = useState<unknown>(null);

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    formState: { errors },
  } = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { userName: "", password: "" } });

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null);
    try {
      const result = await login.mutateAsync(values);
      const step = nextStepFor(result.status);
      if (step) {
        navigate(withReturnTo(step, returnTo), { replace: true });
        return;
      }
      if (result.user) {
        await setLanguage(result.user.preferredLanguage);
        navigate(homeFor(result.user.role, returnTo), { replace: true });
      }
    } catch (error) {
      setValue("password", ""); // never keep a rejected password in the field
      if (isApiError(error) && error.status === 429) cooldown.start(error.retryAfter ?? 60);
      // A minor without a guardian consent on file gets an explanation page, not an error line (ТЗ 12 §3).
      if (isApiError(error) && error.code === "GUARDIAN_CONSENT_REQUIRED") {
        navigate("/guardian-consent");
        return;
      }
      if (!applyFieldErrors(error, setError, ["userName", "password"])) setFormError(error);
    }
  });

  const fieldText = (error: FieldError | undefined) =>
    error ? (error.type === "server" && error.message ? error.message : t("errors:field.REQUIRED")) : undefined;

  const limited = cooldown.remaining > 0;

  return (
    <AuthLayout>
      <div className="flex flex-col gap-6">
        <div className="flex flex-col gap-1.5">
          <AuthHeading text={t("auth:login.title")} intro />
          <p className="text-sm text-muted">{t("auth:login.subtitle")}</p>
        </div>

        <form className="flex flex-col gap-4" noValidate onSubmit={(e) => void onSubmit(e)}>
          {limited ? (
            <FormError message={t("errors:codes.LOGIN_RATE_LIMITED", { seconds: cooldown.remaining })} />
          ) : (
            <FormError error={formError} />
          )}
          <Input
            label={t("auth:login.userName")}
            autoComplete="username"
            autoCapitalize="none"
            spellCheck={false}
            required
            error={fieldText(errors.userName)}
            {...register("userName")}
          />
          <PasswordInput
            label={t("auth:login.password")}
            autoComplete="current-password"
            required
            error={fieldText(errors.password)}
            {...register("password")}
          />
          <Button type="submit" size="lg" loading={login.isPending} disabled={limited}>
            {t("auth:login.submit")}
          </Button>
        </form>

        {setup.data?.setupRequired ? (
          <p className="text-center text-sm text-muted">
            {t("auth:login.firstRun")}{" "}
            <Link to="/setup" className="font-medium text-primary underline-offset-4 hover:underline">
              {t("auth:login.setupLink")}
            </Link>
          </p>
        ) : null}
      </div>
    </AuthLayout>
  );
}
