import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { relative } from "node:path";
import { fileURLToPath, URL } from "node:url";

import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig, loadEnv, type Plugin } from "vite";

/**
 * Writes `build-report/chunks.json` (outside the served folder): which source modules ended up in which chunk.
 * `scripts/check-build.mjs` uses it for the role-separation and bundle-budget checks (prompt 08).
 */
function chunkReport(): Plugin {
  return {
    name: "apec-chunk-report",
    apply: "build",
    generateBundle(_options, bundle) {
      const root = process.cwd();
      const rel = (id: string) =>
        relative(root, id.split("?")[0] ?? id)
          .split("\\")
          .join("/");
      const chunks = Object.values(bundle)
        .filter((item) => item.type === "chunk")
        .map((chunk) => ({
          fileName: chunk.fileName,
          isEntry: chunk.isEntry,
          isDynamicEntry: chunk.isDynamicEntry,
          facade: chunk.facadeModuleId ? rel(chunk.facadeModuleId) : null,
          imports: chunk.imports,
          dynamicImports: chunk.dynamicImports,
          modules: Object.keys(chunk.modules).map(rel),
          sizes: Object.fromEntries(Object.entries(chunk.modules).map(([id, m]) => [rel(id), m.renderedLength])),
        }));
      mkdirSync("build-report", { recursive: true });
      writeFileSync("build-report/chunks.json", JSON.stringify({ chunks }, null, 2));
    },
  };
}

/**
 * Same-origin in dev and prod: the dev server proxies /api and /hubs to the ASP.NET Core API,
 * so the session cookies and the CSRF cookie just work and no CORS is needed.
 *
 * HTTPS in dev: put a local certificate in `.cert/` (gitignored), e.g.
 *   mkcert -install && mkcert -key-file .cert/dev-key.pem -cert-file .cert/dev-cert.pem localhost
 * or export the .NET one:
 *   dotnet dev-certs https --export-path .cert/dev-cert.pem --format Pem --no-password
 * Without a certificate the dev server runs on plain http (still proxied to the HTTPS API).
 */
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), "");
  const apiTarget = env.VITE_API_PROXY_TARGET || "https://localhost:7266";
  const outDir = env.APEC_BUILD_OUT_DIR || "../apec-shield-backend/src/ApecShield.Api/wwwroot";

  const certFile = ".cert/dev-cert.pem";
  const keyFile = ".cert/dev-key.pem";
  const https =
    existsSync(certFile) && existsSync(keyFile)
      ? { cert: readFileSync(certFile), key: readFileSync(keyFile) }
      : undefined;

  return {
    plugins: [react(), tailwindcss(), chunkReport()],
    resolve: {
      alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) },
    },
    server: {
      port: 5173,
      strictPort: true,
      https,
      proxy: {
        // `secure: false` only accepts the local dev certificate of the API in development.
        "/api": { target: apiTarget, changeOrigin: false, secure: false },
        "/hubs": { target: apiTarget, changeOrigin: false, secure: false, ws: true },
      },
    },
    build: {
      outDir,
      emptyOutDir: true,
      sourcemap: false,
      target: "es2022",
      assetsInlineLimit: 0, // keep everything as files: CSP allows 'self' only for fonts
      chunkSizeWarningLimit: 600,
    },
  };
});
