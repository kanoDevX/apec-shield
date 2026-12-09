/**
 * Design-system demo (prompt 01 placeholder). Shows every component with the tokens in light and
 * dark. Developer page: copy is intentionally English-only and the route is replaced in prompt 02.
 */
import {
  BookOpen,
  ClipboardList,
  FileText,
  GraduationCap,
  LayoutDashboard,
  Plus,
  Settings,
  ShieldCheck,
  Trash2,
  Users,
} from "lucide-react";
import { useMemo, useState } from "react";

import { AppShell, type NavGroup } from "@/components/layout/AppShell";
import { Badge, RiskBadge, StatusBadge, type AttemptStatus, type RiskLevel } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Checkbox, RadioGroup, Switch } from "@/components/ui/Choice";
import { Combobox, type ComboOption } from "@/components/ui/Combobox";
import { DateTimePicker } from "@/components/ui/DateTimePicker";
import { ConfirmDialog, Drawer, Modal } from "@/components/ui/Dialog";
import { FileDropzone } from "@/components/ui/FileDropzone";
import { Avatar, PageHeader } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { Input, Select, Textarea } from "@/components/ui/Input";
import { Logo, ShieldMark } from "@/components/ui/Logo";
import { NumberInput } from "@/components/ui/NumberInput";
import { Pagination } from "@/components/ui/Pagination";
import { CountdownTimer, ProgressBar, Stepper } from "@/components/ui/Progress";
import { Card, EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { Table, type Column, type SortState } from "@/components/ui/Table";
import { Tabs } from "@/components/ui/Tabs";
import { useToast } from "@/components/ui/Toast";

const NAV: NavGroup[] = [
  {
    label: "Teaching",
    items: [
      { to: "/", label: "Dashboard", icon: LayoutDashboard, end: true },
      { to: "/modules", label: "Modules", icon: BookOpen, count: 6 },
      { to: "/tests", label: "Tests", icon: ClipboardList, count: 14 },
      { to: "/bank", label: "Question bank", icon: FileText },
    ],
  },
  {
    label: "People",
    items: [
      { to: "/students", label: "Students", icon: GraduationCap, count: 128 },
      { to: "/groups", label: "Groups", icon: Users },
    ],
  },
  { label: "System", items: [{ to: "/settings", label: "Settings", icon: Settings }] },
];

type Row = { id: string; name: string; group: string; status: AttemptStatus; score: number | null; risk: RiskLevel };

const STATUSES: AttemptStatus[] = [
  "Submitted",
  "InProgress",
  "TerminatedViolation",
  "ResumeAllowed",
  "NotStarted",
  "AutoSubmittedTimeout",
];
const RISKS: RiskLevel[] = ["Low", "Medium", "High", "NotAnalysed", "Pending"];
const NAMES = [
  "Aigerim Sadykova",
  "Daniyar Omarov",
  "Madina Zhaksylykova",
  "Timur Akhmetov",
  "Dana Bekova",
  "Arman Nurlanov",
  "Zhansaya Tulegenova",
  "Yerlan Kassymov",
];

const ROWS: Row[] = Array.from({ length: 23 }, (_, i) => ({
  id: String(i + 1),
  name: NAMES[i % NAMES.length] ?? "Student",
  group: `ПБ-${21 + (i % 3)}`,
  status: STATUSES[i % STATUSES.length] ?? "Submitted",
  score: i % 4 === 0 ? null : 48 + ((i * 13) % 52),
  risk: RISKS[i % RISKS.length] ?? "Low",
}));

const PEOPLE: ComboOption[] = NAMES.map((n, i) => ({ value: String(i), label: n, description: `ПБ-${21 + (i % 3)}` }));

export function DemoPage() {
  const toast = useToast();
  const [tab, setTab] = useState<"forms" | "data" | "feedback">("forms");
  const [modal, setModal] = useState(false);
  const [drawer, setDrawer] = useState(false);
  const [confirm, setConfirm] = useState(false);
  const [blur, setBlur] = useState<number | null>(1500);
  const [opens, setOpens] = useState<string | null>(new Date(Date.now() + 86_400_000).toISOString());
  const [mode, setMode] = useState<"terminate" | "warn">("terminate");
  const [fullscreen, setFullscreen] = useState(true);
  const [file, setFile] = useState<File | null>(null);
  const [students, setStudents] = useState<ComboOption[]>([]);
  const [sort, setSort] = useState<SortState>({ key: "name", direction: "asc" });
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [expanded, setExpanded] = useState<Set<string>>(new Set());
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const deadline = useMemo(() => Date.now() + 4 * 60_000 + 30_000, []);

  const sorted = useMemo(() => {
    if (!sort) return ROWS;
    const dir = sort.direction === "asc" ? 1 : -1;
    return [...ROWS].sort((a, b) => {
      const av = a[sort.key as keyof Row] ?? -1;
      const bv = b[sort.key as keyof Row] ?? -1;
      return av < bv ? -dir : av > bv ? dir : 0;
    });
  }, [sort]);
  const pageRows = sorted.slice((page - 1) * pageSize, page * pageSize);

  const columns: Column<Row>[] = [
    {
      key: "name",
      header: "Student",
      sortable: true,
      cell: (r) => (
        <span className="flex items-center gap-2.5">
          <Avatar name={r.name} size="sm" />
          <span className="font-medium">{r.name}</span>
        </span>
      ),
    },
    { key: "group", header: "Group", sortable: true, hideBelow: "md", cell: (r) => r.group },
    { key: "status", header: "Status", cell: (r) => <StatusBadge status={r.status} /> },
    {
      key: "score",
      header: "Score",
      sortable: true,
      align: "right",
      cell: (r) => <span className="tabular-nums">{r.score === null ? "—" : `${r.score}%`}</span>,
    },
    { key: "risk", header: "Integrity", hideBelow: "lg", cell: (r) => <RiskBadge level={r.risk} /> },
  ];

  const search = async (q: string) => PEOPLE.filter((p) => p.label.toLowerCase().includes(q.toLowerCase()));

  return (
    <AppShell
      nav={NAV}
      user={{ name: "Gulnara Seitkali", roleLabel: "Teacher" }}
      onSignOut={() => toast.show({ title: "Signed out (demo)" })}
    >
      <PageHeader
        breadcrumbs={[{ label: "Design system", to: "/" }, { label: "Components" }]}
        title="APEC Shield design system"
        description="Calm Shield Green: warm paper canvas, white cards, one accent — the college green. Every status is colour + icon + text."
        meta={
          <Badge tone="brand" dot>
            Prompt 01
          </Badge>
        }
        actions={
          <>
            <Button variant="secondary" onClick={() => setDrawer(true)}>
              Open drawer
            </Button>
            <Button leftIcon={<Plus className="size-4" aria-hidden="true" />} onClick={() => setModal(true)}>
              New test
            </Button>
          </>
        }
      />

      <div className="mb-6 grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {[
          { label: "Tests open now", value: "3", hint: "2 close today" },
          { label: "Students", value: "128", hint: "in 4 groups" },
          { label: "Average score", value: "74%", hint: "last 30 days" },
          { label: "Need review", value: "5", hint: "flagged attempts" },
        ].map((k) => (
          <div key={k.label} className="card flex flex-col gap-1 p-5">
            <span className="text-sm text-muted">{k.label}</span>
            <span className="text-3xl font-bold tracking-tight text-fg tabular-nums">{k.value}</span>
            <span className="text-xs text-muted">{k.hint}</span>
          </div>
        ))}
      </div>

      <Tabs
        label="Component groups"
        value={tab}
        onChange={setTab}
        items={[
          { value: "forms", label: "Forms" },
          { value: "data", label: "Data", count: ROWS.length },
          { value: "feedback", label: "Feedback" },
        ]}
      >
        {(value) =>
          value === "forms" ? (
            <div className="grid gap-6 lg:grid-cols-2">
              <Card title="Buttons" description="One filled button per area.">
                <div className="flex flex-wrap items-center gap-2">
                  <Button>Primary</Button>
                  <Button variant="secondary">Secondary</Button>
                  <Button variant="ghost">Ghost</Button>
                  <Button variant="danger" leftIcon={<Trash2 className="size-4" aria-hidden="true" />}>
                    Delete
                  </Button>
                  <Button loading>Saving</Button>
                  <Button size="sm" variant="secondary">
                    Small
                  </Button>
                  <IconButton label="Settings" icon={<Settings />} variant="secondary" />
                </div>
              </Card>

              <Card title="Logo">
                <div className="flex flex-wrap items-center gap-6">
                  <Logo size="lg" />
                  <ShieldMark size={48} title="APEC Shield" />
                  <span className="rounded-xl bg-ink-900 p-3">
                    <ShieldMark size={48} tone="onDark" />
                  </span>
                </div>
              </Card>

              <Card title="Text fields">
                <div className="grid gap-4">
                  <Input label="Test title" placeholder="Drilling fluids — midterm" required />
                  <Input label="Access code" hint="Students type it before starting." optional />
                  <Input label="Login" defaultValue="a.sadykova" error="This login is already taken." />
                  <Textarea label="Instructions" placeholder="Calculators are allowed." />
                  <Select
                    label="Test language"
                    hint="Students will see the exam interface in this language."
                    defaultValue="ru"
                    options={[
                      { value: "en", label: "English" },
                      { value: "ru", label: "Русский" },
                      { value: "kk", label: "Қазақша" },
                    ]}
                  />
                </div>
              </Card>

              <Card title="Choices, numbers, dates">
                <div className="grid gap-5">
                  <RadioGroup
                    legend="When a student leaves the test page"
                    name="mode"
                    value={mode}
                    onChange={setMode}
                    options={[
                      { value: "terminate", label: "End the test immediately" },
                      { value: "warn", label: "Warn first, then end", description: "Up to the warning limit." },
                    ]}
                  />
                  <Switch
                    checked={fullscreen}
                    onChange={setFullscreen}
                    label="Require full-screen"
                    description="Leaving full-screen counts as leaving the test."
                  />
                  <Checkbox label="Shuffle answer options" defaultChecked />
                  <NumberInput
                    label="Blur tolerance"
                    value={blur}
                    onChange={setBlur}
                    min={0}
                    max={5000}
                    step={100}
                    unit="ms"
                  />
                  <DateTimePicker label="Available from" value={opens} onChange={setOpens} />
                  <Combobox
                    multiple
                    label="Add students"
                    value={students}
                    onChange={setStudents}
                    search={search}
                    placeholder="Name or login"
                  />
                </div>
              </Card>

              <Card title="File upload" className="lg:col-span-2">
                <FileDropzone
                  label="Question file"
                  accept={[".pdf", ".docx", ".txt", ".xlsx", ".csv"]}
                  maxBytes={10 * 1024 * 1024}
                  file={file}
                  onFile={setFile}
                />
              </Card>
            </div>
          ) : value === "data" ? (
            <Table
              caption="Attempts"
              columns={columns}
              rows={pageRows}
              getRowId={(r) => r.id}
              sort={sort}
              onSortChange={setSort}
              selection={{
                selected,
                onChange: setSelected,
                actions: (
                  <>
                    <Button size="sm" variant="ghost">
                      Export
                    </Button>
                    <Button size="sm" variant="ghost" className="text-danger" onClick={() => setConfirm(true)}>
                      Void attempts
                    </Button>
                  </>
                ),
              }}
              expanded={{
                ids: expanded,
                onToggle: (id) =>
                  setExpanded((s) => {
                    const n = new Set(s);
                    if (n.has(id)) n.delete(id);
                    else n.add(id);
                    return n;
                  }),
                render: (r) => (
                  <dl className="grid gap-4 text-sm sm:grid-cols-3">
                    <div>
                      <dt className="text-xs text-muted">Started</dt>
                      <dd className="font-mono tabular-nums">09:00:12</dd>
                    </div>
                    <div>
                      <dt className="text-xs text-muted">Time used</dt>
                      <dd className="font-mono tabular-nums">38:41</dd>
                    </div>
                    <div>
                      <dt className="text-xs text-muted">Attempt</dt>
                      <dd className="font-mono">#A-{r.id.padStart(5, "0")}</dd>
                    </div>
                  </dl>
                ),
              }}
              toolbar={
                <>
                  <Button size="sm" variant="secondary">
                    Filter
                  </Button>
                  <Button size="sm" variant="secondary">
                    Sort
                  </Button>
                  <span className="flex-1" />
                  <Button size="sm" variant="ghost">
                    Export
                  </Button>
                </>
              }
              footer={
                <Pagination
                  page={page}
                  pageSize={pageSize}
                  total={ROWS.length}
                  onPageChange={setPage}
                  onPageSizeChange={(s) => {
                    setPageSize(s);
                    setPage(1);
                  }}
                  pageSizeOptions={[5, 10, 25]}
                />
              }
            />
          ) : (
            <div className="grid gap-6 lg:grid-cols-2">
              <Card title="Stepper & progress">
                <div className="flex flex-col gap-6">
                  <Stepper
                    current={3}
                    steps={[
                      { label: "Uploaded" },
                      { label: "Reading file" },
                      { label: "Detecting questions" },
                      { label: "Ready" },
                    ]}
                  />
                  <ProgressBar label="Answered" value={14} max={20} showValue />
                  <ProgressBar label="Time used" value={92} tone="warning" showValue />
                </div>
              </Card>
              <Card title="Server-synced timer" description="Amber at 5 min, red at 1 min, announced once per minute.">
                <CountdownTimer deadline={deadline} />
              </Card>
              <Card title="Badges">
                <div className="flex flex-wrap gap-2">
                  {STATUSES.map((s) => (
                    <StatusBadge key={s} status={s} />
                  ))}
                  {RISKS.map((r) => (
                    <RiskBadge key={r} level={r} />
                  ))}
                  <Badge tone="brand" icon={ShieldCheck}>
                    Anti-cheat on
                  </Badge>
                </div>
              </Card>
              <Card title="Toasts">
                <div className="flex flex-wrap gap-2">
                  <Button variant="secondary" onClick={() => toast.show({ title: "Saved", tone: "success" })}>
                    Success
                  </Button>
                  <Button
                    variant="secondary"
                    onClick={() =>
                      toast.show({
                        title: "Question deleted",
                        tone: "info",
                        action: { label: "Undo", onClick: () => undefined },
                      })
                    }
                  >
                    With undo
                  </Button>
                  <Button
                    variant="secondary"
                    onClick={() =>
                      toast.show({ title: "Could not save", description: "Check your connection.", tone: "danger" })
                    }
                  >
                    Error
                  </Button>
                </div>
              </Card>
              <Card padded={false}>
                <EmptyState
                  title="No tests yet"
                  description="Create the first test for this module."
                  action={<Button size="sm">New test</Button>}
                />
              </Card>
              <Card padded={false}>
                <ErrorState traceId="00-4bf92f3577b34da6-01" onRetry={() => undefined} />
              </Card>
              <Card title="Loading">
                <div className="flex flex-col gap-3">
                  <Skeleton className="h-5 w-2/3" />
                  <Skeleton className="h-4 w-full" />
                  <Skeleton className="h-4 w-5/6" />
                </div>
              </Card>
            </div>
          )
        }
      </Tabs>

      <Modal
        open={modal}
        onClose={() => setModal(false)}
        title="New test"
        description="You can change everything later."
        footer={
          <>
            <Button variant="secondary" onClick={() => setModal(false)}>
              Cancel
            </Button>
            <Button onClick={() => setModal(false)}>Create</Button>
          </>
        }
      >
        <Input label="Title" placeholder="Reservoir engineering — quiz 2" />
      </Modal>

      <Drawer open={drawer} onClose={() => setDrawer(false)} title="Test settings" size="md">
        <div className="flex flex-col gap-4">
          <Switch checked={fullscreen} onChange={setFullscreen} label="Require full-screen" />
          <NumberInput label="Duration" value={45} onChange={() => undefined} unit="min" />
        </div>
      </Drawer>

      <ConfirmDialog
        open={confirm}
        onClose={() => setConfirm(false)}
        onConfirm={() => {
          setConfirm(false);
          setSelected(new Set());
          toast.show({ title: "Attempts voided", tone: "success" });
        }}
        title="Void selected attempts?"
        message="Voided attempts are kept in the audit log but no longer count towards grades."
        confirmLabel="Void attempts"
        requireWord="VOID"
      />
    </AppShell>
  );
}
