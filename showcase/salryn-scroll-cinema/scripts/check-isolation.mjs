// Offline, source-only defense-in-depth scan; not a substitute for browser network monitoring.
import { readdir, readFile } from "node:fs/promises";
import { join, relative } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("../src/", import.meta.url));
const files = [];
async function walk(folder) {
  for (const entry of await readdir(folder, { withFileTypes: true })) {
    const child = join(folder, entry.name);
    if (entry.isDirectory()) await walk(child);
    else if (/\.(tsx?|jsx?|mjs|css)$/.test(entry.name)) files.push(child);
  }
}
await walk(root);
const forbidden = [
  { name:"network fetch", expression:/\bfetch\s*\(/ },
  { name:"WebSocket", expression:/\bWebSocket\s*\(/ },
  { name:"EventSource", expression:/\bEventSource\s*\(/ },
  { name:"XHR", expression:/\bXMLHttpRequest\b/ },
  { name:"beacon", expression:/\bsendBeacon\s*\(/ },
  { name:"external HTTP script URL", expression:/\bimport\s*\(\s*["']https?:\/\// },
  { name:"Salryn API client import", expression:/\bfrom\s*["'][^"']*\/api\// },
  { name:"API request path", expression:/\b\/api\/(checkout|shift|license|session|products|inventory|users|backup)\b/ },
];
const violations = [];
for (const file of files) {
  const contents = await readFile(file, "utf8");
  for (const item of forbidden) if (item.expression.test(contents)) {
    violations.push(relative(root, file) + " :: " + item.name);
  }
}
if (violations.length) {
  console.error("Network/API isolation gate failed:\n" + violations.join("\n"));
  process.exitCode = 1;
} else {
  console.log("Network/API isolation static scan PASS (" + files.length + " source files).");
}
