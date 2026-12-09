import { createBrowserRouter } from "react-router";

/** Prompt 01: only the design-system demo. Prompt 02 adds auth and role areas. */
export const router = createBrowserRouter([
  {
    path: "/",
    lazy: async () => ({ Component: (await import("@/features/demo/DemoPage")).DemoPage }),
  },
  {
    path: "/demo/auth",
    lazy: async () => ({ Component: (await import("@/features/demo/DemoAuthPage")).DemoAuthPage }),
  },
]);
