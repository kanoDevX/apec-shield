import { act, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { describe, expect, it, vi } from "vitest";

import { StatusBadge, RiskBadge } from "./Badge";
import { Button } from "./Button";
import { Switch } from "./Choice";
import { Combobox, type ComboOption } from "./Combobox";
import { ConfirmDialog, Modal } from "./Dialog";
import { FileDropzone, formatBytes, validateFile } from "./FileDropzone";
import { initials } from "./Header";
import { Input } from "./Input";
import { NumberInput, parseLocaleNumber } from "./NumberInput";
import { pageWindow, Pagination } from "./Pagination";
import { CountdownTimer } from "./Progress";
import { nextSort, Table } from "./Table";
import { Tabs } from "./Tabs";

describe("Button", () => {
  it("is disabled and busy while loading", () => {
    render(<Button loading>Save</Button>);
    const button = screen.getByRole("button", { name: /save/i });
    expect(button).toBeDisabled();
    expect(button).toHaveAttribute("aria-busy", "true");
  });
});

describe("Input", () => {
  it("links the error to the field for screen readers", () => {
    render(<Input label="Login" error="Already taken" />);
    const input = screen.getByLabelText("Login");
    expect(input).toHaveAttribute("aria-invalid", "true");
    expect(input).toHaveAccessibleDescription("Already taken");
  });
});

describe("Switch", () => {
  it("toggles with the keyboard", async () => {
    const user = userEvent.setup();
    const Harness = () => {
      const [on, setOn] = useState(false);
      return <Switch checked={on} onChange={setOn} label="Require full-screen" />;
    };
    render(<Harness />);
    const sw = screen.getByRole("switch", { name: "Require full-screen" });
    sw.focus();
    await user.keyboard(" ");
    expect(sw).toHaveAttribute("aria-checked", "true");
  });
});

describe("NumberInput", () => {
  it("parses comma and dot decimals", () => {
    expect(parseLocaleNumber("3,5")).toBe(3.5);
    expect(parseLocaleNumber("3.5")).toBe(3.5);
    expect(parseLocaleNumber("")).toBeNull();
    expect(parseLocaleNumber("abc")).toBeNaN();
  });

  it("steps with arrow keys within bounds", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<NumberInput label="Minutes" value={5} onChange={onChange} min={0} max={6} />);
    const input = screen.getByRole("spinbutton", { name: "Minutes" });
    input.focus();
    await user.keyboard("{ArrowUp}");
    expect(onChange).toHaveBeenLastCalledWith(6);
  });
});

describe("Tabs", () => {
  it("moves between tabs with arrow keys", async () => {
    const user = userEvent.setup();
    const Harness = () => {
      const [v, setV] = useState<"a" | "b">("a");
      return (
        <Tabs
          label="Groups"
          value={v}
          onChange={setV}
          items={[
            { value: "a", label: "A" },
            { value: "b", label: "B" },
          ]}
        >
          {(value) => <p>Panel {value}</p>}
        </Tabs>
      );
    };
    render(<Harness />);
    screen.getByRole("tab", { name: "A" }).focus();
    await user.keyboard("{ArrowRight}");
    expect(screen.getByRole("tab", { name: "B" })).toHaveAttribute("aria-selected", "true");
    expect(screen.getByRole("tabpanel")).toHaveTextContent("Panel b");
  });
});

describe("Dialogs", () => {
  it("Modal shows its title and closes from the close button", async () => {
    const user = userEvent.setup();
    const onClose = vi.fn();
    render(
      <Modal open onClose={onClose} title="New test">
        body
      </Modal>,
    );
    expect(screen.getByRole("dialog", { name: "New test" })).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Close" }));
    expect(onClose).toHaveBeenCalled();
  });

  it("ConfirmDialog requires the exact word", async () => {
    const user = userEvent.setup();
    const onConfirm = vi.fn();
    render(
      <ConfirmDialog
        open
        onClose={() => undefined}
        onConfirm={onConfirm}
        title="Delete module?"
        message="This cannot be undone."
        confirmLabel="Delete"
        requireWord="DELETE"
      />,
    );
    const dialog = screen.getByRole("dialog", { name: "Delete module?" });
    await user.type(within(dialog).getByLabelText(/type delete/i), "delete");
    await user.click(within(dialog).getByRole("button", { name: "Delete" }));
    expect(onConfirm).not.toHaveBeenCalled();
    expect(within(dialog).getByText("The word does not match.")).toBeInTheDocument();

    await user.clear(within(dialog).getByLabelText(/type delete/i));
    await user.type(within(dialog).getByLabelText(/type delete/i), "DELETE");
    await user.click(within(dialog).getByRole("button", { name: "Delete" }));
    expect(onConfirm).toHaveBeenCalledTimes(1);
  });
});

describe("Badges", () => {
  it("always carry text, not colour only", () => {
    render(
      <>
        <StatusBadge status="TerminatedViolation" />
        <RiskBadge level="High" />
      </>,
    );
    expect(screen.getByText("Ended: rule violation")).toBeInTheDocument();
    expect(screen.getByText("High risk")).toBeInTheDocument();
  });
});

describe("Table", () => {
  type Row = { id: string; name: string };
  const rows: Row[] = [
    { id: "1", name: "Aigerim" },
    { id: "2", name: "Daniyar" },
  ];

  it("cycles sort asc → desc → none", () => {
    expect(nextSort(null, "name")).toEqual({ key: "name", direction: "asc" });
    expect(nextSort({ key: "name", direction: "asc" }, "name")).toEqual({ key: "name", direction: "desc" });
    expect(nextSort({ key: "name", direction: "desc" }, "name")).toBeNull();
  });

  it("selects all rows and shows the bulk bar", async () => {
    const user = userEvent.setup();
    const Harness = () => {
      const [selected, setSelected] = useState<Set<string>>(new Set());
      return (
        <Table
          caption="Students"
          columns={[{ key: "name", header: "Name", cell: (r: Row) => r.name }]}
          rows={rows}
          getRowId={(r) => r.id}
          selection={{ selected, onChange: setSelected, actions: <button type="button">Export</button> }}
        />
      );
    };
    render(<Harness />);
    await user.click(screen.getByRole("checkbox", { name: "Select all rows on this page" }));
    const bar = screen.getByRole("region", { name: "Actions for selected rows" });
    expect(bar).toHaveTextContent("2 selected");
    await user.click(within(bar).getByRole("button", { name: "Clear selection" }));
    expect(screen.queryByRole("region", { name: "Actions for selected rows" })).not.toBeInTheDocument();
  });

  it("shows the empty state", () => {
    render(<Table caption="Students" columns={[]} rows={[]} getRowId={(r: Row) => r.id} />);
    expect(screen.getByText("Nothing here yet")).toBeInTheDocument();
  });
});

describe("Pagination", () => {
  it("builds a window with gaps", () => {
    expect(pageWindow(1, 5)).toEqual([1, 2, 3, 4, 5]);
    expect(pageWindow(6, 16)).toEqual([1, "gap", 5, 6, 7, "gap", 16]);
  });

  it("marks the current page", () => {
    render(<Pagination page={2} pageSize={10} total={35} onPageChange={() => undefined} />);
    expect(screen.getByRole("button", { name: "Page 2" })).toHaveAttribute("aria-current", "page");
    expect(screen.getByText("11–20 of 35")).toBeInTheDocument();
  });
});

describe("FileDropzone", () => {
  it("validates extension and size", () => {
    const big = new File([new Uint8Array(11)], "q.pdf");
    expect(validateFile(big, [".pdf"], 10)).toBe("tooLarge");
    expect(validateFile(new File(["x"], "q.exe"), [".pdf"], 10)).toBe("wrongType");
    expect(validateFile(new File(["x"], "Q.PDF"), [".pdf"], 10)).toBeNull();
    expect(formatBytes(10 * 1024 * 1024)).toBe("10 MB");
  });

  it("rejects a wrong file type with a message", async () => {
    const user = userEvent.setup({ applyAccept: false });
    const onFile = vi.fn();
    const { container } = render(
      <FileDropzone label="File" accept={[".pdf"]} maxBytes={1024} file={null} onFile={onFile} />,
    );
    const input = container.querySelector<HTMLInputElement>("input[type=file]");
    if (!input) throw new Error("no input");
    await user.upload(input, new File(["x"], "virus.exe"));
    expect(onFile).not.toHaveBeenCalled();
    expect(screen.getByRole("alert")).toHaveTextContent("This file type is not allowed");
  });
});

describe("Combobox", () => {
  it("searches and selects with the keyboard", async () => {
    const user = userEvent.setup();
    const options: ComboOption[] = [
      { value: "1", label: "Aigerim Sadykova" },
      { value: "2", label: "Daniyar Omarov" },
    ];
    const Harness = () => {
      const [value, setValue] = useState<ComboOption | null>(null);
      return (
        <>
          <Combobox
            label="Student"
            value={value}
            onChange={setValue}
            debounceMs={0}
            search={async (q) => options.filter((o) => o.label.toLowerCase().includes(q.toLowerCase()))}
          />
          <output>{value?.label ?? "none"}</output>
        </>
      );
    };
    render(<Harness />);
    await user.type(screen.getByRole("combobox", { name: "Student" }), "dan");
    expect(await screen.findByRole("option", { name: "Daniyar Omarov" })).toBeInTheDocument();
    await user.keyboard("{Enter}");
    expect(screen.getByRole("status")).toHaveTextContent("Daniyar Omarov");
  });
});

describe("CountdownTimer", () => {
  it("uses the server offset and announces the last minute", () => {
    vi.useFakeTimers();
    const now = Date.now();
    // Client clock is 30 s ahead of the server: offset = −30 s.
    render(<CountdownTimer deadline={now + 60_000} serverOffsetMs={-30_000} />);
    expect(screen.getByText("1:30")).toBeInTheDocument();
    act(() => {
      vi.advanceTimersByTime(31_000);
    });
    expect(screen.getByText("0:59")).toBeInTheDocument();
    expect(screen.getByText("1 minute left")).toBeInTheDocument();
    vi.useRealTimers();
  });
});

describe("initials", () => {
  it("uses first letters, including Kazakh", () => {
    expect(initials("Әсел Қасымова")).toBe("ӘҚ");
    expect(initials("Timur")).toBe("TI");
  });
});
