# Receptores do Notebook Doctor

Implementação do contrato em `RECEPTORES.md` e `specs/receptores/*.schema.json`.

## Rotas

| Caminho | Função |
|---|---|
| `POST /notebookdoctor/avaliacao` | Avaliação 1–5 (B25) |
| `POST /notebookdoctor/estatisticas` | Contagens anônimas (M18) |

Respostas: `204` ok · `400` corpo inválido · `413` > 4 KB · `403` envio de uma página da web · `415` content-type · `429` limite (por IPv4 ou bloco IPv6 /64) · `405` método.

## Publicar

1. Conta Cloudflare com Workers + KV.
2. Zona DNS de `klivfy.com` na mesma conta (ou CNAME/Workers Route quando a zona estiver ativa).
3. `npm ci --ignore-scripts` nesta pasta (apenas para usar o CLI `wrangler`; os testes usam só o Node nativo).
4. `npx wrangler kv namespace create NOTEBOOKDOCTOR_RECEPTORES` e grave o `id` em `wrangler.toml` (mantenha `preview_id` separado).
5. O sal do rate-limit (`RATE_LIMIT_SALT`) é criado pelo `scripts/release/publicar-web.ps1` se ainda não existir. À mão: `npx wrangler secret put RATE_LIMIT_SALT`.
6. `npx wrangler deploy`.
7. Em DNS/Workers: rota `klivfy.com/notebookdoctor/*` → este Worker.
8. Confira com os `curl` de `RECEPTORES.md` e com `scripts/release/checar-prontidao-release.ps1`.

Testes locais (sem rede e sem dependências): `npm test` (ou `node --test test/receptores.test.js`).

## Privacidade e Escala (D1 + KV)

- `[observability]` e `[observability.traces]` desligados em `wrangler.toml`: nenhum IP ou cabeçalho é gravado em logs/traces da plataforma.
- Rate-limit (10 req/h por rota): chave `rl:<rota>:<sha256>` derivada de `sal + hora UTC + rota + IP`, com TTL de 1 h — o IP em texto claro nunca entra em chave nem em valor do KV.
- **Persistência atômica em Cloudflare D1 (`env.DB`, `schema.sql`):** quando um banco D1 está vinculado, o Worker grava e soma os contadores via `INSERT ... ON CONFLICT DO UPDATE` em lote atômico (imune a perda de incrementos sob concorrência) e expurga comentários vencidos (> 24 meses) automaticamente. Enquanto o D1 não for vinculado, usa o KV (`env.STORE`) como reserva transparente.
- Estatísticas: só contadores agregados por semana/versão/idioma/Windows/ferramenta, sem envio bruto.
- Avaliações: comentários expiram automaticamente em 24 meses; avaliações sem comentário apenas somam no contador agregado.
