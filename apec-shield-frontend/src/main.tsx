import "./styles/fonts";
import "./styles/index.css";

import { StrictMode } from "react";
import { createRoot } from "react-dom/client";

import { App } from "./app/App";
import { ensureLanguage, initI18n } from "./lib/i18n";
import { setupMotion } from "./lib/motion/setup";
import { applyTheme } from "./lib/theme";

applyTheme();
const i18n = initI18n();
setupMotion();

// Only the user's language is fetched; render once its texts are there. English is the fallback, fetched after.
await ensureLanguage(currentLanguageOf(i18n.language));
if (i18n.language !== "en") void ensureLanguage("en").catch(() => undefined);

function currentLanguageOf(value: string): "en" | "ru" | "kk" {
  return value === "ru" || value === "kk" ? value : "en";
}

const root = document.getElementById("root");
if (!root) throw new Error("#root is missing in index.html");

createRoot(root).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
