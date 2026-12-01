/**
 * Receptores klivfy.com/notebookdoctor/{avaliacao|estatisticas}
 * Contrato: RECEPTORES.md — sem IP em log/KV (chave de rate-limit com hash SHA-256 por janela horária),
 * agregação imediata, 10 req/h por IP em cada rota e retenção automática de 24 meses para avaliações.
 */

export const MAX_BODY = 4096;
export const RATE_LIMIT_MAX_PER_HOUR = 10;
export const RATE_LIMIT_TTL_SECONDS = 3600;
export const RETENTION_AVALIACAO_TTL_SECONDS = 60 * 60 * 24 * 730; // 730 dias (~24 meses)

export const TOOLS = new Set([
  "limpeza", "limpeza-avancada", "duplicados", "atualizacoes", "drivers", "inicializacao",
  "servicos", "tarefas", "extensoes", "programas", "energia", "backup", "seguranca",
  "recuperacao", "desfragmentar", "registro", "ferramentas-do-windows", "apagar-de-vez", "app",
]);

const VERSAO_RE = /^[0-9]+(\.[0-9]+){1,3}$/;
const SEMANA_RE = /^20[0-9]{2}-W(0[1-9]|[1-4][0-9]|5[0-3])$/;
const IDIOMAS = new Set(["pt", "en", "es"]);
const WINDOWS = new Set(["10", "11"]);

export default {
  async fetch(request, env, ctx) {
    const url = new URL(request.url);
    const path = url.pathname.replace(/\/+$/, "");

    if (request.method === "OPTIONS") {
      return new Response(null, { status: 204 });
    }

    if (path === "/notebookdoctor/avaliacao" || path.endsWith("/notebookdoctor/avaliacao")) {
      return handle(request, env, ctx, "avaliacao");
    }
    if (path === "/notebookdoctor/estatisticas" || path.endsWith("/notebookdoctor/estatisticas")) {
      return handle(request, env, ctx, "estatisticas");
    }
    if (path === "/" || path === "/notebookdoctor") {
      return new Response("Notebook Doctor receptores", {
        status: 200,
        headers: { "content-type": "text/plain; charset=utf-8" },
      });
    }
    return new Response(null, { status: 404 });
  },
};

async function handle(request, env, ctx, kind) {
  if (request.method !== "POST") return new Response(null, { status: 405 });

  const ctype = (request.headers.get("content-type") || "").toLowerCase();
  if (!ctype.includes("application/json")) return new Response(null, { status: 415 });

  const len = Number(request.headers.get("content-length") || "0");
  if (len > MAX_BODY) return new Response(null, { status: 413 });

  const ip = clientIp(request);
  if (env?.STORE && ip) {
    const salt = typeof env.RATE_LIMIT_SALT === "string" && env.RATE_LIMIT_SALT.length > 0
      ? env.RATE_LIMIT_SALT
      : "nd-rl-v1";
    const limited = await rateLimit(env.STORE, kind, ip, salt);
    if (limited) return new Response(null, { status: 429 });
  }

  let text;
  try {
    text = await request.text();
  } catch {
    return new Response(null, { status: 400 });
  }
  if (new TextEncoder().encode(text).byteLength > MAX_BODY) {
    return new Response(null, { status: 413 });
  }

  let body;
  try {
    body = JSON.parse(text);
  } catch {
    return new Response(null, { status: 400 });
  }

  const err = kind === "avaliacao" ? validateAvaliacao(body) : validateEstatisticas(body);
  if (err) return new Response(null, { status: 400 });

  if (env?.STORE) {
    ctx.waitUntil(persist(env.STORE, kind, body));
  }
  return new Response(null, { status: 204 });
}

function clientIp(request) {
  return (request.headers.get("cf-connecting-ip") || "").trim();
}

async function rateLimitKey(kind, ip, salt, now = new Date()) {
  const hourBucket = now.toISOString().slice(0, 13); // AAAA-MM-DDTHH (UTC)
  const payload = new TextEncoder().encode(`${salt}:${hourBucket}:${kind}:${ip}`);
  const digest = await crypto.subtle.digest("SHA-256", payload);
  const hex = Array.from(new Uint8Array(digest), (b) => b.toString(16).padStart(2, "0")).join("");
  return `rl:${kind}:${hex.slice(0, 32)}`;
}

/** Limite de uso com TTL de 1h e hash horário: o IP em texto claro nunca entra em chave nem em valor do KV. */
async function rateLimit(kv, kind, ip, salt) {
  const key = await rateLimitKey(kind, ip, salt);
  const raw = await kv.get(key);
  const n = raw ? Number(raw) : 0;
  if (n >= RATE_LIMIT_MAX_PER_HOUR) return true;
  await kv.put(key, String(n + 1), { expirationTtl: RATE_LIMIT_TTL_SECONDS });
  return false;
}

async function persist(kv, kind, body) {
  if (kind === "avaliacao") {
    if (typeof body.comentario === "string" && body.comentario.length > 0) {
      const day = new Date().toISOString().slice(0, 10);
      const id = crypto.randomUUID();
      const row = {
        dia: day,
        versao: body.versao,
        idioma: body.idioma,
        nota: body.nota,
        comentario: body.comentario,
      };
      await kv.put(`avaliacao:${day}:${id}`, JSON.stringify(row), {
        expirationTtl: RETENTION_AVALIACAO_TTL_SECONDS,
      });
    }
    const aggKey = `agg:nota:${body.versao}:${body.idioma}:${body.nota}`;
    const prev = Number((await kv.get(aggKey)) || "0");
    await kv.put(aggKey, String(prev + 1));
    return;
  }

  for (const [tool, n] of Object.entries(body.usos || {})) {
    if (!TOOLS.has(tool) || !Number.isInteger(n) || n < 1) continue;
    const key = `agg:uso:${body.semana}:${body.versao}:${body.idioma}:${body.windows}:${tool}`;
    const prev = Number((await kv.get(key)) || "0");
    await kv.put(key, String(prev + n));
  }
  for (const [tool, n] of Object.entries(body.falhas || {})) {
    if (!TOOLS.has(tool) || !Number.isInteger(n) || n < 1) continue;
    const key = `agg:falha:${body.semana}:${body.versao}:${body.idioma}:${body.windows}:${tool}`;
    const prev = Number((await kv.get(key)) || "0");
    await kv.put(key, String(prev + n));
  }
}

function validateAvaliacao(b) {
  if (!b || typeof b !== "object" || Array.isArray(b)) return "tipo";
  const keys = Object.keys(b);
  for (const k of keys) {
    if (!["app", "versao", "idioma", "nota", "comentario"].includes(k)) return "extra";
  }
  if (b.app !== "NotebookDoctor") return "app";
  if (typeof b.versao !== "string" || b.versao.length > 20 || !VERSAO_RE.test(b.versao)) return "versao";
  if (!IDIOMAS.has(b.idioma)) return "idioma";
  if (!Number.isInteger(b.nota) || b.nota < 1 || b.nota > 5) return "nota";
  if ("comentario" in b) {
    if (typeof b.comentario !== "string" || b.comentario.length < 1 || b.comentario.length > 500) return "comentario";
  }
  return null;
}

function validateEstatisticas(b) {
  if (!b || typeof b !== "object" || Array.isArray(b)) return "tipo";
  const keys = Object.keys(b);
  for (const k of keys) {
    if (!["app", "versao", "idioma", "windows", "semana", "usos", "falhas"].includes(k)) return "extra";
  }
  if (b.app !== "NotebookDoctor") return "app";
  if (typeof b.versao !== "string" || b.versao.length > 20 || !VERSAO_RE.test(b.versao)) return "versao";
  if (!IDIOMAS.has(b.idioma)) return "idioma";
  if (!WINDOWS.has(b.windows)) return "windows";
  if (typeof b.semana !== "string" || !SEMANA_RE.test(b.semana)) return "semana";
  if (!isCounts(b.usos) || !isCounts(b.falhas)) return "contagens";
  return null;
}

function isCounts(obj) {
  if (!obj || typeof obj !== "object" || Array.isArray(obj)) return false;
  for (const [k, v] of Object.entries(obj)) {
    if (!TOOLS.has(k)) return false;
    if (!Number.isInteger(v) || v < 1 || v > 100000) return false;
  }
  return true;
}
