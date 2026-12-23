// Entrada do Worker. Só handlers e classes podem sair daqui: o Cloudflare recusa a publicação se este arquivo exportar constantes.
export { default, LimiteDeEnvios } from "./receptores.js";
