import { describe, it } from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import worker from "../src/index.js";

const __dirname = path.dirname(fileURLToPath(import.meta.url));

const expectedRoutes = [
  { path: "/privacidade", lang: "pt-BR", mustInclude: "Política de privacidade" },
  { path: "/termos", lang: "pt-BR", mustInclude: "Termos de uso" },
  { path: "/termos-de-uso", lang: "pt-BR", mustInclude: "Termos de uso" },
  { path: "/suporte", lang: "pt-BR", mustInclude: "Suporte ao cliente" },
  { path: "/pt-BR/privacidade", lang: "pt-BR", mustInclude: "24 meses" },
  { path: "/pt-BR/termos-de-uso", lang: "pt-BR", mustInclude: "Klivfy Tecnologia e Consultoria em TI LTDA" },
  { path: "/pt-BR/suporte", lang: "pt-BR", mustInclude: "suporte@klivfy.com" },
  { path: "/en-US/privacidade", lang: "en-US", mustInclude: "24 months", mustNotInclude: "Política de privacidade" },
  { path: "/en-US/termos-de-uso", lang: "en-US", mustInclude: "Terms of Use", mustNotInclude: "Termos de uso" },
  { path: "/en-US/suporte", lang: "en-US", mustInclude: "Customer Support", mustNotInclude: "Suporte ao cliente" },
  { path: "/es-ES/privacidade", lang: "es-ES", mustInclude: "24 meses", mustNotInclude: "Política de privacidade" },
  { path: "/es-ES/termos-de-uso", lang: "es-ES", mustInclude: "Términos de uso", mustNotInclude: "Termos de uso" },
  { path: "/es-ES/suporte", lang: "es-ES", mustInclude: "Soporte al cliente", mustNotInclude: "Suporte ao cliente" },
];

describe("hosting/site", () => {
  for (const r of expectedRoutes) {
    it(`GET e HEAD ${r.path} -> 200 (${r.lang})`, async () => {
      const getResp = await worker.fetch(new Request(`https://klivfy.com${r.path}`));
      assert.equal(getResp.status, 200);
      assert.match(getResp.headers.get("content-type") || "", /text\/html/);
      assert.equal(getResp.headers.get("x-content-type-options"), "nosniff");
      const html = await getResp.text();
      assert.match(html, new RegExp(`<html lang="${r.lang}">`));
      assert.ok(html.includes(r.mustInclude), `${r.path} deveria conter "${r.mustInclude}"`);
      if (r.mustNotInclude) {
        assert.ok(!html.includes(r.mustNotInclude), `${r.path} nao deveria conter texto em outro idioma ("${r.mustNotInclude}")`);
      }

      const headResp = await worker.fetch(new Request(`https://klivfy.com${r.path}`, { method: "HEAD" }));
      assert.equal(headResp.status, 200);
      assert.equal(await headResp.text(), "");
    });
  }

  it("rota inexistente -> 404 e POST -> 405", async () => {
    const r404 = await worker.fetch(new Request("https://klivfy.com/nao-existe"));
    assert.equal(r404.status, 404);
    const r405 = await worker.fetch(new Request("https://klivfy.com/privacidade", { method: "POST" }));
    assert.equal(r405.status, 405);
  });

  it("wrangler.toml mantem observabilidade desligada", () => {
    const toml = fs.readFileSync(path.join(__dirname, "..", "wrangler.toml"), "utf8");
    assert.match(toml, /\[observability\]\s*enabled\s*=\s*false/);
    assert.match(toml, /\[observability\.traces\]\s*enabled\s*=\s*false/);
  });
});
