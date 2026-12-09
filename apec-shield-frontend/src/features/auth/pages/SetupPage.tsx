import { zodResolver } from "@hookform/resolvers/zod";
import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useForm, useWatch, type FieldError } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { Navigate, useNavigate } from "react-router";
import { z } from "zod";

import { Button } from "@/components/ui/Button";
import { Input, Select } from "@/components/ui/Input";
import { Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { applyFieldErrors } from "@/lib/errors";
import { currentLanguage, setLanguage } from "@/lib/i18n";
import type { Language } from "@/lib/preferences";

import { authApi, authKeys, useSetupStatus } from "../api";
import { AuthHeading } from "../components/AuthHeading";
import { AuthLayout } from "../components/AuthLayout";
import { FormError } from "../components/FormError";
import { PasswordInput } from "../components/PasswordInput";
import { PasswordStrength } from "../components/PasswordStrength";

const schema = z
  .object({
    bootstrapSecret: z.string().min(1).max(512),
    userName: z
      .string()
      .trim()
      .min(3, "USERNAME_FORMAT")
      .max(64, "USERNAME_FORMAT")
      .regex(/^[a-z0-9._-]+$/, "USERNAME_FORMAT"),
    fullName: z.string().trim().min(1).max(200),
    password: z.string().min(10, "MIN").max(128, "MAX"),
    confirm: z.string().min(1),
    preferredLanguage: z.enum(["en", "ru", "kk"]),
  })
  .refine((v) => v.password === v.confirm, { path: ["confirm"], message: "MISMATCH" });
type Values = z.infer<typeof schema>;

/** `/setup`: one-time creation of the administrator. Hidden once the backend reports setup is done. */
export function SetupPage() {
  const { t } = useTranslation(["auth", "errors", "common"]);
  const status = useSetupStatus();
  const navigate = useNavigate();
  const toast = useToast();
  const queryClient = useQueryClient();
  const [formError, setFormError] = useState<unknown>(null);

  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      bootstrapSecret: "",
      userName: "",
      fullName: "",
      password: "",
      confirm: "",
      preferredLanguage: currentLanguage(),
    },
  });
  const [password, userName, fullName] = useWatch({ control, name: ["password", "userName", "fullName"] });

  if (status.isPending) {
    return (
      <AuthLayout>
        <Skeleton className="h-64 w-full" />
      </AuthLayout>
    );
  }
  if (!status.data?.setupRequired) return <Navigate to="/login" replace />;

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
      case "USERNAME_FORMAT":
        return t("errors:codes.USERNAME_FORMAT");
      default:
        return t("errors:field.REQUIRED");
    }
  };

  const onSubmit = handleSubmit(async ({ confirm: _confirm, ...values }) => {
    setFormError(null);
    try {
      await authApi.setupAdmin(values);
      await setLanguage(values.preferredLanguage as Language);
      await queryClient.invalidateQueries({ queryKey: authKeys.setupStatus() });
      toast.show({ title: t("auth:setup.done"), tone: "success" });
      navigate("/login", { replace: true });
    } catch (error) {
      if (
        !applyFieldErrors(error, setError, ["bootstrapSecret", "userName", "fullName", "password", "preferredLanguage"])
      )
        setFormError(error);
    }
  });

  return (
    <AuthLayout>
      <div className="flex flex-col gap-6">
        <div className="flex flex-col gap-1.5">
          <AuthHeading text={t("auth:setup.title")} />
          <p className="text-sm text-muted">{t("auth:setup.subtitle")}</p>
        </div>
        <form className="flex flex-col gap-4" noValidate onSubmit={(e) => void onSubmit(e)}>
          <FormError error={formError} />
          <PasswordInput
            label={t("auth:setup.secret")}
            hint={t("auth:setup.secretHint")}
            autoComplete="off"
            required
            error={message(errors.bootstrapSecret)}
            {...register("bootstrapSecret")}
          />
          <Input
            label={t("auth:setup.userName")}
            hint={t("auth:setup.userNameHint")}
            autoComplete="username"
            autoCapitalize="none"
            spellCheck={false}
            required
            error={message(errors.userName)}
            {...register("userName")}
          />
          <Input
            label={t("auth:setup.fullName")}
            autoComplete="name"
            required
            error={message(errors.fullName)}
            {...register("fullName")}
          />
          <Select
            label={t("auth:setup.language")}
            options={[
              { value: "kk", label: t("common:language.kk") },
              { value: "ru", label: t("common:language.ru") },
              { value: "en", label: t("common:language.en") },
            ]}
            {...register("preferredLanguage")}
          />
          <PasswordInput
            label={t("auth:setup.password")}
            autoComplete="new-password"
            required
            error={message(errors.password)}
            {...register("password")}
          />
          <PasswordStrength password={password} userName={userName} fullName={fullName} />
          <PasswordInput
            label={t("auth:changePassword.confirm")}
            autoComplete="new-password"
            required
            error={message(errors.confirm)}
            {...register("confirm")}
          />
          <Button type="submit" size="lg" loading={isSubmitting}>
            {t("auth:setup.submit")}
          </Button>
        </form>
      </div>
    </AuthLayout>
  );
}
