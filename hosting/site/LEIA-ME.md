# Páginas Legais e Suporte (`hosting/site`)

Páginas estáticas localizadas (`pt-BR`, `en-US`, `es-ES`) exigidas pelo aplicativo (`KlivfyUrls`) e pelo Microsoft Partner Center:

- **Política de Privacidade:** `/pt-BR/privacidade`, `/en-US/privacidade`, `/es-ES/privacidade` (e alias `/privacidade`)
- **Termos de Uso:** `/pt-BR/termos-de-uso`, `/en-US/termos-de-uso`, `/es-ES/termos-de-uso` (e aliases `/termos-de-uso` e `/termos`)
- **Suporte:** `/pt-BR/suporte`, `/en-US/suporte`, `/es-ES/suporte` (e alias `/suporte`)

## Fluxo de desenvolvimento e publicação

1. Edite os arquivos fonte em `pt-BR/`, `en-US/` e `es-ES/`.
2. Sincronize os espelhos da raiz e o Worker (`src/index.js`):
   ```bash
   node scripts/build.mjs
   ```
3. Execute a suíte de testes (zero dependências externas):
   ```bash
   npm test
   ```
4. Publique no Cloudflare Workers:
   ```bash
   npm install
   npx wrangler deploy
   ```
5. No painel da Cloudflare (com a zona `klivfy.com` ativa), aponte as rotas `/privacidade*`, `/termos*`, `/suporte*`, `/pt-BR/*`, `/en-US/*` e `/es-ES/*` para o Worker `notebookdoctor-site`.
