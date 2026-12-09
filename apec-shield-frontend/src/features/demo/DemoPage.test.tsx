import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { axe } from "vitest-axe";

import { renderWithProviders } from "@/test/render";

import { DemoAuthPage } from "./DemoAuthPage";
import { DemoPage } from "./DemoPage";

describe("Design-system demo", () => {
  it("has no axe violations on each tab", async () => {
    const user = userEvent.setup();
    const { container } = renderWithProviders(<DemoPage />);
    expect(await axe(container)).toHaveNoViolations();

    await user.click(screen.getByRole("tab", { name: /data/i }));
    expect(await axe(container)).toHaveNoViolations();

    await user.click(screen.getByRole("tab", { name: /feedback/i }));
    expect(await axe(container)).toHaveNoViolations();
  });

  it("auth layout has no axe violations", async () => {
    const { container } = renderWithProviders(<DemoAuthPage />);
    expect(await axe(container)).toHaveNoViolations();
  });
});
