import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const siteRoot = path.resolve(__dirname, "..");
const checkOnly = process.argv.includes("--check");

const rootMirrors = [
  ["pt-BR/privacidade.html", "privacidade.html"],
  ["pt-BR/termos-de-uso.html", "termos-de-uso.html"],
  ["pt-BR/suporte.html", "suporte.html"],
];

const routes = {
  "/": "pt-BR/privacidade.html",
  "/privacidade": "pt-BR/privacidade.html",
  "/privacidade.html": "pt-BR/privacidade.html",
  "/termos": "pt-BR/termos-de-uso.html",
  "/termos-de-uso": "pt-BR/termos-de-uso.html",
  "/termos-de-uso.html": "pt-BR/termos-de-uso.html",
  "/suporte": "pt-BR/suporte.html",
  "/suporte.html": "pt-BR/suporte.html",
  "/pt-BR/privacidade": "pt-BR/privacidade.html",
  "/pt-BR/termos": "pt-BR/termos-de-uso.html",
  "/pt-BR/termos-de-uso": "pt-BR/termos-de-uso.html",
  "/pt-BR/suporte": "pt-BR/suporte.html",
  "/en-US/privacidade": "en-US/privacidade.html",
  "/en-US/termos": "en-US/termos-de-uso.html",
  "/en-US/termos-de-uso": "en-US/termos-de-uso.html",
  "/en-US/suporte": "en-US/suporte.html",
  "/es-ES/privacidade": "es-ES/privacidade.html",
  "/es-ES/termos": "es-ES/termos-de-uso.html",
  "/es-ES/termos-de-uso": "es-ES/termos-de-uso.html",
  "/es-ES/suporte": "es-ES/suporte.html",
};

const pages = {};
for (const [route, relPath] of Object.entries(routes)) {
  pages[route] = fs.readFileSync(path.join(siteRoot, relPath), "utf8").replace(/\r\n/g, "\n");
}

const workerSource = `// Gerado por scripts/build.mjs — nao edite manualmente; edite os arquivos HTML em pt-BR/, en-US/ e es-ES/.
export const PAGES = ${JSON.stringify(pages, null, 2)};

const HEADERS = {
  "content-type": "text/html; charset=utf-8",
  "cache-control": "public, max-age=300",
  "x-content-type-options": "nosniff",
  "referrer-policy": "no-referrer",
};

export default {
  async fetch(request) {
    if (request.method !== "GET" && request.method !== "HEAD") {
      return new Response(null, { status: 405 });
    }
    const url = new URL(request.url);
    const cleanPath = url.pathname.replace(/\\/+$/, "") || "/";
    const html = PAGES[cleanPath] || PAGES[cleanPath + ".html"];
    if (!html) {
      return new Response("Not found", {
        status: 404,
        headers: { "content-type": "text/plain; charset=utf-8", "x-content-type-options": "nosniff" },
      });
    }
    return new Response(request.method === "HEAD" ? null : html, {
      status: 200,
      headers: HEADERS,
    });
  },
};
`;

let drift = false;

for (const [srcRel, dstRel] of rootMirrors) {
  const expected = fs.readFileSync(path.join(siteRoot, srcRel), "utf8").replace(/\r\n/g, "\n");
  const dstPath = path.join(siteRoot, dstRel);
  const current = fs.existsSync(dstPath) ? fs.readFileSync(dstPath, "utf8").replace(/\r\n/g, "\n") : "";
  if (current !== expected) {
    if (checkOnly) {
      console.error(`Fora de sincronia: ${dstRel} difere de ${srcRel}`);
      drift = true;
    } else {
      fs.writeFileSync(dstPath, expected, "utf8");
    }
  }
}

const workerPath = path.join(siteRoot, "src", "index.js");
const existingWorker = fs.existsSync(workerPath) ? fs.readFileSync(workerPath, "utf8").replace(/\r\n/g, "\n") : "";
if (existingWorker !== workerSource) {
  if (checkOnly) {
    console.error("Fora de sincronia: hosting/site/src/index.js precisa ser regerado (node hosting/site/scripts/build.mjs)");
    drift = true;
  } else {
    fs.mkdirSync(path.dirname(workerPath), { recursive: true });
    fs.writeFileSync(workerPath, workerSource, "utf8");
  }
}

if (drift) process.exit(1);
if (!checkOnly) console.log("hosting/site sincronizado e src/index.js gerado com sucesso.");
