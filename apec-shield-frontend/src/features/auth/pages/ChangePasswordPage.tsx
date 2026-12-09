import { zodResolver } from "@hookform/resolvers/zod";
import { useState } from "react";
import { useForm, useWatch, type FieldError } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { useNavigate, useSearchParams } from "react-router";
import { z } from "zod";

import { Button } from "@/components/ui/Button";
import { useToast } from "@/components/ui/Toast";
import { applyFieldErrors } from "@/lib/errors";
import { setLanguage } from "@/lib/i18n";

import { useChangePassword, useMe } from "../api";
import { AuthHeading } from "../components/AuthHeading";
import { AuthLayout } from "../components/AuthLayout";
import { FormError } from "../components/FormError";
import { PasswordInput } from "../components/PasswordInput";
import { PasswordStrength } from "../components/PasswordStrength";
import { homeFor, nextStepFor, withReturnTo } from "../routing";

const schema = z
  .object({
    currentPassword: z.string().min(1).max(128),
    newPassword: z.string().min(10, "MIN").max(128, "MAX"),
    confirm: z.string().min(1),
  })
  .refine((v) => v.newPassword === v.confirm, { path: ["confirm"], message: "MISMATCH" })
  .refine((v) => v.newPassword !== v.currentPassword, { path: ["newPassword"], message: "PASSWORD_UNCHANGED" });
type Values = z.infer<typeof schema>;

export function ChangePasswordPage() {
  const { t } = useTranslation(["auth", "errors"]);
  const navigate = useNavigate();
  const toast = useToast();
  const [params] = useSearchParams();
  const returnTo = params.get("returnTo");
  const me = useMe();
  const change = useChangePassword();
  const [formError, setFormError] = useState<unknown>(null);

  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors },
  } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { currentPassword: "", newPassword: "", confirm: "" },
  });
  const [newPassword, currentPassword] = useWatch({ control, name: ["newPassword", "currentPassword"] });

  const message = (error: FieldError | undefined): string | undefined => {
    if (!error) return undefined;
    if (error.type === "server" && error.message) return error.message;
    switch (error.message) {
      case "MIN":
        return t("errors:field.MIN", { min: 10 });
      case "MAX":
        return t("errors:field.MAX", { max: 128 });
      case "MISMATCH":
        return t("errors:field.MISMATCH");
      case "PASSWORD_UNCHANGED":
        return t("errors:codes.PASSWORD_UNCHANGED");
      default:
        return t("errors:field.REQUIRED");
    }
  };

  const onSubmit = handleSubmit(async ({ currentPassword: current, newPassword: next }) => {
    setFormError(null);
    try {
      const result = await change.mutateAsync({ currentPassword: current, newPassword: next });
      toast.show({ title: t("auth:changePassword.success"), tone: "success" });
      const step = nextStepFor(result.status);
      if (step) navigate(withReturnTo(step, returnTo), { replace: true });
      else if (result.user) {
        await setLanguage(result.user.preferredLanguage);
        navigate(homeFor(result.user.role, returnTo), { replace: true });
      }
    } catch (error) {
      if (!applyFieldErrors(error, setError, ["currentPassword", "newPassword"])) setFormError(error);
    }
  });

  const user = me.data?.user;
  const forced = me.data?.scope === "PasswordChange";

  return (
    <AuthLayout>
      <div className="flex flex-col gap-6">
        <div className="flex flex-col gap-1.5">
          <AuthHeading text={t("auth:changePassword.title")} />
          <p className="text-sm text-muted">
            {forced ? t("auth:changePassword.forced") : t("auth:changePassword.subtitle")}
          </p>
        </div>

        <form className="flex flex-col gap-4" noValidate onSubmit={(e) => void onSubmit(e)}>
          <FormError error={formError} />
          {/* Hidden username helps password managers save the new password for the right account. */}
          {user ? (
            <input type="text" name="username" autoComplete="username" value={user.userName} readOnly hidden />
          ) : null}
          <PasswordInput
            label={t("auth:changePassword.current")}
            autoComplete="current-password"
            required
            error={message(errors.currentPassword)}
            {...register("currentPassword")}
          />
          <PasswordInput
            label={t("auth:changePassword.new")}
            autoComplete="new-password"
            required
            error={message(errors.newPassword)}
            {...register("newPassword")}
          />
          <PasswordStrength
            password={newPassword}
            userName={user?.userName}
            fullName={user?.fullName}
            current={currentPassword}
          />
          <PasswordInput
            label={t("auth:changePassword.confirm")}
            autoComplete="new-password"
            required
            error={message(errors.confirm)}
            {...register("confirm")}
          />
          <Button type="submit" size="lg" loading={change.isPending}>
            {t("auth:changePassword.submit")}
          </Button>
        </form>
      </div>
    </AuthLayout>
  );
}
