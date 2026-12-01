# Landing Page (`hosting/landing`)

Página estática de divulgação do **Notebook Doctor** (HTML + CSS + JS + capturas reais da interface).

## Publicação

1. Instale a ferramenta `wrangler`:
   ```bash
   npm install
   ```
2. Visualize localmente:
   ```bash
   npm run dev
   ```
3. Publique no Cloudflare Workers (Static Assets):
   ```bash
   npm run deploy
   ```
   *(Alternativa: conecte esta pasta diretamente a um projeto Cloudflare Pages apontando para `hosting/landing` sem etapa de build.)*

> **Importante:** Quando o instalador assinado da Klivfy e a listagem na Microsoft Store estiverem publicados, substitua o botão `#baixar` (`Pedir o instalador`) em `index.html` pelos links diretos da Microsoft Store e de `https://klivfy.com/notebookdoctor/downloads/...`.
