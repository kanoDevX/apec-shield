import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { createMemoryRouter, Outlet, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { axe } from "vitest-axe";

import { ToastProvider } from "@/components/ui/Toast";
import type { MeResponse } from "@/features/auth/api";
import { configureApi } from "@/lib/api";
import { i18n } from "@/lib/i18n";

import type { AdminUser } from "./api";
import { prettyJson } from "./audit/AuditPage";
import { ImportPage, templateCsv } from "./import/ImportPage";
import { UsersPage } from "./users/UsersPage";

const me: MeResponse = {
  user: {
    id: "a1",
    userName: "admin",
    fullName: "Сейтқали Әлия",
    role: "Admin",
    preferredLanguage: "en",
    mfaEnabled: true,
  } as MeResponse["user"],
  college: { name: "APEC", timeZone: "Asia/Almaty" },
  scope: "Full",
};

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });

function teacher(overrides: Partial<AdminUser> = {}): AdminUser {
  return {
    id: "t1",
    userName: "sarsenova.aigerim",
    fullName: "Сәрсенова Айгерім",
    role: "Teacher",
    preferredLanguage: "kk",
    isActive: true,
    isLockedOut: false,
    mfaEnabled: false,
    mustChangePassword: true,
    groupId: null,
    groupName: null,
    createdAt: "2026-12-01T05:00:00Z",
    lastLoginAt: null,
    ...overrides,
  };
}

function renderPage(page: ReactNode, path: string, handler: (url: string, init: RequestInit) => Response) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit = {}) => handler(url, init));
  vi.stubGlobal("fetch", fetchMock);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(
    [{ element: <Outlet context={me} />, children: [{ path: path.split("?")[0] ?? path, element: page }] }],
    { initialEntries: [path] },
  );
  const view = render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <RouterProvider router={router} />
      </ToastProvider>
    </QueryClientProvider>,
  );
  return { ...view, client, fetchMock };
}

beforeEach(() => {
  document.cookie = "XSRF-TOKEN=t; path=/";
  configureApi({});
});

afterEach(async () => {
  vi.unstubAllGlobals();
  await act(() => i18n.changeLanguage("en"));
});

describe("helpers", () => {
  it("builds a template the server accepts: first header contains 'name', BOM, ; for ru", () => {
    const labels = { fullName: "ФИО", group: "Группа", language: "Язык", minor: "Младше 18" };
    const ru = templateCsv("ru", labels);
    expect(ru.charCodeAt(0)).toBe(0xfeff);
    const header = ru.slice(1).split(";");
    expect(header).toHaveLength(4);
    expect(header[0]?.toLowerCase()).toContain("name");
    expect(templateCsv("en", labels).slice(1).trim()).toBe("FullName,Group,PreferredLanguage,IsMinor");
  });

  it("pretty-prints audit details and keeps invalid JSON as is", () => {
    expect(prettyJson('{"from":"a","to":"b"}')).toBe('{\n  "from": "a",\n  "to": "b"\n}');
    expect(prettyJson("not json")).toBe("not json");
    expect(prettyJson(null)).toBeNull();
  });
});

describe("UsersPage", () => {
  it("offers no way to create an Admin", async () => {
    const user = userEvent.setup();
    renderPage(<UsersPage />, "/admin/users", (url) =>
      url.includes("/admin/groups") ? json([]) : json({ items: [teacher()], page: 1, pageSize: 25, totalCount: 1 }),
    );
    await user.click(await screen.findByRole("button", { name: "Create teacher" }));
    const dialog = await screen.findByRole("dialog");
    const options = within(dialog)
      .getAllByRole("option")
      .map((o) => o.getAttribute("value"));
    expect(options).toContain("Teacher");
    expect(options).toContain("Student");
    expect(options).not.toContain("Admin");
  });

  it("shows the temporary password once and keeps it out of the query cache", async () => {
    const user = userEvent.setup();
    const created = { user: teacher(), temporaryPassword: "Tmp-9fQ2-xK7p" };
    const { client } = renderPage(<UsersPage />, "/admin/users?create=Teacher", (url, init) => {
      if (url.includes("/suggest-username")) return json({ userName: "sarsenova.aigerim" });
      if (url.includes("/admin/groups")) return json([]);
      if (url.endsWith("/admin/users") && init.method === "POST") return json(created, 201);
      return json({ items: [], page: 1, pageSize: 25, totalCount: 0 });
    });

    await user.type(await screen.findByLabelText(/^Full name/), "Сәрсенова Айгерім");
    await user.tab();
    await waitFor(() => expect(screen.getByLabelText(/^Login/)).toHaveValue("sarsenova.aigerim"));
    await user.click(screen.getByRole("button", { name: "Create account" }));

    // Panel + print-only slip.
    expect(await screen.findAllByText("Tmp-9fQ2-xK7p")).toHaveLength(2);
    expect(screen.getByText(/Shown only once/)).toBeInTheDocument();
    const cached = JSON.stringify(
      client
        .getQueryCache()
        .getAll()
        .map((q) => q.state.data),
    );
    expect(cached).not.toContain("Tmp-9fQ2-xK7p");
    const mutations = JSON.stringify(
      client
        .getMutationCache()
        .getAll()
        .map((m) => m.state.data),
    );
    expect(mutations).not.toContain("Tmp-9fQ2-xK7p");

    await user.click(screen.getByRole("button", { name: "I have saved it" }));
    await waitFor(() => expect(screen.queryAllByText("Tmp-9fQ2-xK7p")).toHaveLength(0));
  });

  it("renders in Kazakh without axe violations", async () => {
    await act(() => i18n.changeLanguage("kk"));
    const { container } = renderPage(<UsersPage />, "/admin/users", (url) =>
      url.includes("/admin/groups")
        ? json([])
        : json({ items: [teacher(), teacher({ id: "t2", isLockedOut: true })], page: 1, pageSize: 25, totalCount: 2 }),
    );
    expect(await screen.findAllByText("Сәрсенова Айгерім")).toHaveLength(2);
    expect(screen.getAllByText("Бұғатталған").length).toBeGreaterThanOrEqual(2); // filter option + badge
    expect(await axe(container)).toHaveNoViolations();
  });
});

describe("ImportPage", () => {
  it("shows exact row errors and blocks creation until the file is fixed", async () => {
    const user = userEvent.setup();
    renderPage(<ImportPage />, "/admin/users/import", (url) =>
      url.endsWith("/admin/students/import")
        ? json({
            importId: "i1",
            totalRows: 3,
            validRows: 2,
            newGroups: ["ТЭ-25-1"],
            rows: [
              {
                rowNumber: 2,
                fullName: "А Б",
                groupName: "ТЭ-25-1",
                preferredLanguage: "ru",
                suggestedUserName: "a.b",
                errors: [],
                isMinor: false,
              },
              {
                rowNumber: 3,
                fullName: "",
                groupName: null,
                preferredLanguage: "ru",
                suggestedUserName: "",
                errors: ["FULL_NAME_REQUIRED"],
                isMinor: false,
              },
              {
                rowNumber: 4,
                fullName: "В Г",
                groupName: null,
                preferredLanguage: "ru",
                suggestedUserName: "v.g",
                errors: [],
                isMinor: false,
              },
            ],
          })
        : json({}),
    );
    await user.click(screen.getByRole("button", { name: "I have the file" }));
    const input = document.querySelector<HTMLInputElement>('input[type="file"]');
    expect(input).not.toBeNull();
    await user.upload(input!, new File(["FullName\nА Б\n"], "students.csv", { type: "text/csv" }));
    await user.click(screen.getByRole("button", { name: "Check file" }));

    expect(await screen.findByText("Full name is missing.")).toBeInTheDocument();
    expect(screen.getByText(/1 row has errors/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Create \d+ student/ })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Upload another file" })).toBeInTheDocument();
  });
});
