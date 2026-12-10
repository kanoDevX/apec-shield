import { zodResolver } from "@hookform/resolvers/zod";
import { useState } from "react";
import { useForm, useWatch, type FieldError } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { z } from "zod";
import { PurposeNote } from "@/components/layout/LegalFooter";

import { Button } from "@/components/ui/Button";
import { Checkbox } from "@/components/ui/Choice";
import { Modal } from "@/components/ui/Dialog";
import { Input, Select } from "@/components/ui/Input";
import { FormError } from "@/features/auth/components/FormError";
import { applyFieldErrors } from "@/lib/errors";
import type { Language } from "@/lib/preferences";

import { adminApi, type AdminUser, type CreatedUserResponse, type StaffRole, useGroups } from "../api";
import { USERNAME_PATTERN } from "../shared";

const schema = z.object({
  role: z.enum(["Teacher", "Student"]),
  fullName: z.string().trim().min(1, "REQUIRED").max(200, "TOO_LONG"),
  userName: z.string().trim().regex(USERNAME_PATTERN, "USERNAME_FORMAT"),
  preferredLanguage: z.enum(["en", "ru", "kk"]),
  groupId: z.string(),
  isMinor: z.boolean(),
});
type Values = z.infer<typeof schema>;

type Props = {
  open: boolean;
  onClose: () => void;
  /** Create mode: the account type preselected from the current tab. */
  defaultRole: StaffRole;
  /** Edit mode when given. */
  user?: AdminUser | null;
  onCreated: (result: CreatedUserResponse) => void;
  onSaved: () => void;
};

/** Create or edit a teacher/student. There is deliberately no way to pick Admin (spec §3). */
export function UserFormDialog({ open, onClose, defaultRole, user, onCreated, onSaved }: Props) {
  return open ? (
    <UserForm onClose={onClose} defaultRole={defaultRole} user={user ?? null} onCreated={onCreated} onSaved={onSaved} />
  ) : null;
}

function UserForm({
  onClose,
  defaultRole,
  user,
  onCreated,
  onSaved,
}: Omit<Props, "open" | "user"> & { user: AdminUser | null }) {
  const { t } = useTranslation(["admin", "errors", "common"]);
  const groups = useGroups();
  const editing = !!user;
  const [formError, setFormError] = useState<unknown>(null);
  const [userNameState, setUserNameState] = useState<"idle" | "taken" | "free">("idle");
  const [userNameTouched, setUserNameTouched] = useState(editing);

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    getValues,
    control,
    formState: { errors, isSubmitting },
  } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      role: (user?.role === "Teacher" || user?.role === "Student" ? user.role : defaultRole) as StaffRole,
      fullName: user?.fullName ?? "",
      userName: user?.userName ?? "",
      preferredLanguage: user?.preferredLanguage ?? "kk",
      groupId: user?.groupId ?? "",
      isMinor: user?.isMinor ?? false,
    },
  });
  const role = useWatch({ control, name: "role" });

  const message = (error: FieldError | undefined): string | undefined => {
    if (!error) return undefined;
    if (error.type === "server" && error.message) return error.message;
    if (error.message === "USERNAME_FORMAT") return t("errors:codes.USERNAME_FORMAT");
    if (error.message === "TOO_LONG") return t("errors:field.TOO_LONG", { max: 200 });
    return t("errors:field.REQUIRED");
  };

  /** Suggests a login from the full name until the admin edits the login themself. */
  const suggest = async () => {
    const fullName = getValues("fullName").trim();
    if (editing || userNameTouched || !fullName) return;
    try {
      const { userName } = await adminApi.suggestUserName(fullName);
      setValue("userName", userName, { shouldValidate: true });
      setUserNameState("free");
    } catch {
      /* the admin can still type a login */
    }
  };

  /** Uniqueness hint on blur; the server still enforces it on submit (DUPLICATE_USER_NAME). */
  const checkUserName = async () => {
    const userName = getValues("userName").trim();
    if (editing || !USERNAME_PATTERN.test(userName)) return setUserNameState("idle");
    try {
      const page = await adminApi.users({ search: userName, page: 1, pageSize: 20 });
      setUserNameState(page.items.some((u) => u.userName === userName) ? "taken" : "free");
    } catch {
      setUserNameState("idle");
    }
  };

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null);
    const groupId = values.role === "Student" && values.groupId ? values.groupId : null;
    try {
      if (user) {
        await adminApi.updateUser(user.id, {
          fullName: values.fullName.trim(),
          preferredLanguage: values.preferredLanguage as Language,
          groupId,
          isMinor: user.role === "Student" ? values.isMinor : null,
        });
        onSaved();
      } else {
        const result = await adminApi.createUser({
          role: values.role,
          fullName: values.fullName.trim(),
          userName: values.userName.trim(),
          preferredLanguage: values.preferredLanguage as Language,
          groupId,
          isMinor: values.role === "Student" && values.isMinor,
        });
        onCreated(result);
      }
    } catch (error) {
      if (!applyFieldErrors(error, setError, ["fullName", "userName", "preferredLanguage", "groupId", "isMinor"]))
        setFormError(error);
    }
  });

  const isStudent = role === "Student";
  const userNameHint = userNameState === "free" ? t("admin:form.userNameFree") : t("admin:form.userNameHint");

  return (
    <Modal
      open
      onClose={onClose}
      dismissible={!isSubmitting}
      title={user ? t("admin:form.editTitle", { name: user.fullName }) : t("admin:form.createTitle")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            {t("common:actions.cancel")}
          </Button>
          <Button type="submit" form="user-form" loading={isSubmitting}>
            {user ? t("admin:form.save") : t("admin:form.create")}
          </Button>
        </>
      }
    >
      <form id="user-form" className="flex flex-col gap-4" noValidate onSubmit={(e) => void onSubmit(e)}>
        <FormError error={formError} />
        <PurposeNote />
        {!editing ? (
          <Select
            label={t("admin:form.role")}
            required
            options={[
              { value: "Teacher", label: t("admin:form.roleTeacher") },
              { value: "Student", label: t("admin:form.roleStudent") },
            ]}
            {...register("role")}
          />
        ) : null}
        <Input
          label={t("admin:form.fullName")}
          hint={t("admin:form.fullNameHint")}
          autoComplete="off"
          required
          error={message(errors.fullName)}
          {...register("fullName", { onBlur: () => void suggest() })}
        />
        <Input
          label={t("admin:form.userName")}
          hint={userNameHint}
          autoComplete="off"
          autoCapitalize="none"
          spellCheck={false}
          required
          readOnly={editing}
          className="font-mono"
          error={userNameState === "taken" ? t("admin:form.userNameTaken") : message(errors.userName)}
          {...register("userName", {
            onChange: () => {
              setUserNameTouched(true);
              setUserNameState("idle");
            },
            onBlur: () => void checkUserName(),
          })}
        />
        {isStudent ? (
          <Select
            label={t("admin:form.group")}
            options={[
              { value: "", label: t("admin:form.noGroup") },
              ...(groups.data ?? []).filter((g) => !g.isArchived).map((g) => ({ value: g.id, label: g.name })),
            ]}
            error={message(errors.groupId)}
            {...register("groupId")}
          />
        ) : null}
        <Select
          label={t("admin:form.language")}
          required
          options={[
            { value: "kk", label: t("common:language.kk") },
            { value: "ru", label: t("common:language.ru") },
            { value: "en", label: t("common:language.en") },
          ]}
          {...register("preferredLanguage")}
        />
        {isStudent ? (
          <Checkbox
            label={t("admin:form.isMinor")}
            description={t("admin:form.isMinorHint")}
            {...register("isMinor")}
          />
        ) : null}
      </form>
    </Modal>
  );
}
