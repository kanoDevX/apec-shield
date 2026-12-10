import { useQueryClient } from "@tanstack/react-query";
import {
  Archive,
  BarChart3,
  BookOpenCheck,
  Copy,
  FilePlus2,
  Pencil,
  RefreshCw,
  RotateCcw,
  Send,
  Square,
  UserMinus,
  UserPlus,
  UsersRound,
} from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";

import { Badge } from "@/components/ui/Badge";
import { Button, buttonClasses } from "@/components/ui/Button";
import { Switch } from "@/components/ui/Choice";
import { type ComboOption, Combobox } from "@/components/ui/Combobox";
import { ConfirmDialog, Modal } from "@/components/ui/Dialog";
import { Breadcrumbs, PageHeader } from "@/components/ui/Header";
import { CollaboratorsCard } from "@/features/records/CollaboratorsCard";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select } from "@/components/ui/Input";
import { Pagination } from "@/components/ui/Pagination";
import { Card, EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { type Column, Table } from "@/components/ui/Table";
import { Tabs } from "@/components/ui/Tabs";
import { useToast } from "@/components/ui/Toast";
import { useDebounced, useFormatDateTime } from "@/features/shared/hooks";
import { describeError } from "@/lib/errors";

import {
  type GroupSyncResult,
  type Module,
  type ModuleStudent,
  type StudentLookup,
  type Test,
  teacherApi,
  teacherKeys,
  useModule,
  useModuleStudents,
  useModuleTests,
  useTeacherGroups,
  useTestProgress,
} from "./api";
import { ModuleForm, NewTestDialog } from "./dialogs";
import { LanguageBadge, TestStatusBadge } from "./TestStatusBadge";

type Tab = "tests" | "students" | "results" | "settings";
const TABS: readonly Tab[] = ["tests", "students", "results", "settings"];

function useFail() {
  const toast = useToast();
  return (error: unknown) => {
    const view = describeError(error);
    toast.show({ title: view.message, description: view.traceId, tone: "danger" });
  };
}

/* ---------------- tests tab ---------------- */

function TestsTab({ module }: { module: Module }) {
  const { t } = useTranslation(["teacher", "common"]);
  const navigate = useNavigate();
  const toast = useToast();
  const fail = useFail();
  const queryClient = useQueryClient();
  const format = useFormatDateTime();
  const [showArchived, setShowArchived] = useState(false);
  const [creating, setCreating] = useState(false);
  const [archiving, setArchiving] = useState<Test | null>(null);
  const tests = useModuleTests(module.id, showArchived);
  const progress = useTestProgress(module.id);
  const byTest = new Map((progress.data ?? []).map((p) => [p.testId, p]));

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: teacherKeys.testsAll(module.id) }),
      queryClient.invalidateQueries({ queryKey: teacherKeys.progress(module.id) }),
      queryClient.invalidateQueries({ queryKey: teacherKeys.module(module.id) }),
    ]);

  const run = async (test: Test, action: "publish" | "close" | "reopen" | "archive" | "duplicate") => {
    try {
      if (action === "duplicate") {
        const copy = await teacherApi.duplicateTest(test.id);
        toast.show({ title: t("teacher:builder.done.duplicate"), tone: "success" });
        void navigate(`/teacher/tests/${copy.id}/edit`);
        return;
      }
      await teacherApi.transition(test.id, action);
      toast.show({ title: t(`teacher:builder.done.${action}`), tone: "success" });
      await refresh();
    } catch (error) {
      // A publish with problems is explained in the builder (checklist with links).
      if (action === "publish") {
        toast.show({
          title: describeError(error).message,
          tone: "danger",
          action: {
            label: t("teacher:tests.openBuilder"),
            onClick: () => void navigate(`/teacher/tests/${test.id}/edit`),
          },
        });
      } else fail(error);
    }
  };

  const columns: Column<Test>[] = [
    {
      key: "title",
      header: t("teacher:tests.columns.title"),
      cell: (test) => (
        <Link to={`/teacher/tests/${test.id}/edit`} className="font-medium text-fg hover:underline">
          {test.title}
        </Link>
      ),
    },
    {
      key: "status",
      header: t("teacher:tests.columns.status"),
      cell: (test) => <TestStatusBadge status={test.status} />,
    },
    {
      key: "window",
      header: t("teacher:tests.columns.window"),
      hideBelow: "md",
      cell: (test) => (
        <span className="whitespace-nowrap text-sm tabular-nums">
          {format.dateTime(test.availableFrom)} – {format.dateTime(test.availableUntil)}
        </span>
      ),
    },
    {
      key: "duration",
      header: t("teacher:tests.columns.duration"),
      align: "right",
      hideBelow: "sm",
      cell: (test) => (
        <span className="tabular-nums">{t("teacher:tests.minutes", { count: test.durationMinutes })}</span>
      ),
    },
    {
      key: "language",
      header: t("teacher:tests.columns.language"),
      cell: (test) => <LanguageBadge language={test.language} />,
    },
    {
      key: "completion",
      header: t("teacher:tests.columns.completion"),
      hideBelow: "lg",
      cell: (test) => {
        const p = byTest.get(test.id);
        if (!p) return <span className="text-muted">—</span>;
        const pct = p.assigned > 0 ? Math.round((p.submitted / p.assigned) * 100) : 0;
        return (
          <span className="flex min-w-28 flex-col gap-1">
            <span className="text-xs tabular-nums">
              {t("teacher:tests.completion", { submitted: p.submitted, assigned: p.assigned })}
            </span>
            <span className="h-1.5 w-full overflow-hidden rounded-full bg-sunken" aria-hidden="true">
              <span className="block h-full rounded-full bg-primary" style={{ width: `${pct}%` }} />
            </span>
          </span>
        );
      },
    },
    {
      key: "flagged",
      header: t("teacher:tests.columns.flagged"),
      align: "right",
      hideBelow: "md",
      cell: (test) => {
        const n = byTest.get(test.id)?.flagged ?? 0;
        return n > 0 ? <Badge tone="danger">{n}</Badge> : <span className="text-muted tabular-nums">0</span>;
      },
    },
    {
      key: "actions",
      header: <span className="sr-only">{t("teacher:tests.columns.actions")}</span>,
      headerText: t("teacher:tests.columns.actions"),
      align: "right",
      cell: (test) => (
        <div className="flex justify-end gap-1">
          <IconButton
            label={t("teacher:tests.openBuilder")}
            icon={<Pencil className="size-4" aria-hidden="true" />}
            onClick={() => void navigate(`/teacher/tests/${test.id}/edit`)}
          />
          {test.status === "Draft" ? (
            <IconButton
              label={t("teacher:builder.publish")}
              icon={<Send className="size-4" aria-hidden="true" />}
              onClick={() => void run(test, "publish")}
            />
          ) : null}
          {test.status === "Published" ? (
            <IconButton
              label={t("teacher:builder.close")}
              icon={<Square className="size-4" aria-hidden="true" />}
              onClick={() => void run(test, "close")}
            />
          ) : null}
          {test.status === "Closed" ? (
            <IconButton
              label={t("teacher:builder.reopen")}
              icon={<RotateCcw className="size-4" aria-hidden="true" />}
              onClick={() => void run(test, "reopen")}
            />
          ) : null}
          <IconButton
            label={t("teacher:tests.duplicate")}
            icon={<Copy className="size-4" aria-hidden="true" />}
            onClick={() => void run(test, "duplicate")}
          />
          {test.status !== "Archived" ? (
            <IconButton
              label={t("teacher:tests.archive")}
              icon={<Archive className="size-4" aria-hidden="true" />}
              onClick={() => setArchiving(test)}
            />
          ) : null}
        </div>
      ),
    },
  ];

  if (tests.isError)
    return <ErrorState message={describeError(tests.error).message} onRetry={() => void tests.refetch()} />;

  return (
    <>
      <Table
        caption={t("teacher:tabs.tests")}
        columns={columns}
        rows={tests.data ?? []}
        getRowId={(test) => test.id}
        loading={tests.isPending}
        toolbar={
          <div className="flex w-full flex-wrap items-center justify-between gap-3">
            <Switch checked={showArchived} onChange={setShowArchived} label={t("teacher:tests.showArchived")} />
            {module.isArchived ? null : (
              <Button leftIcon={<FilePlus2 className="size-4" aria-hidden="true" />} onClick={() => setCreating(true)}>
                {t("teacher:tests.new")}
              </Button>
            )}
          </div>
        }
        empty={
          <EmptyState
            icon={FilePlus2}
            title={t("teacher:tests.empty")}
            description={t("teacher:tests.emptyText")}
            action={
              module.isArchived ? undefined : (
                <Button
                  leftIcon={<FilePlus2 className="size-4" aria-hidden="true" />}
                  onClick={() => setCreating(true)}
                >
                  {t("teacher:tests.new")}
                </Button>
              )
            }
          />
        }
      />
      <NewTestDialog
        moduleId={module.id}
        open={creating}
        onClose={() => setCreating(false)}
        onCreated={(test) => {
          setCreating(false);
          void refresh();
          void navigate(`/teacher/tests/${test.id}/edit`);
        }}
      />
      <ConfirmDialog
        open={!!archiving}
        onClose={() => setArchiving(null)}
        onConfirm={async () => {
          if (archiving) await run(archiving, "archive");
          setArchiving(null);
        }}
        title={t("teacher:tests.archiveTitle", { title: archiving?.title ?? "" })}
        message={t("teacher:tests.archiveText")}
        confirmLabel={t("teacher:tests.archive")}
      />
    </>
  );
}

/* ---------------- students tab ---------------- */

/** All access-list rows (the API pages at 100). */
async function allModuleStudents(moduleId: string): Promise<ModuleStudent[]> {
  const out: ModuleStudent[] = [];
  for (let page = 1; page < 100; page++) {
    const result = await teacherApi.students(moduleId, { page, pageSize: 100 });
    out.push(...result.items);
    if (out.length >= result.totalCount || result.items.length === 0) break;
  }
  return out;
}

function GroupDialog({
  module,
  mode,
  onClose,
  onDone,
}: {
  module: Module;
  mode: "add" | "sync";
  onClose: () => void;
  onDone: () => void;
}) {
  const { t } = useTranslation(["teacher", "common"]);
  const toast = useToast();
  const fail = useFail();
  const groups = useTeacherGroups();
  const [groupId, setGroupId] = useState("");
  const [removeDeparted, setRemoveDeparted] = useState(true);
  const [members, setMembers] = useState<StudentLookup[] | null>(null);
  const [diff, setDiff] = useState<GroupSyncResult | null>(null);
  const [names, setNames] = useState<Map<string, string>>(new Map());
  const [busy, setBusy] = useState(false);
  const group = groups.data?.find((g) => g.id === groupId);

  const preview = async (id: string, remove = removeDeparted) => {
    setGroupId(id);
    setMembers(null);
    setDiff(null);
    if (!id) return;
    setBusy(true);
    try {
      if (mode === "add") {
        setMembers(await teacherApi.lookupStudents(undefined, id));
      } else {
        const [result, lookup, current] = await Promise.all([
          teacherApi.syncGroup(module.id, id, remove, true),
          teacherApi.lookupStudents(undefined, id),
          allModuleStudents(module.id),
        ]);
        setNames(
          new Map([
            ...lookup.map((s) => [s.id, s.fullName] as const),
            ...current.map((s) => [s.studentId, s.fullName] as const),
          ]),
        );
        setDiff(result);
      }
    } catch (error) {
      fail(error);
    } finally {
      setBusy(false);
    }
  };

  const confirm = async () => {
    setBusy(true);
    try {
      if (mode === "add") {
        const result = await teacherApi.addGroup(module.id, groupId);
        toast.show({ title: t("teacher:students.done.added", { count: result.added }), tone: "success" });
      } else {
        const result = await teacherApi.syncGroup(module.id, groupId, removeDeparted, false);
        toast.show({
          title: t("teacher:students.done.synced", { added: result.added.length, removed: result.removed.length }),
          tone: "success",
        });
      }
      onDone();
    } catch (error) {
      fail(error);
    } finally {
      setBusy(false);
    }
  };

  const nameList = (ids: string[]) =>
    ids.length === 0 ? null : (
      <ul className="mt-1 max-h-32 overflow-y-auto text-sm text-muted">
        {ids.slice(0, 50).map((id) => (
          <li key={id}>{names.get(id) ?? t("teacher:students.unknownStudent")}</li>
        ))}
        {ids.length > 50 ? <li>{t("teacher:students.andMore", { count: ids.length - 50 })}</li> : null}
      </ul>
    );

  const nothingToDo = mode === "sync" && diff !== null && diff.added.length === 0 && diff.removed.length === 0;

  return (
    <Modal
      open
      onClose={onClose}
      dismissible={!busy}
      title={mode === "add" ? t("teacher:students.addGroupTitle") : t("teacher:students.syncTitle")}
      description={mode === "add" ? t("teacher:students.addGroupText") : t("teacher:students.syncText")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button
            onClick={() => void confirm()}
            loading={busy}
            disabled={!groupId || (mode === "add" ? !members : !diff || nothingToDo)}
          >
            {mode === "add"
              ? t("teacher:students.addGroupConfirm", { count: group?.memberCount ?? 0 })
              : t("teacher:students.syncConfirm")}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <Select
          label={t("teacher:students.group")}
          value={groupId}
          options={[
            { value: "", label: t("teacher:students.chooseGroup") },
            ...(groups.data ?? []).map((g) => ({
              value: g.id,
              label: t("teacher:students.groupOption", { name: g.name, count: g.memberCount }),
            })),
          ]}
          onChange={(e) => void preview(e.target.value)}
        />
        {mode === "sync" ? (
          <Switch
            checked={removeDeparted}
            onChange={(v) => {
              setRemoveDeparted(v);
              if (groupId) void preview(groupId, v);
            }}
            label={t("teacher:students.removeDeparted")}
            description={t("teacher:students.removeDepartedHint")}
          />
        ) : null}
        {busy && !members && !diff ? <Skeleton className="h-24 w-full" /> : null}
        {members ? (
          <div className="rounded-[var(--radius-control)] border border-line p-3">
            <p className="text-sm font-medium">
              {t("teacher:students.previewMembers", { count: group?.memberCount ?? members.length })}
            </p>
            <ul className="mt-2 max-h-48 overflow-y-auto text-sm">
              {members.map((m) => (
                <li key={m.id} className="flex justify-between gap-3 py-0.5">
                  <span>{m.fullName}</span>
                  <span className="font-mono text-xs text-muted">{m.userName}</span>
                </li>
              ))}
            </ul>
            {group && group.memberCount > members.length ? (
              <p className="mt-1 text-xs text-muted">
                {t("teacher:students.andMore", { count: group.memberCount - members.length })}
              </p>
            ) : null}
          </div>
        ) : null}
        {diff ? (
          <div className="flex flex-col gap-3 rounded-[var(--radius-control)] border border-line p-3 text-sm">
            {nothingToDo ? <p className="text-muted">{t("teacher:students.syncNothing")}</p> : null}
            {diff.added.length > 0 ? (
              <div>
                <p className="font-medium text-success">
                  {t("teacher:students.willAdd", { count: diff.added.length })}
                </p>
                {nameList(diff.added)}
              </div>
            ) : null}
            {diff.removed.length > 0 ? (
              <div>
                <p className="font-medium text-danger">
                  {t("teacher:students.willRemove", { count: diff.removed.length })}
                </p>
                {nameList(diff.removed)}
              </div>
            ) : null}
            {diff.kept.length > 0 ? (
              <div>
                <p className="font-medium text-warning">
                  {t("teacher:students.willKeep", { count: diff.kept.length })}
                </p>
                {nameList(diff.kept)}
              </div>
            ) : null}
          </div>
        ) : null}
      </div>
    </Modal>
  );
}

function StudentsTab({ module }: { module: Module }) {
  const { t } = useTranslation(["teacher", "common"]);
  const toast = useToast();
  const fail = useFail();
  const queryClient = useQueryClient();
  const format = useFormatDateTime();
  const groups = useTeacherGroups();
  const [search, setSearch] = useState("");
  const debounced = useDebounced(search.trim());
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [adding, setAdding] = useState<ComboOption[]>([]);
  const [busy, setBusy] = useState(false);
  const [groupMode, setGroupMode] = useState<"add" | "sync" | null>(null);
  const [removing, setRemoving] = useState<ModuleStudent | null>(null);
  const students = useModuleStudents(module.id, { search: debounced || undefined, page, pageSize });
  const groupName = new Map((groups.data ?? []).map((g) => [g.id, g.name]));

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: teacherKeys.studentsAll(module.id) }),
      queryClient.invalidateQueries({ queryKey: teacherKeys.module(module.id) }),
      queryClient.invalidateQueries({ queryKey: teacherKeys.progress(module.id) }),
    ]);

  const searchStudents = async (query: string, signal: AbortSignal): Promise<ComboOption[]> => {
    const found = await teacherApi.lookupStudents(query, undefined, signal);
    return found.map((s) => ({
      value: s.id,
      label: s.fullName,
      description: `${s.userName}${s.groupName ? ` · ${s.groupName}` : ""}`,
    }));
  };

  const addStudents = async () => {
    setBusy(true);
    try {
      const result = await teacherApi.assignStudents(
        module.id,
        adding.map((o) => o.value),
      );
      toast.show({
        title: t("teacher:students.done.added", { count: result.added }),
        description:
          result.alreadyAssigned > 0 ? t("teacher:students.alreadyHad", { count: result.alreadyAssigned }) : undefined,
        tone: "success",
      });
      setAdding([]);
      await refresh();
    } catch (error) {
      fail(error);
    } finally {
      setBusy(false);
    }
  };

  const columns: Column<ModuleStudent>[] = [
    {
      key: "name",
      header: t("teacher:students.columns.name"),
      cell: (s) => (
        <span className="flex items-center gap-2">
          <span className="font-medium">{s.fullName}</span>
          {s.canSignIn ? null : <Badge tone="warning">{t("teacher:students.cannotSignIn")}</Badge>}
        </span>
      ),
    },
    {
      key: "login",
      header: t("teacher:students.columns.login"),
      cell: (s) => <span className="font-mono text-sm">{s.userName}</span>,
    },
    {
      key: "group",
      header: t("teacher:students.columns.group"),
      hideBelow: "sm",
      cell: (s) => s.groupName ?? <span className="text-muted">—</span>,
    },
    {
      key: "added",
      header: t("teacher:students.columns.added"),
      hideBelow: "md",
      cell: (s) => <span className="tabular-nums">{format.date(s.assignedAt)}</span>,
    },
    {
      key: "source",
      header: t("teacher:students.columns.source"),
      hideBelow: "lg",
      cell: (s) =>
        s.sourceGroupId ? (
          <Badge tone="info">{t("teacher:students.viaGroup", { name: groupName.get(s.sourceGroupId) ?? "…" })}</Badge>
        ) : (
          <span className="text-sm text-muted">{t("teacher:students.manual")}</span>
        ),
    },
    {
      key: "actions",
      header: <span className="sr-only">{t("teacher:tests.columns.actions")}</span>,
      headerText: t("teacher:tests.columns.actions"),
      align: "right",
      cell: (s) =>
        module.isArchived ? null : (
          <IconButton
            label={t("teacher:students.remove", { name: s.fullName })}
            variant="danger"
            icon={<UserMinus className="size-4" aria-hidden="true" />}
            onClick={() => setRemoving(s)}
          />
        ),
    },
  ];

  return (
    <div className="flex flex-col gap-4">
      {module.isArchived ? null : (
        <Card>
          <div className="flex flex-col gap-4 lg:flex-row lg:items-end">
            <div className="flex flex-1 flex-col gap-2 sm:flex-row sm:items-end">
              <div className="flex-1">
                <Combobox
                  multiple
                  label={t("teacher:students.addLabel")}
                  hint={t("teacher:students.addHint")}
                  search={searchStudents}
                  value={adding}
                  onChange={setAdding}
                />
              </div>
              <Button
                leftIcon={<UserPlus className="size-4" aria-hidden="true" />}
                onClick={() => void addStudents()}
                disabled={adding.length === 0}
                loading={busy}
              >
                {t("teacher:students.add")}
              </Button>
            </div>
            <div className="flex gap-2">
              <Button
                variant="secondary"
                leftIcon={<UsersRound className="size-4" aria-hidden="true" />}
                onClick={() => setGroupMode("add")}
              >
                {t("teacher:students.addGroup")}
              </Button>
              <Button
                variant="secondary"
                leftIcon={<RefreshCw className="size-4" aria-hidden="true" />}
                onClick={() => setGroupMode("sync")}
              >
                {t("teacher:students.sync")}
              </Button>
            </div>
          </div>
        </Card>
      )}
      {students.isError ? (
        <ErrorState message={describeError(students.error).message} onRetry={() => void students.refetch()} />
      ) : (
        <Table
          caption={t("teacher:tabs.students")}
          columns={columns}
          rows={students.data?.items ?? []}
          getRowId={(s) => s.studentId}
          loading={students.isPending}
          toolbar={
            <div className="flex w-full flex-wrap items-center justify-between gap-3">
              <Input
                label={t("teacher:students.search")}
                hideLabel
                type="search"
                placeholder={t("teacher:students.search")}
                value={search}
                onChange={(e) => {
                  setSearch(e.target.value);
                  setPage(1);
                }}
                containerClassName="w-full sm:w-72"
              />
              <p className="text-sm text-muted" aria-live="polite">
                {t("teacher:students.counter", { count: module.studentCount })}
              </p>
            </div>
          }
          empty={
            <EmptyState
              icon={UsersRound}
              title={t("teacher:students.empty")}
              description={t("teacher:students.emptyText")}
            />
          }
          footer={
            students.data && students.data.totalCount > 0 ? (
              <Pagination
                page={students.data.page}
                pageSize={students.data.pageSize}
                total={students.data.totalCount}
                onPageChange={setPage}
                onPageSizeChange={(size) => {
                  setPageSize(size);
                  setPage(1);
                }}
              />
            ) : null
          }
        />
      )}
      {groupMode ? (
        <GroupDialog
          module={module}
          mode={groupMode}
          onClose={() => setGroupMode(null)}
          onDone={() => {
            setGroupMode(null);
            void refresh();
          }}
        />
      ) : null}
      <ConfirmDialog
        open={!!removing}
        onClose={() => setRemoving(null)}
        onConfirm={async () => {
          if (!removing) return;
          try {
            await teacherApi.removeStudent(module.id, removing.studentId);
            toast.show({ title: t("teacher:students.done.removed"), tone: "success" });
            await refresh();
          } catch (error) {
            fail(error);
          }
          setRemoving(null);
        }}
        title={t("teacher:students.removeTitle", { name: removing?.fullName ?? "" })}
        message={t("teacher:students.removeText")}
        confirmLabel={t("teacher:students.removeConfirm")}
      />
    </div>
  );
}

/* ---------------- results & settings ---------------- */

function ResultsTab({ module }: { module: Module }) {
  const { t } = useTranslation("teacher");
  const tests = useModuleTests(module.id, false);
  const visible = (tests.data ?? []).filter((test) => test.status !== "Draft");
  if (tests.isPending) return <Skeleton className="h-32 w-full" />;
  if (visible.length === 0)
    return <EmptyState icon={BarChart3} title={t("results.empty")} description={t("results.emptyText")} />;
  return (
    <ul className="card divide-y divide-line">
      {visible.map((test) => (
        <li key={test.id} className="flex flex-wrap items-center gap-3 px-5 py-3">
          <span className="flex-1 font-medium">{test.title}</span>
          <TestStatusBadge status={test.status} />
          <Link to={`/teacher/tests/${test.id}/results`} className={buttonClasses("secondary", "sm")}>
            <BarChart3 className="size-4" aria-hidden="true" />
            {t("results.open")}
          </Link>
        </li>
      ))}
    </ul>
  );
}

function SettingsTab({ module }: { module: Module }) {
  const { t } = useTranslation(["teacher", "common"]);
  const toast = useToast();
  const fail = useFail();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [archiving, setArchiving] = useState(false);
  const owner = module.myRole === "Owner";

  return (
    <div className="flex max-w-2xl flex-col gap-6">
      <Card title={t("teacher:module.details")}>
        <ModuleForm
          key={module.rowVersion}
          module={module}
          submitLabel={t("common:actions.save")}
          onSaved={(saved) => {
            queryClient.setQueryData(teacherKeys.module(module.id), saved);
            void queryClient.invalidateQueries({ queryKey: teacherKeys.modulesAll() });
            toast.show({ title: t("teacher:module.saved"), tone: "success" });
          }}
        />
      </Card>
      <CollaboratorsCard module={module} />
      {owner ? (
        <Card title={module.isArchived ? t("teacher:module.restoreTitle") : t("teacher:module.archiveTitle")}>
          <div className="flex flex-col gap-3">
            <p className="text-sm text-muted">
              {module.isArchived ? t("teacher:module.restoreText") : t("teacher:module.archiveText")}
            </p>
            {module.isArchived ? (
              <Button
                variant="secondary"
                className="self-start"
                leftIcon={<RotateCcw className="size-4" aria-hidden="true" />}
                onClick={async () => {
                  try {
                    const restored = await teacherApi.restoreModule(module.id);
                    queryClient.setQueryData(teacherKeys.module(module.id), restored);
                    toast.show({ title: t("teacher:module.restored"), tone: "success" });
                  } catch (error) {
                    fail(error);
                  }
                }}
              >
                {t("teacher:module.restore")}
              </Button>
            ) : (
              <Button
                variant="danger"
                className="self-start"
                leftIcon={<Archive className="size-4" aria-hidden="true" />}
                onClick={() => setArchiving(true)}
              >
                {t("teacher:module.archive")}
              </Button>
            )}
          </div>
        </Card>
      ) : null}
      <ConfirmDialog
        open={archiving}
        onClose={() => setArchiving(false)}
        onConfirm={async () => {
          try {
            const result = await teacherApi.deleteModule(module.id);
            toast.show({
              title: result.outcome === "Deleted" ? t("teacher:module.deleted") : t("teacher:module.archived"),
              tone: "success",
            });
            await queryClient.invalidateQueries({ queryKey: teacherKeys.modulesAll() });
            if (result.outcome === "Deleted") void navigate("/teacher");
            else await queryClient.invalidateQueries({ queryKey: teacherKeys.module(module.id) });
          } catch (error) {
            fail(error);
          }
          setArchiving(false);
        }}
        title={t("teacher:module.archiveConfirmTitle", { name: module.subjectName })}
        message={t("teacher:module.archiveConfirmText")}
        confirmLabel={t("teacher:module.archive")}
        requireWord={module.code}
      />
    </div>
  );
}

/** `/teacher/modules/:moduleId` with tabs (tests, students, results, settings); `?tab=` keeps the tab. */
export function ModulePage() {
  const { moduleId = "" } = useParams();
  const { t } = useTranslation("teacher");
  const { t: tr } = useTranslation("records");
  const [params, setParams] = useSearchParams();
  const module = useModule(moduleId);
  const requested = params.get("tab") as Tab | null;
  const tab: Tab = requested && TABS.includes(requested) ? requested : "tests";

  if (module.isError)
    return <ErrorState message={describeError(module.error).message} onRetry={() => void module.refetch()} />;
  if (!module.data) return <Skeleton className="h-64 w-full" />;
  const m = module.data;

  return (
    <div className="flex flex-col gap-6">
      <Breadcrumbs items={[{ label: t("home.title"), to: "/teacher" }, { label: m.subjectName }]} />
      <PageHeader
        title={m.subjectName}
        description={
          <span className="flex flex-wrap items-center gap-2">
            <span className="font-mono">{m.code}</span>
            {m.semesterName ? <span>· {m.semesterName}</span> : null}
            {m.isArchived ? <Badge>{t("home.archived")}</Badge> : null}
            {m.activeAttemptCount > 0 ? (
              <Badge tone="success" dot>
                {t("home.activeNow", { count: m.activeAttemptCount })}
              </Badge>
            ) : null}
          </span>
        }
        actions={
          <div className="flex flex-wrap gap-2">
            <Link to={`/teacher/modules/${m.id}/gradebook`} className={buttonClasses("primary", "sm")}>
              <BookOpenCheck className="size-4" aria-hidden="true" />
              {tr("links.gradebook")}
            </Link>
            <Link to={`/teacher/modules/${m.id}/statistics`} className={buttonClasses("secondary", "sm")}>
              <BarChart3 className="size-4" aria-hidden="true" />
              {t("stats.moduleLink")}
            </Link>
          </div>
        }
      />
      <Tabs<Tab>
        label={t("tabs.label")}
        value={tab}
        onChange={(next) => setParams(next === "tests" ? {} : { tab: next }, { replace: true })}
        items={[
          { value: "tests", label: t("tabs.tests"), count: m.testCount },
          { value: "students", label: t("tabs.students"), count: m.studentCount },
          { value: "results", label: t("tabs.results") },
          { value: "settings", label: t("tabs.settings") },
        ]}
      >
        {(value) =>
          value === "tests" ? (
            <TestsTab module={m} />
          ) : value === "students" ? (
            <StudentsTab module={m} />
          ) : value === "results" ? (
            <ResultsTab module={m} />
          ) : (
            <SettingsTab module={m} />
          )
        }
      </Tabs>
    </div>
  );
}
