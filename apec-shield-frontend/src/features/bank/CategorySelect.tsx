import { useMemo } from "react";

import { Select } from "@/components/ui/Input";

import { type BankCategory, buildTree, type CategoryNode } from "./api";

/** Categories the current teacher may add questions to (own or shared as Editor). */
export const canWrite = (c: BankCategory) => c.isOwner || c.sharedRole === "Editor";

/** Depth-first options with indentation, e.g. "Drilling", "— Mud". */
export function categoryOptions(list: readonly BankCategory[], filter: (c: BankCategory) => boolean = () => true) {
  const out: { value: string; label: string; disabled?: boolean }[] = [];
  const walk = (nodes: CategoryNode[], depth: number) => {
    for (const n of nodes) {
      out.push({ value: n.id, label: `${"— ".repeat(depth)}${n.name}`, ...(filter(n) ? {} : { disabled: true }) });
      walk(n.children, depth + 1);
    }
  };
  walk(buildTree(list), 0);
  return out;
}

export function CategorySelect({
  label,
  categories,
  value,
  onChange,
  writableOnly = false,
  allLabel,
  error,
  hideLabel,
}: {
  label: string;
  categories: readonly BankCategory[];
  value: string | null;
  onChange: (id: string | null) => void;
  writableOnly?: boolean;
  /** Adds an "all categories" choice (value ""). */
  allLabel?: string;
  error?: string | undefined;
  hideLabel?: boolean;
}) {
  const options = useMemo(
    () => [
      ...(allLabel !== undefined ? [{ value: "", label: allLabel }] : value ? [] : [{ value: "", label: "—" }]),
      ...categoryOptions(categories, writableOnly ? canWrite : undefined),
    ],
    [categories, writableOnly, allLabel, value],
  );
  return (
    <Select
      label={label}
      hideLabel={hideLabel ?? false}
      value={value ?? ""}
      options={options}
      error={error}
      onChange={(e) => onChange(e.target.value || null)}
    />
  );
}
