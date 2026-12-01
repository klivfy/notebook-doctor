-- Esquema Cloudflare D1 (SQLite) para os receptores do Notebook Doctor (RECEPTORES.md).
-- Sem endereços IP, sem carimbo de hora e sem identificadores de instalação/usuário.
-- Aplicar com: npx wrangler d1 execute notebookdoctor-receptores --file=schema.sql

CREATE TABLE IF NOT EXISTS avaliacoes_comentarios (
  id TEXT PRIMARY KEY,
  dia TEXT NOT NULL,
  versao TEXT NOT NULL,
  idioma TEXT NOT NULL CHECK (idioma IN ('pt', 'en', 'es')),
  nota INTEGER NOT NULL CHECK (nota BETWEEN 1 AND 5),
  comentario TEXT NOT NULL CHECK (length(comentario) BETWEEN 1 AND 500),
  expira_em TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_avaliacoes_comentarios_expira_em
  ON avaliacoes_comentarios (expira_em);

CREATE TABLE IF NOT EXISTS avaliacoes_agregadas (
  versao TEXT NOT NULL,
  idioma TEXT NOT NULL CHECK (idioma IN ('pt', 'en', 'es')),
  nota INTEGER NOT NULL CHECK (nota BETWEEN 1 AND 5),
  total INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (versao, idioma, nota)
);

CREATE TABLE IF NOT EXISTS estatisticas_agregadas (
  semana TEXT NOT NULL,
  versao TEXT NOT NULL,
  idioma TEXT NOT NULL CHECK (idioma IN ('pt', 'en', 'es')),
  windows TEXT NOT NULL CHECK (windows IN ('10', '11')),
  ferramenta TEXT NOT NULL,
  tipo TEXT NOT NULL CHECK (tipo IN ('uso', 'falha')),
  total INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (semana, versao, idioma, windows, ferramenta, tipo)
);
