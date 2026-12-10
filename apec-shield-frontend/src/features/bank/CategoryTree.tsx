import {
  DndContext,
  type DragEndEvent,
  KeyboardSensor,
  PointerSensor,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
} from "@dnd-kit/core";
import {
  ChevronRight,
  Folder as FolderIcon,
  FolderOpen,
  GripVertical,
  Layers,
  MoreHorizontal,
  Users,
} from "lucide-react";
import { type KeyboardEvent, useEffect, useMemo, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

import { Tooltip } from "@/components/ui/Tooltip";
import { cn } from "@/lib/cn";

import { type BankCategory, buildTree, type CategoryNode, subtreeIds } from "./api";

export type CategoryAction = "newSub" | "rename" | "share" | "export" | "archive";

type Props = {
  categories: readonly BankCategory[];
  selectedId: string | null;
  onSelect: (id: string | null) => void;
  onMove: (id: string, parentId: string | null) => void;
  onAction: (action: CategoryAction, category: BankCategory) => void;
};

/** R1-style group list: categories as a tree, drag a category onto another (or the top) to move it. */
export function CategoryTree({ categories, selectedId, onSelect, onMove, onAction }: Props) {
  const { t } = useTranslation("bank");
  const tree = useMemo(() => buildTree(categories), [categories]);
  const [open, setOpen] = useState<ReadonlySet<string>>(
    () => new Set(categories.filter((c) => c.depth === 0).map((c) => c.id)),
  );
  const [dragging, setDragging] = useState<string | null>(null);
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 6 } }),
    useSensor(KeyboardSensor),
  );
  const blocked = useMemo(
    () => (dragging ? subtreeIds(categories, dragging) : new Set<string>()),
    [dragging, categories],
  );
  const total = categories.reduce((n, c) => n + c.questionCount, 0);

  // Selecting a deep category opens its ancestors.
  useEffect(() => {
    if (!selectedId) return;
    const byId = new Map(categories.map((c) => [c.id, c]));
    const up = new Set<string>();
    let c = byId.get(selectedId);
    while (c?.parentId) {
      up.add(c.parentId);
      c = byId.get(c.parentId);
    }
    if (up.size > 0) setOpen((o) => new Set([...o, ...up]));
  }, [selectedId, categories]);

  const onDragEnd = (e: DragEndEvent) => {
    setDragging(null);
    const id = String(e.active.id);
    const over = e.over ? String(e.over.id) : null;
    if (!over) return;
    const parentId = over === "root" ? null : over.replace(/^drop-/, "");
    const current = categories.find((c) => c.id === id);
    if (!current || current.parentId === parentId || (parentId && subtreeIds(categories, id).has(parentId))) return;
    onMove(id, parentId);
  };

  const toggle = (id: string) =>
    setOpen((o) => {
      const next = new Set(o);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  const render = (nodes: CategoryNode[], level: number) => (
    <ul role={level === 0 ? undefined : "group"} className="flex flex-col">
      {nodes.map((node) => (
        <TreeRow
          key={node.id}
          node={node}
          level={level}
          open={open.has(node.id)}
          selected={selectedId === node.id}
          dropBlocked={blocked.has(node.id)}
          onToggle={() => toggle(node.id)}
          onSelect={() => onSelect(node.id)}
          onAction={(a) => onAction(a, node)}
        >
          {node.children.length > 0 && open.has(node.id) ? render(node.children, level + 1) : null}
        </TreeRow>
      ))}
    </ul>
  );

  return (
    <DndContext
      sensors={sensors}
      onDragStart={(e) => setDragging(String(e.active.id))}
      onDragCancel={() => setDragging(null)}
      onDragEnd={onDragEnd}
    >
      <nav aria-label={t("tree.title")} className="flex flex-col gap-1">
        <button
          type="button"
          onClick={() => onSelect(null)}
          aria-current={selectedId === null ? "true" : undefined}
          className={cn(
            "flex items-center gap-2 rounded-[var(--radius-control)] px-2 py-1.5 text-left text-sm font-medium transition-colors",
            selectedId === null ? "bg-primary-tint text-primary" : "text-fg hover:bg-sunken",
          )}
        >
          <Layers className="size-4" aria-hidden="true" />
          <span className="flex-1">{t("tree.all")}</span>
          <span className="text-xs text-muted tabular">{total}</span>
        </button>
        <div role="tree" aria-label={t("tree.title")}>
          {render(tree, 0)}
        </div>
        {dragging ? <RootDrop /> : null}
        <p className="mt-2 px-2 text-xs text-muted">{t("tree.dragHint")}</p>
      </nav>
    </DndContext>
  );
}

function RootDrop() {
  const { t } = useTranslation("bank");
  const { setNodeRef, isOver } = useDroppable({ id: "root" });
  return (
    <div
      ref={setNodeRef}
      className={cn(
        "mt-1 rounded-[var(--radius-control)] border border-dashed px-2 py-2 text-center text-xs transition-colors",
        isOver ? "border-primary bg-primary-tint text-primary" : "border-line-strong text-muted",
      )}
    >
      {t("tree.toRoot")}
    </div>
  );
}

function TreeRow({
  node,
  level,
  open,
  selected,
  dropBlocked,
  onToggle,
  onSelect,
  onAction,
  children,
}: {
  node: CategoryNode;
  level: number;
  open: boolean;
  selected: boolean;
  dropBlocked: boolean;
  onToggle: () => void;
  onSelect: () => void;
  onAction: (action: CategoryAction) => void;
  children: React.ReactNode;
}) {
  const { t } = useTranslation("bank");
  const drag = useDraggable({ id: node.id, disabled: !node.isOwner });
  const drop = useDroppable({ id: `drop-${node.id}`, disabled: dropBlocked || !node.isOwner });
  const hasChildren = node.children.length > 0;
  const shared = !node.isOwner || node.sharedRole !== null;

  const onKeyDown = (e: KeyboardEvent) => {
    if (e.key === "ArrowRight" && hasChildren && !open) {
      e.preventDefault();
      onToggle();
    } else if (e.key === "ArrowLeft" && open) {
      e.preventDefault();
      onToggle();
    }
  };

  return (
    <li
      role="treeitem"
      aria-expanded={hasChildren ? open : undefined}
      aria-selected={selected}
      className={cn(drag.isDragging && "opacity-40")}
    >
      <div
        ref={drop.setNodeRef}
        className={cn(
          "group/row flex items-center gap-1 rounded-[var(--radius-control)] pr-1 transition-colors",
          selected ? "bg-primary-tint" : "hover:bg-sunken",
          drop.isOver && "ring-2 ring-primary ring-inset",
        )}
        style={{ paddingLeft: `${level * 14 + 2}px` }}
      >
        <button
          type="button"
          tabIndex={-1}
          aria-hidden="true"
          onClick={onToggle}
          className={cn("flex size-6 items-center justify-center text-muted", !hasChildren && "invisible")}
        >
          <ChevronRight
            className={cn("size-4 transition-transform duration-[var(--duration-fast)]", open && "rotate-90")}
          />
        </button>
        <button
          type="button"
          onClick={onSelect}
          onKeyDown={onKeyDown}
          aria-current={selected ? "true" : undefined}
          className={cn(
            "flex min-w-0 flex-1 items-center gap-2 py-1.5 text-left text-sm",
            selected ? "font-semibold text-primary" : "text-fg",
          )}
        >
          {open && hasChildren ? (
            <FolderOpen className="size-4 shrink-0 text-primary" aria-hidden="true" />
          ) : (
            <FolderIcon className="size-4 shrink-0 text-primary" aria-hidden="true" />
          )}
          <span className="truncate">{node.name}</span>
          {shared ? (
            <Tooltip
              content={
                node.isOwner
                  ? t("tree.share")
                  : `${t("tree.sharedBy", { owner: node.ownerName ?? "" })} · ${t(`tree.sharedRole.${node.sharedRole ?? "Viewer"}`)}`
              }
            >
              <Users className="size-3.5 shrink-0 text-info" aria-label={t("tree.share")} />
            </Tooltip>
          ) : null}
          <span
            className="ml-auto pl-1 text-xs text-muted tabular"
            aria-label={t("tree.count", { count: node.questionCount })}
          >
            {node.questionCount}
          </span>
        </button>
        {node.isOwner ? (
          <span
            {...drag.listeners}
            {...drag.attributes}
            ref={drag.setNodeRef}
            aria-label={`${t("tree.dragHint")} ${node.name}`}
            className="flex size-6 cursor-grab items-center justify-center rounded text-muted opacity-0 group-hover/row:opacity-100 focus-visible:opacity-100"
          >
            <GripVertical className="size-3.5" aria-hidden="true" />
          </span>
        ) : null}
        <RowMenu node={node} onAction={onAction} />
      </div>
      {children}
    </li>
  );
}

function RowMenu({ node, onAction }: { node: CategoryNode; onAction: (a: CategoryAction) => void }) {
  const { t } = useTranslation("bank");
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const canEdit = node.isOwner || node.sharedRole === "Editor";
  const actions: CategoryAction[] = [
    ...(canEdit ? (["newSub"] as const) : []),
    ...(node.isOwner ? (["rename", "share"] as const) : []),
    "export",
    ...(node.isOwner ? (["archive"] as const) : []),
  ];

  useEffect(() => {
    if (!open) return;
    root.current?.querySelector<HTMLButtonElement>("[role=menuitem]")?.focus();
    const onDown = (e: PointerEvent) => {
      if (!root.current?.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener("pointerdown", onDown);
    return () => document.removeEventListener("pointerdown", onDown);
  }, [open]);

  const onKeyDown = (e: KeyboardEvent) => {
    const items = [...(root.current?.querySelectorAll<HTMLButtonElement>("[role=menuitem]") ?? [])];
    const i = items.indexOf(document.activeElement as HTMLButtonElement);
    if (e.key === "Escape") {
      setOpen(false);
      root.current?.querySelector<HTMLButtonElement>("[aria-haspopup]")?.focus();
    } else if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      items[(i + (e.key === "ArrowDown" ? 1 : -1) + items.length) % items.length]?.focus();
    }
  };

  return (
    <div ref={root} className="relative">
      <button
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label={t("tree.menu", { name: node.name })}
        onClick={() => setOpen((v) => !v)}
        className="flex size-6 items-center justify-center rounded text-muted opacity-0 group-hover/row:opacity-100 hover:bg-surface hover:text-fg focus-visible:opacity-100 aria-expanded:opacity-100"
      >
        <MoreHorizontal className="size-4" aria-hidden="true" />
      </button>
      {open ? (
        <div
          role="menu"
          tabIndex={-1}
          onKeyDown={onKeyDown}
          className="absolute right-0 z-30 mt-1 w-52 origin-top-right animate-[menu-in_var(--duration-fast)_var(--ease-entrance)] rounded-[var(--radius-card)] border border-line bg-surface p-1 shadow-high"
        >
          {actions.map((a) => (
            <button
              key={a}
              type="button"
              role="menuitem"
              onClick={() => {
                setOpen(false);
                onAction(a);
              }}
              className={cn(
                "flex w-full rounded-[var(--radius-control)] px-3 py-1.5 text-left text-sm hover:bg-sunken focus-visible:bg-sunken focus-visible:outline-none",
                a === "archive" ? "text-danger" : "text-fg",
              )}
            >
              {t(`tree.${a}`)}
            </button>
          ))}
        </div>
      ) : null}
    </div>
  );
}
