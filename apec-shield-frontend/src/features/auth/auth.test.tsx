import { act, fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useState } from "react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { axe } from "vitest-axe";

import { ToastProvider } from "@/components/ui/Toast";
import { configureApi } from "@/lib/api";
import { i18n } from "@/lib/i18n";

import { CodeInput } from "./components/CodeInput";
import { LoginPage } from "./pages/LoginPage";

function problem(status: number, body: object, headers: Record<string, string> = {}) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "content-type": "application/problem+json", ...headers },
  });
}

function renderLogin(handler: (url: string, init: RequestInit) => Response) {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init: RequestInit = {}) => handler(url, init)),
  );
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(
    [
      { path: "/login", element: <LoginPage /> },
      { path: "/mfa", element: <p>MFA step</p> },
      { path: "/teacher/*", element: <p>Teacher home</p> },
    ],
    { initialEntries: ["/login?returnTo=%2Fteacher%2Ftests"] },
  );
  const view = render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <RouterProvider router={router} />
      </ToastProvider>
    </QueryClientProvider>,
  );
  return { ...view, router };
}

beforeEach(() => {
  document.cookie = "XSRF-TOKEN=t; path=/";
  configureApi({});
});

afterEach(async () => {
  vi.unstubAllGlobals();
  await act(() => i18n.changeLanguage("en"));
});

describe("LoginPage", () => {
  it("shows the generic credentials error and clears the password", async () => {
    const user = userEvent.setup();
    renderLogin((url) =>
      url.includes("/setup/status")
        ? new Response(JSON.stringify({ setupRequired: false }), { headers: { "content-type": "application/json" } })
        : problem(401, { code: "INVALID_CREDENTIALS" }),
    );
    await user.type(screen.getByLabelText(/^Login/), "a.sadykova");
    await user.type(screen.getByLabelText(/^Password/), "wrong-password");
    await user.click(screen.getByRole("button", { name: "Sign in" }));
    expect(await screen.findByText("The login or password is wrong.")).toBeInTheDocument();
    expect(screen.getByLabelText(/^Password/)).toHaveValue("");
  });

  it("goes to the MFA step and keeps returnTo", async () => {
    const user = userEvent.setup();
    const { router } = renderLogin((url) => {
      if (url.includes("/setup/status"))
        return new Response(JSON.stringify({ setupRequired: false }), {
          headers: { "content-type": "application/json" },
        });
      if (url.includes("/auth/csrf")) return new Response(null, { status: 204 });
      return new Response(JSON.stringify({ status: "MfaRequired" }), {
        headers: { "content-type": "application/json" },
      });
    });
    await user.type(screen.getByLabelText(/^Login/), "t.omarov");
    await user.type(screen.getByLabelText(/^Password/), "correct-horse-1");
    await user.click(screen.getByRole("button", { name: "Sign in" }));
    expect(await screen.findByText("MFA step")).toBeInTheDocument();
    expect(router.state.location.search).toBe("?returnTo=%2Fteacher%2Ftests");
  });

  it("counts down after a lockout (429) and disables the button", async () => {
    const user = userEvent.setup();
    renderLogin((url) =>
      url.includes("/setup/status")
        ? new Response(JSON.stringify({ setupRequired: false }), { headers: { "content-type": "application/json" } })
        : problem(429, { code: "LOGIN_RATE_LIMITED" }, { "Retry-After": "60" }),
    );
    await user.type(screen.getByLabelText(/^Login/), "x");
    await user.type(screen.getByLabelText(/^Password/), "y");
    await user.click(screen.getByRole("button", { name: "Sign in" }));
    expect(await screen.findByText(/Try again in 60 s/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Sign in" })).toBeDisabled();
  });

  it("re-renders in Kazakh and has no axe violations", async () => {
    const { container } = renderLogin(
      () => new Response(JSON.stringify({ setupRequired: true }), { headers: { "content-type": "application/json" } }),
    );
    expect(await screen.findByRole("link", { name: "Set up the administrator" })).toBeInTheDocument();
    await act(() => i18n.changeLanguage("kk"));
    expect(screen.getByLabelText(/^Құпиясөз/, { selector: "input" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Кіру" })).toBeInTheDocument();
    expect(await axe(container)).toHaveNoViolations();
  });
});

describe("CodeInput", () => {
  function Harness({ onComplete }: { onComplete: (code: string) => void }) {
    const [value, setValue] = useState("");
    return <CodeInput label="Code" value={value} onChange={setValue} onComplete={onComplete} />;
  }

  it("fills all cells on paste and auto-submits", () => {
    const onComplete = vi.fn();
    render(<Harness onComplete={onComplete} />);
    const first = screen.getByLabelText("Digit 1 of 6");
    fireEvent.paste(first, { clipboardData: { getData: () => "12 34-56" } });
    expect(onComplete).toHaveBeenCalledWith("123456");
    expect(screen.getByLabelText("Digit 6 of 6")).toHaveValue("6");
  });

  it("moves focus as digits are typed and back on Backspace", () => {
    // fireEvent, not user-event: user-event in jsdom does not reliably type into a selected
    // maxLength=1 input. Real typing is checked in the browser (/demo/auth).
    render(<Harness onComplete={() => undefined} />);
    const cell = (n: number) => screen.getByLabelText(`Digit ${n} of 6`);
    act(() => cell(1).focus());
    fireEvent.change(cell(1), { target: { value: "1" } });
    expect(cell(2)).toHaveFocus();
    fireEvent.change(cell(2), { target: { value: "2" } });
    expect(cell(3)).toHaveFocus();
    fireEvent.keyDown(cell(3), { key: "Backspace" });
    expect(cell(2)).toHaveFocus();
    expect(cell(2)).toHaveValue("");
    expect(cell(1)).toHaveValue("1");
  });

  it("spreads an autofilled code over the cells", () => {
    const onComplete = vi.fn();
    render(<Harness onComplete={onComplete} />);
    fireEvent.change(screen.getByLabelText("Digit 1 of 6"), { target: { value: "654321" } });
    expect(onComplete).toHaveBeenCalledWith("654321");
    expect(screen.getByLabelText("Digit 6 of 6")).toHaveValue("1");
  });
});
