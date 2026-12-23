# Receptores do Notebook Doctor

Implementação do contrato em `RECEPTORES.md` e `specs/receptores/*.schema.json`.

## Rotas

| Caminho | Função |
|---|---|
| `POST /notebookdoctor/avaliacao` | Avaliação 1–5 (B25) |
| `POST /notebookdoctor/estatisticas` | Contagens anônimas (M18) |

Respostas: `204` ok · `400` corpo inválido · `413` > 4 KB · `403` envio de uma página da web · `415` content-type · `429` limite (por IPv4 ou bloco IPv6 /64) · `405` método.

## Publicar

O `klivfy.com` fica na Vercel. Ela encaminha só as duas rotas acima para este Worker, que continua no endereço `workers.dev`.

1. Conta Cloudflare com Workers, KV e Durable Objects (o plano gratuito basta).
2. `npm ci --ignore-scripts` nesta pasta (apenas para usar o CLI `wrangler`; os testes usam só o Node nativo).
3. `npx wrangler kv namespace create NOTEBOOKDOCTOR_RECEPTORES` e grave o `id` em `wrangler.toml` (mantenha `preview_id` separado).
4. `pwsh scripts/release/publicar-web.ps1 -Servicos receptores`: testa, publica e cria os dois segredos que faltarem.
   - `RATE_LIMIT_SALT`: o sal do limite de envios.
   - `VERCEL_SECRET`: prova que o envio veio pela regra da Vercel. O script copia o valor para a área de transferência.
5. Na Vercel, no projeto do `klivfy.com`, em **CDN › Routing Rules**, confira a regra "Notebook Doctor: receptores", cole o segredo e publique:

   | Campo | Valor |
   |---|---|
   | Path (Regex) | `^/notebookdoctor/(avaliacao\|estatisticas)$` |
   | Rewrite | `https://notebookdoctor-receptores.flaviosousa-11.workers.dev/notebookdoctor/$1` |
   | Modify request headers › Set | `x-notebookdoctor-origem` = o valor de `VERCEL_SECRET` |

   O firewall da Vercel também precisa deixar passar `/notebookdoctor/` sem a verificação de navegador, porque o app não é um navegador.
6. Confira com os `curl` de `RECEPTORES.md` e com `scripts/release/checar-prontidao-release.ps1`.

O segredo se perdeu ou vazou? Rode o passo 4 com `-TrocarSegredoVercel` e cole o novo valor na regra.

### De quem é o IP no limite de envios

Pelo `klivfy.com`, quem conecta no Worker é a Vercel, e o IP de quem enviou vem em `X-Forwarded-For`. O Worker só acredita nesse cabeçalho quando o segredo confere. Sem o segredo certo, os envios continuam funcionando, mas o limite de 10 por hora passa a contar por servidor da Vercel, somando pessoas diferentes.

Testes locais (sem rede e sem dependências): `npm test` (ou `node --test test/receptores.test.js`).

## Privacidade e Escala (D1 + KV)

- `[observability]` e `[observability.traces]` desligados em `wrangler.toml`: nenhum IP ou cabeçalho é gravado em logs/traces da plataforma.
- Limite de envios (10 por hora em cada rota): um Durable Object por pessoa e rota, achado por um resumo SHA-256 de `sal + hora UTC + rota + IP`. Ele guarda só o número de envios e se apaga em 1 hora. O IP em texto claro nunca é gravado. O KV não serve para essa conta, porque uma leitura pode vir com até 60 s de atraso.
- **Persistência atômica em Cloudflare D1 (`env.DB`, `schema.sql`):** quando um banco D1 está vinculado, o Worker grava e soma os contadores via `INSERT ... ON CONFLICT DO UPDATE` em lote atômico (imune a perda de incrementos sob concorrência) e expurga comentários vencidos (> 24 meses) automaticamente. Enquanto o D1 não for vinculado, usa o KV (`env.STORE`) como reserva transparente.
- Estatísticas: só contadores agregados por semana/versão/idioma/Windows/ferramenta, sem envio bruto.
- Avaliações: comentários expiram automaticamente em 24 meses; avaliações sem comentário apenas somam no contador agregado.
