import js from "@eslint/js";
import jsxA11y from "eslint-plugin-jsx-a11y";
import reactHooks from "eslint-plugin-react-hooks";
import globals from "globals";
import tseslint from "typescript-eslint";

export default tseslint.config(
  { ignores: ["dist", "node_modules", "coverage", "playwright-report", "test-results"] },
  {
    files: ["**/*.{ts,tsx}"],
    extends: [js.configs.recommended, ...tseslint.configs.recommended, jsxA11y.flatConfigs.recommended],
    languageOptions: { ecmaVersion: 2022, globals: globals.browser },
    plugins: { "react-hooks": reactHooks },
    rules: {
      "react-hooks/rules-of-hooks": "error",
      "react-hooks/exhaustive-deps": "warn",
      "no-eval": "error",
      "no-implied-eval": "error",
      "no-new-func": "error",
      "no-script-url": "error",
      // #02 XSS: raw HTML only through sanitizeRichText() in components/editor/RichTextEditor.tsx (allow-list below).
      "no-restricted-syntax": [
        "error",
        {
          selector: "JSXAttribute[name.name='dangerouslySetInnerHTML']",
          message: "Raw HTML only via <RichText> (sanitizeRichText).",
        },
        {
          selector: "AssignmentExpression[left.property.name=/^(innerHTML|outerHTML)$/]",
          message: "Do not assign innerHTML/outerHTML; render through React or <RichText>.",
        },
        {
          selector: "CallExpression[callee.property.name='insertAdjacentHTML']",
          message: "No insertAdjacentHTML.",
        },
        {
          selector:
            "JSXOpeningElement:has(JSXAttribute[name.name='target'][value.value='_blank']):not(:has(JSXAttribute[name.name='rel'][value.value='noopener noreferrer']))",
          message: 'target="_blank" needs rel="noopener noreferrer".',
        },
      ],
      "@typescript-eslint/no-unused-vars": ["error", { argsIgnorePattern: "^_", varsIgnorePattern: "^_" }],
      // #14: nothing sensitive in web storage. Only lib/preferences.ts may touch it (theme, language).
      "no-restricted-globals": [
        "error",
        { name: "localStorage", message: "Use lib/preferences.ts (theme/language only)." },
        { name: "sessionStorage", message: "No session storage in APEC Shield." },
        { name: "indexedDB", message: "No IndexedDB in APEC Shield." },
      ],
      "no-restricted-properties": [
        "error",
        { object: "window", property: "localStorage", message: "Use lib/preferences.ts (theme/language only)." },
        { object: "window", property: "sessionStorage", message: "No session storage in APEC Shield." },
      ],
    },
  },
  {
    // The one reviewed place that writes sanitised HTML (sanitizeRichText runs right before every write).
    files: ["src/components/editor/RichTextEditor.tsx"],
    rules: { "no-restricted-syntax": "off" },
  },
  {
    // e2e specs inspect web storage to prove it holds nothing sensitive.
    files: ["src/lib/preferences.ts", "src/**/*.test.{ts,tsx}", "src/test/**", "e2e/**"],
    rules: { "no-restricted-globals": "off", "no-restricted-properties": "off", "no-script-url": "off" },
  },
  {
    files: ["*.config.{js,ts}"],
    languageOptions: { globals: globals.node },
  },
);
