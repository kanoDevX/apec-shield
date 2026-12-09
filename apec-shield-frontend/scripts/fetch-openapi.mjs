// Downloads the OpenAPI document from a locally running backend (Development only) into
// openapi/v1.json. Then run `npm run gen:api` to regenerate src/lib/api-types.ts.
//
// TLS stays verified. The ASP.NET dev certificate is trusted through the OS store
// (`dotnet dev-certs https --trust`), which `npm run fetch:api` reads via `node --use-system-ca`.
// Elsewhere: export it (`dotnet dev-certs https --export-path .cert/aspnet-dev.pem --format Pem
// --no-password`) and set NODE_EXTRA_CA_CERTS=.cert/aspnet-dev.pem.
import { writeFileSync } from "node:fs";
import { resolve } from "node:path";

const base = process.env.API_URL ?? "https://localhost:7266";
const url = new URL("/openapi/v1.json", base);
if (!["localhost", "127.0.0.1", "[::1]"].includes(url.hostname)) {
  console.error("Refusing to fetch from a non-local host:", url.hostname);
  process.exit(1);
}

const response = await fetch(url);
if (!response.ok) {
  console.error(`HTTP ${response.status} from ${url}`);
  process.exit(1);
}
const out = resolve(import.meta.dirname, "../openapi/v1.json");
writeFileSync(out, `${JSON.stringify(await response.json(), null, 2)}\n`);
console.log(`Saved ${out}`);
