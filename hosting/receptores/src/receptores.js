/**
 * Receptores klivfy.com/notebookdoctor/{avaliacao|estatisticas}
 * Contrato: RECEPTORES.md — sem IP em log nem em banco (limite de envios em Durable Object, achado por hash SHA-256 horário),
 * agregação atômica via Cloudflare D1 (com reserva em KV enquanto D1 não estiver ligado),
 * 10 req/h por IP em cada rota e retenção automática de 24 meses para comentários.
 */

export const MAX_BODY = 4096;
export const RATE_LIMIT_MAX_PER_HOUR = 10;
export const RATE_LIMIT_TTL_SECONDS = 3600;
/** Teto de cada contagem somada por envio. Acima disso o envio é aceito e entra com este valor. */
export const MAX_CONTAGEM_SOMADA = 1000;
export const RETENTION_DAYS = 730; // ~24 meses
export const RETENTION_AVALIACAO_TTL_SECONDS = 60 * 60 * 24 * RETENTION_DAYS;
/** Cabeçalho com o segredo que a regra da Vercel acrescenta ao encaminhar o klivfy.com para cá (LEIA-ME.md). */
export const VERCEL_HEADER = "x-notebookdoctor-origem";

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
  if (ctype.split(";")[0].trim() !== "application/json") return new Response(null, { status: 415 });

  // O app não manda Origin; navegadores mandam em todo POST. Nenhuma página da web tem por que enviar para cá.
  if (request.headers.has("origin")) return new Response(null, { status: 403 });

  const len = Number(request.headers.get("content-length") || "0");
  if (len > MAX_BODY) return new Response(null, { status: 413 });

  const ip = await clientIp(request, env);
  if (env?.LIMITE && ip) {
    const salt = typeof env.RATE_LIMIT_SALT === "string" && env.RATE_LIMIT_SALT.length > 0
      ? env.RATE_LIMIT_SALT
      : "nd-rl-v1";
    const limited = await rateLimit(env.LIMITE, kind, ip, salt);
    if (limited) return new Response(null, { status: 429 });
  }

  let text;
  try {
    text = await readText(request, MAX_BODY);
  } catch {
    return new Response(null, { status: 400 });
  }
  if (text === null) return new Response(null, { status: 413 });

  let body;
  try {
    body = JSON.parse(text);
  } catch {
    return new Response(null, { status: 400 });
  }

  const err = kind === "avaliacao" ? validateAvaliacao(body) : validateEstatisticas(body);
  if (err) return new Response(null, { status: 400 });
  if (kind === "estatisticas") {
    capCounts(body.usos);
    capCounts(body.falhas);
  }

  if (env?.DB) {
    ctx.waitUntil(persistD1(env.DB, kind, body));
  } else if (env?.STORE) {
    ctx.waitUntil(persistKv(env.STORE, kind, body));
  }
  return new Response(null, { status: 204 });
}

/** Lê o corpo aos pedaços e desiste (null) assim que passa do limite, mesmo sem Content-Length. */
async function readText(request, max) {
  if (!request.body) return "";
  const reader = request.body.getReader();
  const chunks = [];
  let size = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) return new Blob(chunks).text();
    size += value.byteLength;
    if (size > max) {
      await reader.cancel();
      return null;
    }
    chunks.push(value);
  }
}

/** Semana ISO 8601 (AAAA-Www) em UTC. */
export function isoWeek(date) {
  const d = new Date(Date.UTC(date.getUTCFullYear(), date.getUTCMonth(), date.getUTCDate()));
  d.setUTCDate(d.getUTCDate() + 4 - (d.getUTCDay() || 7)); // a quinta-feira define o ano da semana
  const week = Math.ceil(((d - Date.UTC(d.getUTCFullYear(), 0, 1)) / 86400000 + 1) / 7);
  return `${d.getUTCFullYear()}-W${String(week).padStart(2, "0")}`;
}

/** O app manda a semana do próprio envio; as vizinhas cobrem fuso e relógio um pouco errado. */
function isRecentWeek(semana, now = new Date()) {
  return [-7, 0, 7].some((days) => isoWeek(new Date(now.getTime() + days * 86400000)) === semana);
}

function capCounts(counts) {
  for (const k of Object.keys(counts)) counts[k] = Math.min(counts[k], MAX_CONTAGEM_SOMADA);
}

/**
 * Pelo klivfy.com, quem conecta aqui é a Vercel, e o IP de quem enviou é o primeiro de X-Forwarded-For.
 * Ele só vale com o segredo da regra: direto no workers.dev, qualquer um poderia escrever o cabeçalho e fugir do limite.
 */
async function clientIp(request, env) {
  if (await fromVercel(request, env)) {
    const visitor = (request.headers.get("x-forwarded-for") || "").split(",")[0].trim();
    if (visitor) return visitor;
  }
  return (request.headers.get("cf-connecting-ip") || "").trim();
}

async function fromVercel(request, env) {
  const expected = typeof env.VERCEL_SECRET === "string" ? env.VERCEL_SECRET.trim() : "";
  const received = request.headers.get(VERCEL_HEADER) || "";
  if (!expected || !received) return false;
  // Compara os resumos inteiros: o tempo da resposta não diz quanto do segredo está certo
  const [a, b] = await Promise.all([expected, received].map(async (v) =>
    new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(v)))));
  let diff = 0;
  for (let i = 0; i < a.length; i++) diff |= a[i] ^ b[i];
  return diff === 0;
}

/** Uma conexão IPv6 recebe um /64 inteiro: o limite vale para o bloco, não para cada endereço dele. */
export function ipBucket(ip) {
  if (!ip.includes(":") || ip.includes(".")) return ip;
  const [head, tail] = ip.toLowerCase().split("::");
  const left = head ? head.split(":") : [];
  const right = tail ? tail.split(":") : [];
  const groups = tail === undefined ? left : [...left, ...Array(Math.max(0, 8 - left.length - right.length)).fill("0"), ...right];
  return groups.slice(0, 4).map((g) => g.replace(/^0+(?=.)/, "")).join(":") + "::/64";
}

async function rateLimitKey(kind, ip, salt, now = new Date()) {
  const hourBucket = now.toISOString().slice(0, 13); // AAAA-MM-DDTHH (UTC)
  const payload = new TextEncoder().encode(`${salt}:${hourBucket}:${kind}:${ipBucket(ip)}`);
  const digest = await crypto.subtle.digest("SHA-256", payload);
  const hex = Array.from(new Uint8Array(digest), (b) => b.toString(16).padStart(2, "0")).join("");
  return `rl:${kind}:${hex.slice(0, 32)}`;
}

/** O IP em texto claro nunca sai daqui: o contador é achado pelo resumo horário dele. */
async function rateLimit(namespace, kind, ip, salt) {
  const counter = namespace.get(namespace.idFromName(await rateLimitKey(kind, ip, salt)));
  return (await counter.fetch("https://limite/")).status === 429;
}

/**
 * Conta os envios de uma pessoa em uma rota durante uma hora (Durable Object, um por resumo horário).
 * O KV não serve para isto: a leitura pode vir de uma cópia com até 60 s de atraso, e uma rajada passa inteira.
 * Aqui os pedidos leem e gravam um de cada vez. Só o número é guardado, e o alarme apaga tudo em 1 hora.
 */
export class LimiteDeEnvios {
  constructor(state) {
    this.storage = state.storage;
  }

  async fetch() {
    const n = (await this.storage.get("n")) ?? 0;
    if (n >= RATE_LIMIT_MAX_PER_HOUR) return new Response(null, { status: 429 });
    if (n === 0) await this.storage.setAlarm(Date.now() + RATE_LIMIT_TTL_SECONDS * 1000);
    await this.storage.put("n", n + 1);
    return new Response(null, { status: 204 });
  }

  async alarm() {
    await this.storage.deleteAll();
  }
}

/** Persistência primária atômica em Cloudflare D1 (SQLite): imune a corrida de escrita sob concorrência. */
async function persistD1(db, kind, body, now = new Date()) {
  if (kind === "avaliacao") {
    const today = now.toISOString().slice(0, 10);
    const expires = new Date(now.getTime() + RETENTION_AVALIACAO_TTL_SECONDS * 1000).toISOString().slice(0, 10);
    const statements = [
      db.prepare("DELETE FROM avaliacoes_comentarios WHERE expira_em < ?").bind(today),
    ];
    if (typeof body.comentario === "string" && body.comentario.length > 0) {
      statements.push(
        db.prepare(
          "INSERT INTO avaliacoes_comentarios (id, dia, versao, idioma, nota, comentario, expira_em) VALUES (?, ?, ?, ?, ?, ?, ?)"
        ).bind(crypto.randomUUID(), today, body.versao, body.idioma, body.nota, body.comentario, expires)
      );
    }
    statements.push(
      db.prepare(
        "INSERT INTO avaliacoes_agregadas (versao, idioma, nota, total) VALUES (?, ?, ?, 1) " +
        "ON CONFLICT(versao, idioma, nota) DO UPDATE SET total = total + 1"
      ).bind(body.versao, body.idioma, body.nota)
    );
    await db.batch(statements);
    return;
  }

  const statements = [];
  const upsertSql =
    "INSERT INTO estatisticas_agregadas (semana, versao, idioma, windows, ferramenta, tipo, total) VALUES (?, ?, ?, ?, ?, ?, ?) " +
    "ON CONFLICT(semana, versao, idioma, windows, ferramenta, tipo) DO UPDATE SET total = total + excluded.total";

  for (const [tool, n] of Object.entries(body.usos || {})) {
    if (!TOOLS.has(tool) || !Number.isInteger(n) || n < 1) continue;
    statements.push(db.prepare(upsertSql).bind(body.semana, body.versao, body.idioma, body.windows, tool, "uso", n));
  }
  for (const [tool, n] of Object.entries(body.falhas || {})) {
    if (!TOOLS.has(tool) || !Number.isInteger(n) || n < 1) continue;
    statements.push(db.prepare(upsertSql).bind(body.semana, body.versao, body.idioma, body.windows, tool, "falha", n));
  }
  if (statements.length > 0) {
    await db.batch(statements);
  }
}

/** Reserva em KV caso o banco D1 ainda não esteja vinculado ao Worker. */
async function persistKv(kv, kind, body) {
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
  if (typeof b.semana !== "string" || !SEMANA_RE.test(b.semana) || !isRecentWeek(b.semana)) return "semana";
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
