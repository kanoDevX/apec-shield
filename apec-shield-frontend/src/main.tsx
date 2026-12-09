import "./styles/fonts";
import "./styles/index.css";

import { StrictMode } from "react";
import { createRoot } from "react-dom/client";

import { App } from "./app/App";
import { initI18n } from "./lib/i18n";
import { setupMotion } from "./lib/motion/setup";
import { applyTheme } from "./lib/theme";

applyTheme();
initI18n();
setupMotion();

const root = document.getElementById("root");
if (!root) throw new Error("#root is missing in index.html");

createRoot(root).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
