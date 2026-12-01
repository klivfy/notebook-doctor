# Camada Web do Notebook Doctor (`hosting/`)

Estrutura versionada e testável para os três serviços web do Notebook Doctor:

| Pasta | Worker / Projeto | Rotas em `klivfy.com` | Testes locais (sem rede) |
|---|---|---|---|
| `hosting/receptores/` | `notebookdoctor-receptores` | `POST /notebookdoctor/avaliacao` e `POST /notebookdoctor/estatisticas` | `node --test hosting/receptores/test/receptores.test.js` |
| `hosting/site/` | `notebookdoctor-site` | `/privacidade`, `/termos-de-uso` (`/termos`), `/suporte` e variantes `/pt-BR/`, `/en-US/` e `/es-ES/` | `node hosting/site/scripts/build.mjs --check` + `node --test hosting/site/test/site.test.js` |
| `hosting/landing/` | `notebookdoctor-landing` | Página institucional e de download do produto | Ativos estáticos + `.assetsignore` |

## Ambientes de pré-produção (`workers.dev`)

- **Receptores:** `https://notebookdoctor-receptores.flaviosousa-11.workers.dev`
- **Páginas legais e suporte:** `https://notebookdoctor-site.flaviosousa-11.workers.dev`

## Publicação reproduzível

Use `pwsh scripts/release/publicar-web.ps1` (valida os testes antes de qualquer `wrangler deploy`, ou rode `-ApenasTestar` para validar localmente).

Quando a zona DNS de `klivfy.com` estiver ativa na conta Cloudflare, associe as rotas/Custom Domains aos Workers acima. **Nunca** altere `KlivfyUrls` no código do aplicativo para `workers.dev` em builds de produção.
