import "./locales";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Crown, UserPlus, UserX } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";

import { Button } from "@/components/ui/Button";
import { Combobox, type ComboOption } from "@/components/ui/Combobox";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { IconButton } from "@/components/ui/IconButton";
import { Select } from "@/components/ui/Input";
import { Card, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { useCurrentUser } from "@/features/auth/guards";
import type { Module } from "@/features/teacher/api";
import { describeError } from "@/lib/errors";

import { type Collaborator, COLLABORATOR_ROLES, type ModuleRole, recordKeys, recordsApi } from "./api";

/**
 * Module settings → "Teachers" (ТЗ 11 §6): the owner and collaborators. Only the owner sees add / change role /
 * remove; the server enforces the same rule.
 */
export function CollaboratorsCard({ module }: { module: Module }) {
  const { t } = useTranslation(["records", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const me = useCurrentUser();
  const owner = module.myRole === "Owner";
  const list = useQuery({
    queryKey: recordKeys.collaborators(module.id),
    queryFn: () => recordsApi.collaborators(module.id),
  });
  const [adding, setAdding] = useState(false);
  const [removing, setRemoving] = useState<Collaborator | null>(null);
  const refresh = () => void queryClient.invalidateQueries({ queryKey: recordKeys.collaborators(module.id) });
  const fail = (e: unknown) => toast.show({ title: describeError(e).message, tone: "danger" });

  const changeRole = useMutation({
    mutationFn: ({ teacherId, role }: { teacherId: string; role: ModuleRole }) =>
      recordsApi.changeRole(module.id, teacherId, role),
    onSuccess: () => {
      refresh();
      toast.show({ title: t("records:teachers.roleChanged"), tone: "success" });
    },
    onError: fail,
  });

  const rows = list.data ?? [];
  return (
    <Card
      title={t("records:teachers.title")}
      description={t("records:teachers.description")}
      actions={
        owner ? (
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<UserPlus className="size-4" aria-hidden="true" />}
            onClick={() => setAdding(true)}
          >
            {t("records:teachers.add")}
          </Button>
        ) : null
      }
    >
      {list.isPending ? (
        <Skeleton className="h-24" />
      ) : (
        <ul className="flex flex-col divide-y divide-line" aria-label={t("records:teachers.title")}>
          {rows.map((c) => (
            <li key={c.teacherId} className="flex flex-wrap items-center gap-3 py-3">
              <span className="mr-auto min-w-0">
                <span className="flex items-center gap-1.5 font-medium text-fg">
                  {c.role === "Owner" ? <Crown className="size-4 text-warning" aria-hidden="true" /> : null}
                  {c.fullName}
                  {c.teacherId === me.user.id ? (
                    <span className="text-xs font-normal text-muted">({t("records:teachers.you")})</span>
                  ) : null}
                </span>
                <span className="text-xs text-muted">{c.userName}</span>
              </span>
              {owner && c.role !== "Owner" ? (
                <>
                  <div className="w-36">
                    <Select
                      label={t("records:teachers.roleFor", { name: c.fullName })}
                      hideLabel
                      value={c.role}
                      disabled={changeRole.isPending}
                      onChange={(e) =>
                        changeRole.mutate({ teacherId: c.teacherId, role: e.target.value as ModuleRole })
                      }
                      options={COLLABORATOR_ROLES.map((r) => ({ value: r, label: t(`records:roles.${r}`) }))}
                    />
                  </div>
                  <IconButton
                    label={t("records:teachers.removeName", { name: c.fullName })}
                    icon={<UserX />}
                    onClick={() => setRemoving(c)}
                  />
                </>
              ) : (
                <span className="text-sm text-muted">{t(`records:roles.${c.role}`)}</span>
              )}
            </li>
          ))}
        </ul>
      )}
      <dl className="mt-4 grid gap-1 text-xs text-muted sm:grid-cols-3">
        {COLLABORATOR_ROLES.map((r) => (
          <div key={r}>
            <dt className="font-medium text-fg">{t(`records:roles.${r}`)}</dt>
            <dd>{t(`records:roleText.${r}`)}</dd>
          </div>
        ))}
      </dl>
      {adding ? (
        <AddTeacherDialog
          moduleId={module.id}
          existing={rows.map((r) => r.teacherId)}
          onClose={() => setAdding(false)}
          onAdded={refresh}
        />
      ) : null}
      <ConfirmDialog
        open={!!removing}
        onClose={() => setRemoving(null)}
        title={t("records:teachers.removeTitle")}
        message={t("records:teachers.removeText", { name: removing?.fullName ?? "" })}
        confirmLabel={t("records:teachers.remove")}
        onConfirm={async () => {
          if (!removing) return;
          try {
            await recordsApi.removeCollaborator(module.id, removing.teacherId);
            refresh();
            toast.show({ title: t("records:teachers.removed"), tone: "success" });
          } catch (e) {
            fail(e);
          }
          setRemoving(null);
        }}
      />
    </Card>
  );
}

function AddTeacherDialog({
  moduleId,
  existing,
  onClose,
  onAdded,
}: {
  moduleId: string;
  existing: readonly string[];
  onClose: () => void;
  onAdded: () => void;
}) {
  const { t } = useTranslation(["records", "common"]);
  const toast = useToast();
  const [teacher, setTeacher] = useState<ComboOption | null>(null);
  const [role, setRole] = useState<ModuleRole>("Editor");
  const search = async (query: string): Promise<ComboOption[]> =>
    (await recordsApi.teachers(query.trim()))
      .filter((x) => !existing.includes(x.id))
      .map((x) => ({ value: x.id, label: x.fullName, description: x.userName }));
  const add = useMutation({
    mutationFn: () => recordsApi.addCollaborator(moduleId, teacher?.value ?? "", role),
    onSuccess: () => {
      onAdded();
      toast.show({ title: t("records:teachers.added"), tone: "success" });
      onClose();
    },
    onError: (e) => toast.show({ title: describeError(e).message, tone: "danger" }),
  });

  return (
    <Modal
      open
      onClose={onClose}
      title={t("records:teachers.addTitle")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t("common:actions.cancel")}
          </Button>
          <Button loading={add.isPending} disabled={!teacher} onClick={() => add.mutate()}>
            {t("records:teachers.add")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <Combobox
          label={t("records:teachers.teacher")}
          search={search}
          minChars={0}
          value={teacher}
          onChange={setTeacher}
          placeholder={t("records:teachers.searchPlaceholder")}
        />
        <Select
          label={t("records:teachers.role")}
          value={role}
          onChange={(e) => setRole(e.target.value as ModuleRole)}
          options={COLLABORATOR_ROLES.map((r) => ({ value: r, label: t(`records:roles.${r}`) }))}
        />
        <p className="text-sm text-muted">{t(`records:roleText.${role}`)}</p>
      </div>
    </Modal>
  );
}
