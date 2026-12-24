import { describe, it } from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import worker, {
  TOOLS,
  RETENTION_AVALIACAO_TTL_SECONDS,
  RATE_LIMIT_TTL_SECONDS,
  LimiteDeEnvios,
  VERCEL_HEADER,
  ipBucket,
  isoWeek,
  MAX_CONTAGEM_SOMADA,
} from "../src/receptores.js";
import * as entry from "../src/index.js";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(__dirname, "../../..");

function req(routePath, body, headers = {}) {
  return new Request(`https://example.test${routePath}`, {
    method: "POST",
    headers: { "content-type": "application/json", ...headers },
    body: typeof body === "string" ? body : JSON.stringify(body),
  });
}

function createMemoryKv() {
  const map = new Map();
  const optionsByKey = new Map();
  return {
    map,
    optionsByKey,
    async get(key) {
      return map.has(key) ? map.get(key) : null;
    },
    async put(key, value, options) {
      map.set(key, String(value));
      optionsByKey.set(key, options || {});
    },
  };
}

/** Durable Objects de mentira: um objeto por nome, com o armazenamento dele. */
function createLimiter() {
  const objects = new Map();
  return {
    objects,
    idFromName: (name) => name,
    get(name) {
      if (!objects.has(name)) {
        const data = new Map();
        const storage = {
          data,
          alarmAt: null,
          async get(key) { return data.get(key); },
          async put(key, value) { data.set(key, value); },
          async setAlarm(at) { this.alarmAt = at; },
          async deleteAll() { data.clear(); },
        };
        objects.set(name, { storage, counter: new LimiteDeEnvios({ storage }) });
      }
      return objects.get(name).counter;
    },
  };
}

function createCtx() {
  const pending = [];
  return {
    waitUntil(promise) {
      pending.push(promise);
    },
    async flush() {
      await Promise.all(pending);
    },
  };
}

const statelessEnv = { STORE: null };
const SEMANA = isoWeek(new Date());

describe("receptores", () => {
  it("avaliacao valida -> 204", async () => {
    const r = await worker.fetch(req("/notebookdoctor/avaliacao", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", nota: 4, comentario: "Gostei",
    }), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 204);
  });

  it("nota fora da faixa -> 400", async () => {
    const r = await worker.fetch(req("/notebookdoctor/avaliacao", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", nota: 6,
    }), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 400);
  });

  it("campo estranho em estatisticas -> 400", async () => {
    const r = await worker.fetch(req("/notebookdoctor/estatisticas", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", windows: "11",
      semana: SEMANA, usos: {}, falhas: {}, id: "x",
    }), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 400);
  });

  it("ferramenta fora da lista -> 400", async () => {
    const r = await worker.fetch(req("/notebookdoctor/estatisticas", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", windows: "11",
      semana: SEMANA, usos: { "chrome.exe": 3 }, falhas: {},
    }), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 400);
  });

  it("estatistica valida -> 204", async () => {
    const r = await worker.fetch(req("/notebookdoctor/estatisticas", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "es", windows: "10",
      semana: SEMANA, usos: { limpeza: 2 }, falhas: {},
    }), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 204);
  });

  it("semana ISO confere nas viradas de ano", () => {
    for (const [dia, semana] of [["2026-01-01", "2026-W01"], ["2026-12-31", "2026-W53"], ["2027-01-03", "2026-W53"], ["2027-01-04", "2027-W01"], ["2024-12-30", "2025-W01"]]) {
      assert.equal(isoWeek(new Date(`${dia}T12:00:00Z`)), semana, dia);
    }
  });

  it("só a semana atual e as vizinhas entram", async () => {
    const status = async (dias) => (await worker.fetch(req("/notebookdoctor/estatisticas", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", windows: "11",
      semana: isoWeek(new Date(Date.now() + dias * 86400000)), usos: {}, falhas: {},
    }), statelessEnv, { waitUntil() {} })).status;
    for (const dias of [-7, 0, 7]) assert.equal(await status(dias), 204, `${dias}`);
    for (const dias of [-21, 21]) assert.equal(await status(dias), 400, `${dias}`);
  });

  it("contagem acima do teto entra com o valor do teto", async () => {
    const kv = createMemoryKv();
    const ctx = createCtx();
    const r = await worker.fetch(req("/notebookdoctor/estatisticas", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", windows: "11",
      semana: SEMANA, usos: { limpeza: 100000 }, falhas: { app: 3 },
    }), { STORE: kv }, ctx);
    await ctx.flush();
    assert.equal(r.status, 204);
    assert.equal(kv.map.get(`agg:uso:${SEMANA}:1.1.0:pt:11:limpeza`), String(MAX_CONTAGEM_SOMADA));
    assert.equal(kv.map.get(`agg:falha:${SEMANA}:1.1.0:pt:11:app`), "3");
  });

  it("corpo grande sem Content-Length para de ser lido no limite -> 413", async () => {
    let pulls = 0;
    let cancelled = false;
    const body = new ReadableStream({
      pull(c) { pulls++; c.enqueue(new Uint8Array(1024)); if (pulls > 100) c.close(); },
      cancel() { cancelled = true; },
    });
    const r = await worker.fetch(new Request("https://example.test/notebookdoctor/avaliacao", {
      method: "POST", headers: { "content-type": "application/json" }, body, duplex: "half",
    }), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 413);
    assert.ok(cancelled);
    assert.ok(pulls < 10, `${pulls}`);
  });

  it("content-type errado -> 415", async () => {
    const r = await worker.fetch(new Request("https://example.test/notebookdoctor/avaliacao", {
      method: "POST",
      headers: { "content-type": "text/plain" },
      body: "{}",
    }), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 415);
  });

  it("corpo acima de 4 KB -> 413", async () => {
    const big = JSON.stringify({
      app: "NotebookDoctor",
      versao: "1.1.0",
      idioma: "pt",
      nota: 5,
      comentario: "x".repeat(4200),
    });
    const r = await worker.fetch(req("/notebookdoctor/avaliacao", big), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 413);
  });

  it("GET -> 405", async () => {
    const r = await worker.fetch(new Request("https://example.test/notebookdoctor/avaliacao", { method: "GET" }), statelessEnv, { waitUntil() {} });
    assert.equal(r.status, 405);
  });

  it("lista TOOLS do Worker bate exatamente com specs/receptores/estatisticas.schema.json", () => {
    const schemaPath = path.join(repoRoot, "specs", "receptores", "estatisticas.schema.json");
    const schema = JSON.parse(fs.readFileSync(schemaPath, "utf8"));
    const expected = new Set(schema.$defs.contagens.propertyNames.enum);
    assert.deepEqual([...TOOLS].sort(), [...expected].sort());
  });

  it("a entrada do Worker só exporta o handler e a classe do limite, porque o Cloudflare recusa constantes", () => {
    assert.deepEqual(Object.keys(entry).sort(), ["LimiteDeEnvios", "default"]);
    assert.equal(entry.LimiteDeEnvios, LimiteDeEnvios);
    assert.equal(entry.default, worker);
  });

  it("wrangler.toml mantem observabilidade desligada e preview_id separado de producao", () => {
    const toml = fs.readFileSync(path.join(__dirname, "..", "wrangler.toml"), "utf8");
    assert.match(toml, /\[observability\]\s*enabled\s*=\s*false/);
    assert.match(toml, /\[observability\.traces\]\s*enabled\s*=\s*false/);
    const idMatch = toml.match(/^\s*id\s*=\s*"([^"]+)"/m);
    const previewMatch = toml.match(/^\s*preview_id\s*=\s*"([^"]+)"/m);
    assert.ok(idMatch && previewMatch, "id e preview_id precisam existir");
    assert.notEqual(idMatch[1], previewMatch[1], "preview_id nao pode apontar para o KV de producao");
  });

  it("o 11º envio na mesma hora recebe 429, e o IP não aparece em lugar nenhum", async () => {
    const env = { STORE: createMemoryKv(), LIMITE: createLimiter(), RATE_LIMIT_SALT: "teste-sal-fixo" };
    const testIp = "203.0.113.77";
    const send = async () => {
      const ctx = createCtx();
      const r = await worker.fetch(req("/notebookdoctor/avaliacao", {
        app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", nota: 5,
      }, { "cf-connecting-ip": testIp }), env, ctx);
      await ctx.flush();
      return r.status;
    };
    for (let i = 0; i < 10; i++) assert.equal(await send(), 204);
    assert.equal(await send(), 429);

    assert.equal(env.LIMITE.objects.size, 1);
    const [[name, { storage }]] = env.LIMITE.objects;
    assert.match(name, /^rl:avaliacao:[0-9a-f]{32}$/);
    assert.deepEqual([...storage.data], [["n", 10]]);
    assert.ok(![...env.STORE.map].flat().join(" ").includes(testIp));
  });

  it("o contador se apaga em 1 hora, sem adiar o prazo a cada envio", async () => {
    const limiter = createLimiter();
    const counter = limiter.get("rl:avaliacao:x");
    const before = Date.now();
    await counter.fetch();
    const { storage } = limiter.objects.get("rl:avaliacao:x");
    const alarmAt = storage.alarmAt;
    assert.ok(alarmAt >= before + RATE_LIMIT_TTL_SECONDS * 1000 && alarmAt <= Date.now() + RATE_LIMIT_TTL_SECONDS * 1000);
    storage.alarmAt = null;
    await counter.fetch();
    assert.equal(storage.alarmAt, null);
    await counter.alarm();
    assert.equal(storage.data.size, 0);
  });

  it("wrangler.toml liga o limite de envios e cria a classe dele", () => {
    const toml = fs.readFileSync(path.join(__dirname, "..", "wrangler.toml"), "utf8");
    assert.match(toml, /\[\[durable_objects\.bindings\]\]\s*name = "LIMITE"\s*class_name = "LimiteDeEnvios"/);
    assert.match(toml, /new_sqlite_classes = \["LimiteDeEnvios"\]/);
  });

  it("avaliacao com comentario expira em 24 meses, sem comentario so agrega, e estatistica so grava contadores", async () => {
    const kv = createMemoryKv();
    const env = { STORE: kv };

    // 1. Avaliação com comentário -> linha com TTL de 24 meses + agregado
    const ctx1 = createCtx();
    await worker.fetch(req("/notebookdoctor/avaliacao", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", nota: 5, comentario: "Excelente!",
    }), env, ctx1);
    await ctx1.flush();

    const commentKeys = [...kv.map.keys()].filter((k) => k.startsWith("avaliacao:"));
    assert.equal(commentKeys.length, 1);
    assert.equal(kv.optionsByKey.get(commentKeys[0])?.expirationTtl, RETENTION_AVALIACAO_TTL_SECONDS);
    assert.equal(kv.map.get("agg:nota:1.1.0:pt:5"), "1");

    // 2. Avaliação sem comentário -> só incrementa o agregado
    const ctx2 = createCtx();
    await worker.fetch(req("/notebookdoctor/avaliacao", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", nota: 5,
    }), env, ctx2);
    await ctx2.flush();

    assert.equal([...kv.map.keys()].filter((k) => k.startsWith("avaliacao:")).length, 1);
    assert.equal(kv.map.get("agg:nota:1.1.0:pt:5"), "2");

    // 3. Estatística -> apenas chaves agregadas agg:uso e agg:falha
    const ctx3 = createCtx();
    await worker.fetch(req("/notebookdoctor/estatisticas", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", windows: "11",
      semana: SEMANA, usos: { limpeza: 4 }, falhas: { app: 1 },
    }), env, ctx3);
    await ctx3.flush();

    assert.equal(kv.map.get(`agg:uso:${SEMANA}:1.1.0:pt:11:limpeza`), "4");
    assert.equal(kv.map.get(`agg:falha:${SEMANA}:1.1.0:pt:11:app`), "1");
  });

  it("persistencia D1 soma contadores de forma atomica sob concorrencia e expurga comentarios vencidos", async () => {
    const comments = new Map();
    const ratingAgg = new Map();
    const statsAgg = new Map();

    // Semeia um comentário já vencido (2024-01-01) para provar o expurgo automático
    comments.set("antigo", { id: "antigo", dia: "2024-01-01", expira_em: "2025-12-31", comentario: "Antigo" });

    const mockDb = {
      prepare(sql) {
        return {
          bind(...args) {
            return { sql, args };
          },
        };
      },
      async batch(statements) {
        for (const { sql, args } of statements) {
          if (sql.startsWith("DELETE FROM avaliacoes_comentarios")) {
            const today = args[0];
            for (const [k, row] of comments.entries()) {
              if (row.expira_em < today) comments.delete(k);
            }
          } else if (sql.startsWith("INSERT INTO avaliacoes_comentarios")) {
            const [id, dia, versao, idioma, nota, comentario, expira_em] = args;
            comments.set(id, { id, dia, versao, idioma, nota, comentario, expira_em });
          } else if (sql.startsWith("INSERT INTO avaliacoes_agregadas")) {
            const [versao, idioma, nota] = args;
            const key = `${versao}:${idioma}:${nota}`;
            ratingAgg.set(key, (ratingAgg.get(key) || 0) + 1);
          } else if (sql.startsWith("INSERT INTO estatisticas_agregadas")) {
            const [semana, versao, idioma, windows, ferramenta, tipo, total] = args;
            const key = `${semana}:${versao}:${idioma}:${windows}:${ferramenta}:${tipo}`;
            statsAgg.set(key, (statsAgg.get(key) || 0) + total);
          } else {
            assert.fail(`SQL inesperado: ${sql}`);
          }
        }
      },
    };

    const env = { DB: mockDb, STORE: null };

    // 25 envios concorrentes simultâneos: nenhum incremento se perde
    const ctxs = Array.from({ length: 25 }, () => createCtx());
    const responses = await Promise.all(ctxs.map((ctx) =>
      worker.fetch(req("/notebookdoctor/estatisticas", {
        app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", windows: "11",
        semana: SEMANA, usos: { limpeza: 2, soneca: undefined }, falhas: { app: 1 },
      }), env, ctx)
    ));
    await Promise.all(ctxs.map((c) => c.flush()));

    assert.ok(responses.every((r) => r.status === 204));
    assert.equal(statsAgg.get(`${SEMANA}:1.1.0:pt:11:limpeza:uso`), 50);
    assert.equal(statsAgg.get(`${SEMANA}:1.1.0:pt:11:app:falha`), 25);

    // Envio de avaliação em D1 remove o comentário vencido e grava o novo + agregado
    const evalCtx = createCtx();
    const rEval = await worker.fetch(req("/notebookdoctor/avaliacao", {
      app: "NotebookDoctor", versao: "1.1.0", idioma: "en", nota: 5, comentario: "Great tool",
    }), env, evalCtx);
    await evalCtx.flush();

    assert.equal(rEval.status, 204);
    assert.equal(comments.has("antigo"), false, "comentario vencido deveria ter sido expurgado");
    assert.equal(comments.size, 1);
    assert.equal(ratingAgg.get("1.1.0:en:5"), 1);
  });

  it("schema.sql declara as tres tabelas sem coluna de IP", () => {
    const sql = fs.readFileSync(path.join(__dirname, "..", "schema.sql"), "utf8");
    const ddl = sql.replace(/--.*$/gm, "");
    assert.match(ddl, /CREATE TABLE IF NOT EXISTS avaliacoes_comentarios/);
    assert.match(ddl, /CREATE TABLE IF NOT EXISTS avaliacoes_agregadas/);
    assert.match(ddl, /CREATE TABLE IF NOT EXISTS estatisticas_agregadas/);
    assert.doesNotMatch(ddl, /\bip\b/i);
  });

  it("só aceita o tipo JSON exato e recusa envio de página da web", async () => {
    const body = { app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", nota: 4 };
    const status = async (h) => (await worker.fetch(req("/notebookdoctor/avaliacao", body, h), statelessEnv, { waitUntil() {} })).status;
    assert.equal(await status({ "content-type": "text/plain;x=application/json" }), 415);
    assert.equal(await status({ "content-type": "application/json; charset=utf-8" }), 204);
    assert.equal(await status({ origin: "https://exemplo.test" }), 403);
  });

  it("limite de uso vale para o bloco /64 do IPv6", async () => {
    assert.equal(ipBucket("2001:db8:1:2::1"), ipBucket("2001:0db8:0001:0002:ffff:ffff:ffff:ffff"));
    assert.notEqual(ipBucket("2001:db8:1:2::1"), ipBucket("2001:db8:1:3::1"));
    assert.equal(ipBucket("2001:db8::1"), "2001:db8:0:0::/64");
    assert.equal(ipBucket("203.0.113.7"), "203.0.113.7");
    const env = { LIMITE: createLimiter() };
    const ctx = createCtx();
    let last;
    for (let i = 1; i <= 11; i++) {
      last = await worker.fetch(req("/notebookdoctor/avaliacao", { app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", nota: 4 },
        { "cf-connecting-ip": `2001:db8:1:2::${i}` }), env, ctx);
    }
    assert.equal(last.status, 429);
  });

  describe("envios encaminhados pela Vercel", () => {
    const secret = "segredo-de-teste";
    const vercelIp = "198.51.100.10";
    const body = { app: "NotebookDoctor", versao: "1.1.0", idioma: "pt", nota: 4 };
    const send = async (env, headers) => {
      const ctx = createCtx();
      const r = await worker.fetch(req("/notebookdoctor/avaliacao", body, { "cf-connecting-ip": vercelIp, ...headers }), env, ctx);
      await ctx.flush();
      return r.status;
    };

    it("com o segredo, o limite vale para cada pessoa e não para o IP da Vercel", async () => {
      const limiter = createLimiter();
      const env = { LIMITE: limiter, VERCEL_SECRET: secret };
      const from = (ip) => ({ [VERCEL_HEADER]: secret, "x-forwarded-for": `${ip}, ${vercelIp}` });
      for (let i = 0; i < 10; i++) assert.equal(await send(env, from("203.0.113.1")), 204);
      assert.equal(await send(env, from("203.0.113.1")), 429);
      assert.equal(await send(env, from("203.0.113.2")), 204);
      assert.equal(limiter.objects.size, 2);
      assert.doesNotMatch([...limiter.objects.keys()].join(" "), /203\.0\.113|198\.51\.100/);
    });

    it("o mesmo IP cai no mesmo limite pelo klivfy.com e direto no workers.dev", async () => {
      const limiter = createLimiter();
      const env = { LIMITE: limiter, VERCEL_SECRET: secret };
      await send(env, { [VERCEL_HEADER]: secret, "x-forwarded-for": "203.0.113.1" });
      await send(env, { "cf-connecting-ip": "203.0.113.1" });
      assert.equal(limiter.objects.size, 1);
    });

    for (const [name, env, header] of [
      ["sem o cabeçalho", { VERCEL_SECRET: secret }, {}],
      ["com o segredo errado", { VERCEL_SECRET: secret }, { [VERCEL_HEADER]: "outro" }],
      ["sem segredo no Worker", {}, { [VERCEL_HEADER]: "" }],
      ["com segredo vazio no Worker", { VERCEL_SECRET: " " }, { [VERCEL_HEADER]: " " }],
    ]) {
      it(`${name}, trocar o X-Forwarded-For não foge do limite`, async () => {
        const limiter = createLimiter();
        let last;
        for (let i = 1; i <= 11; i++) last = await send({ ...env, LIMITE: limiter }, { ...header, "x-forwarded-for": `203.0.113.${i}` });
        assert.equal(last, 429);
        assert.equal(limiter.objects.size, 1);
      });
    }

    it("com o segredo e sem X-Forwarded-For, usa o IP da conexão", async () => {
      const limiter = createLimiter();
      const env = { LIMITE: limiter, VERCEL_SECRET: secret };
      let last;
      for (let i = 1; i <= 11; i++) last = await send(env, { [VERCEL_HEADER]: secret });
      assert.equal(last, 429);
    });
  });
});
