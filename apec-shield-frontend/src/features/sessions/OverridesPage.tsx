import "./locales";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { CalendarClock, Pencil, Plus, Trash2, UserCog, Users } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { useParams } from "react-router";

import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { RadioGroup } from "@/components/ui/Choice";
import { Combobox, type ComboOption } from "@/components/ui/Combobox";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { DateTimePicker } from "@/components/ui/DateTimePicker";
import { PageHeader } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { Input } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { Table } from "@/components/ui/Table";
import { useToast } from "@/components/ui/Toast";
import { useFormatDateTime } from "@/features/shared/hooks";
import { type Test, teacherApi, useTest } from "@/features/teacher/api";
import { isApiError } from "@/lib/api";
import { describeError, fieldErrorMessage } from "@/lib/errors";

import { TimeAdjustmentBadge } from "./TimeAdjustmentBadge";
import {
  effectiveMinutes,
  MAX_EXTRA_ATTEMPTS,
  type SaveOverride,
  sessionKeys,
  sessionsApi,
  type StudentTerms,
  type TestOverride,
  useTerms,
} from "./api";

/** `/teacher/tests/:testId/overrides` (ТЗ 10 §4): per-student / per-group exceptions and what each student gets. */
export function OverridesPage() {
  const { testId = "" } = useParams();
  const { t } = useTranslation(["sessions", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const test = useTest(testId);
  const overrides = useQuery({ queryKey: sessionKeys.overrides(testId), queryFn: () => sessionsApi.overrides(testId) });
  const terms = useTerms(testId);
  const { dateTime } = useFormatDateTime();
  const [editing, setEditing] = useState<TestOverride | "new" | null>(null);
  const [removing, setRemoving] = useState<TestOverride | null>(null);

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: sessionKeys.overrides(testId) });
    void queryClient.invalidateQueries({ queryKey: sessionKeys.terms(testId) });
  };

  if (overrides.isError) {
    return <ErrorState message={describeError(overrides.error).message} onRetry={() => void overrides.refetch()} />;
  }

  const remove = async (o: TestOverride) => {
    try {
      await sessionsApi.deleteOverride(testId, o.id);
      refresh();
      toast.show({ title: t("sessions:overrides.removed"), tone: "success" });
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setRemoving(null);
    }
  };

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        breadcrumbs={[
          { label: test.data?.title ?? "…", to: `/teacher/tests/${testId}/edit` },
          { label: t("sessions:overrides.title") },
        ]}
        title={t("sessions:overrides.title")}
        description={t("sessions:overrides.description")}
        actions={
          <Button
            leftIcon={<Plus className="size-4" aria-hidden="true" />}
            onClick={() => setEditing("new")}
            disabled={!test.data}
          >
            {t("sessions:overrides.add")}
          </Button>
        }
      />

      <Table<TestOverride>
        caption={t("sessions:overrides.listCaption")}
        rows={overrides.data ?? []}
        loading={overrides.isPending}
        getRowId={(o) => o.id}
        empty={
          <EmptyState
            icon={UserCog}
            title={t("sessions:overrides.empty")}
            description={t("sessions:overrides.emptyText")}
          />
        }
        columns={[
          {
            key: "who",
            header: t("sessions:overrides.who"),
            cell: (o) => (
              <span className="inline-flex items-center gap-2 font-medium">
                {o.groupId ? <Users className="size-4 text-primary" aria-hidden="true" /> : null}
                {o.studentName ?? o.groupName ?? "—"}
              </span>
            ),
          },
          {
            key: "window",
            header: t("sessions:overrides.window"),
            cell: (o) =>
              o.availableFrom || o.availableUntil ? (
                <span className="text-sm">
                  {o.availableFrom ? dateTime(o.availableFrom) : "…"} –{" "}
                  {o.availableUntil ? dateTime(o.availableUntil) : "…"}
                </span>
              ) : (
                <span className="text-muted">—</span>
              ),
          },
          {
            key: "duration",
            header: t("sessions:overrides.duration"),
            align: "right",
            cell: (o) => (o.durationMinutes ? t("sessions:minutesShort", { count: o.durationMinutes }) : "—"),
          },
          {
            key: "attempts",
            header: t("sessions:overrides.extraAttempts"),
            align: "right",
            cell: (o) => (o.extraAttempts ? `+${o.extraAttempts}` : "—"),
          },
          {
            key: "reason",
            header: t("sessions:overrides.reason"),
            cell: (o) => <span className="line-clamp-2 text-sm">{o.reason}</span>,
          },
          {
            key: "actions",
            header: <span className="sr-only">{t("common:actions.edit")}</span>,
            align: "right",
            cell: (o) => (
              <span className="inline-flex gap-1">
                <IconButton
                  size="sm"
                  label={t("sessions:overrides.edit")}
                  icon={<Pencil className="size-4" aria-hidden="true" />}
                  onClick={() => setEditing(o)}
                />
                <IconButton
                  size="sm"
                  variant="danger"
                  label={t("sessions:overrides.remove")}
                  icon={<Trash2 className="size-4" aria-hidden="true" />}
                  onClick={() => setRemoving(o)}
                />
              </span>
            ),
          },
        ]}
      />

      <section aria-labelledby="terms-title" className="flex flex-col gap-3">
        <h2 id="terms-title" className="text-lg font-semibold text-fg">
          {t("sessions:terms.title")}
        </h2>
        {terms.isPending ? (
          <Skeleton className="h-40" />
        ) : (
          <Table<StudentTerms>
            caption={t("sessions:terms.caption")}
            rows={terms.data ?? []}
            getRowId={(r) => r.studentId}
            dense
            columns={[
              {
                key: "name",
                header: t("sessions:terms.student"),
                cell: (r) => (
                  <span className="flex flex-col">
                    <span className="font-medium">{r.fullName}</span>
                    <span className="text-xs text-muted">{r.groupName ?? r.userName}</span>
                  </span>
                ),
              },
              {
                key: "window",
                header: t("sessions:overrides.window"),
                hideBelow: "md",
                cell: (r) => (
                  <span className="text-sm">
                    {dateTime(r.availableFrom)} – {dateTime(r.availableUntil)}
                  </span>
                ),
              },
              {
                key: "time",
                header: t("sessions:terms.time"),
                align: "right",
                cell: (r) => (
                  <span className="inline-flex items-center gap-2">
                    <TimeAdjustmentBadge multiplier={r.timeMultiplier} extraMinutes={r.accommodationMinutes} />
                    <span className="tabular-nums">
                      {t("sessions:minutesShort", {
                        count: effectiveMinutes(r.durationMinutes, r.timeMultiplier, r.accommodationMinutes),
                      })}
                    </span>
                  </span>
                ),
              },
              { key: "attempts", header: t("sessions:terms.attempts"), align: "right", cell: (r) => r.maxAttempts },
              {
                key: "override",
                header: t("sessions:terms.override"),
                cell: (r) =>
                  r.hasOverride ? (
                    <Badge tone="info" icon={CalendarClock}>
                      {t("sessions:terms.hasOverride")}
                    </Badge>
                  ) : null,
              },
            ]}
          />
        )}
      </section>

      {editing && test.data ? (
        <OverrideDialog
          test={test.data}
          initial={editing === "new" ? null : editing}
          terms={terms.data ?? []}
          onClose={() => setEditing(null)}
          onSaved={() => {
            setEditing(null);
            refresh();
            toast.show({ title: t("sessions:overrides.saved"), tone: "success" });
          }}
        />
      ) : null}
      <ConfirmDialog
        open={!!removing}
        onClose={() => setRemoving(null)}
        onConfirm={() => (removing ? remove(removing) : undefined)}
        tone="danger"
        title={t("sessions:overrides.removeTitle")}
        message={t("sessions:overrides.removeText", { name: removing?.studentName ?? removing?.groupName ?? "" })}
        confirmLabel={t("sessions:overrides.remove")}
      />
    </div>
  );
}

function OverrideDialog({
  test,
  initial,
  terms,
  onClose,
  onSaved,
}: {
  test: Test;
  initial: TestOverride | null;
  terms: StudentTerms[];
  onClose: () => void;
  onSaved: () => void;
}) {
  const { t } = useTranslation(["sessions", "common"]);
  const { timeZone } = useFormatDateTime();
  const [target, setTarget] = useState<"student" | "group">(initial?.groupId ? "group" : "student");
  const [student, setStudent] = useState<ComboOption | null>(
    initial?.studentId ? { value: initial.studentId, label: initial.studentName ?? "" } : null,
  );
  const [group, setGroup] = useState<ComboOption | null>(
    initial?.groupId ? { value: initial.groupId, label: initial.groupName ?? "" } : null,
  );
  const [from, setFrom] = useState<string | null>(initial?.availableFrom ?? null);
  const [until, setUntil] = useState<string | null>(initial?.availableUntil ?? null);
  const [duration, setDuration] = useState<number | null>(initial?.durationMinutes ?? null);
  const [attempts, setAttempts] = useState<number | null>(initial?.extraAttempts ?? null);
  const [reason, setReason] = useState(initial?.reason ?? "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});

  const chosen = target === "student" ? student : group;
  const empty = !from && !until && duration === null && attempts === null;
  const valid =
    !!chosen && reason.trim().length > 0 && !empty && (!from || !until || Date.parse(until) > Date.parse(from));

  const studentTerms = target === "student" && student ? terms.find((x) => x.studentId === student.value) : undefined;
  const base = duration ?? test.durationMinutes;
  const multiplier = studentTerms?.timeMultiplier ?? 1;
  const extra = studentTerms?.accommodationMinutes ?? 0;

  const save = async () => {
    if (!valid || !chosen) return;
    setBusy(true);
    setError(null);
    setFieldErrors({});
    const body: SaveOverride = {
      reason: reason.trim(),
      studentId: target === "student" ? chosen.value : null,
      groupId: target === "group" ? chosen.value : null,
      availableFrom: from,
      availableUntil: until,
      durationMinutes: duration,
      extraAttempts: attempts,
    };
    try {
      if (initial) await sessionsApi.updateOverride(test.id, initial.id, body);
      else await sessionsApi.createOverride(test.id, body);
      onSaved();
    } catch (e) {
      if (isApiError(e) && e.fieldErrors.length) {
        setFieldErrors(Object.fromEntries(e.fieldErrors.map((f) => [f.field.toLowerCase(), fieldErrorMessage(f)])));
      }
      setError(describeError(e).message);
      setBusy(false);
    }
  };

  const searchStudents = async (q: string) => {
    const needle = q.trim().toLowerCase();
    return terms
      .filter((x) => x.fullName.toLowerCase().includes(needle) || x.userName.toLowerCase().includes(needle))
      .slice(0, 20)
      .map((x) => ({ value: x.studentId, label: x.fullName, description: x.groupName ?? x.userName }));
  };
  const searchGroups = async (q: string, signal: AbortSignal) => {
    const needle = q.trim().toLowerCase();
    const groups = await teacherApi.groups(signal);
    return groups
      .filter((g) => g.name.toLowerCase().includes(needle))
      .slice(0, 20)
      .map((g) => ({ value: g.id, label: g.name, description: String(g.admissionYear) }));
  };

  return (
    <Modal
      open
      onClose={onClose}
      size="lg"
      dismissible={!busy}
      title={initial ? t("sessions:overrides.editTitle") : t("sessions:overrides.addTitle")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button onClick={() => void save()} loading={busy} disabled={!valid}>
            {t("common:actions.save")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {!initial ? (
          <RadioGroup<"student" | "group">
            legend={t("sessions:overrides.for")}
            name="override-target"
            orientation="horizontal"
            value={target}
            onChange={setTarget}
            options={[
              { value: "student", label: t("sessions:overrides.student") },
              { value: "group", label: t("sessions:overrides.group") },
            ]}
          />
        ) : null}
        {target === "student" ? (
          <Combobox
            label={t("sessions:overrides.student")}
            value={student}
            onChange={setStudent}
            search={searchStudents}
            minChars={0}
            required
            disabled={!!initial}
            error={fieldErrors.studentid}
          />
        ) : (
          <Combobox
            label={t("sessions:overrides.group")}
            value={group}
            onChange={setGroup}
            search={searchGroups}
            minChars={0}
            required
            disabled={!!initial}
            error={fieldErrors.groupid}
          />
        )}
        <div className="grid gap-4 sm:grid-cols-2">
          <DateTimePicker label={t("sessions:overrides.from")} value={from} onChange={setFrom} timeZone={timeZone} />
          <DateTimePicker
            label={t("sessions:overrides.until")}
            value={until}
            onChange={setUntil}
            timeZone={timeZone}
            {...(from ? { minUtc: from } : {})}
            error={fieldErrors.availableuntil}
          />
          <NumberInput
            label={t("sessions:overrides.duration")}
            hint={t("sessions:overrides.durationHint", { count: test.durationMinutes })}
            value={duration}
            onChange={setDuration}
            min={1}
            max={600}
            step={5}
            unit={t("sessions:minutes")}
            error={fieldErrors.durationminutes}
          />
          <NumberInput
            label={t("sessions:overrides.extraAttempts")}
            value={attempts}
            onChange={setAttempts}
            min={1}
            max={MAX_EXTRA_ATTEMPTS}
            error={fieldErrors.extraattempts}
          />
        </div>
        <p className="rounded-[var(--radius-control)] bg-sunken px-3 py-2 text-sm text-fg" aria-live="polite">
          {t("sessions:overrides.preview")}{" "}
          <strong className="tabular-nums">
            {multiplier !== 1 || extra > 0
              ? t("sessions:overrides.previewFormula", {
                  base,
                  multiplier: multiplier.toLocaleString(),
                  extra,
                  total: effectiveMinutes(base, multiplier, extra),
                  ...(extra > 0 ? { context: "extra" } : {}),
                })
              : t("sessions:minutesShort", { count: base })}
          </strong>
        </p>
        <Input
          label={t("sessions:overrides.reason")}
          hint={t("sessions:overrides.reasonHint")}
          required
          maxLength={500}
          value={reason}
          onChange={(e) => setReason(e.target.value)}
          error={fieldErrors.reason}
        />
        {empty ? <p className="text-sm text-muted">{t("sessions:overrides.emptyHint")}</p> : null}
        {error ? (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        ) : null}
      </div>
    </Modal>
  );
}
