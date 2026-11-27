-- ============================================================
-- USUÁRIOS
-- ============================================================
CREATE TABLE IF NOT EXISTS usuarios (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  papel TEXT NOT NULL CHECK(papel IN ('user','vendedor','ambos')),
  nome TEXT NOT NULL,
  cpf_cnpj TEXT NOT NULL UNIQUE,
  pin_hash TEXT NOT NULL,
  telefone TEXT NOT NULL,
  email TEXT,
  cidade TEXT NOT NULL,
  cep TEXT NOT NULL,
  bio TEXT,
  media_avaliacao REAL DEFAULT 0,
  total_avaliacoes INTEGER DEFAULT 0,
  verificado INTEGER DEFAULT 0,
  status_conta TEXT NOT NULL DEFAULT 'ativo'
    CHECK(status_conta IN ('ativo','suspenso','banido')),
  motivo_status TEXT,
  status_alterado_em TEXT,
  status_alterado_por INTEGER REFERENCES usuarios(id),
  log_salt TEXT,
  log_key_enc TEXT,
  created_at TEXT NOT NULL DEFAULT (datetime('now')),
  updated_at TEXT NOT NULL DEFAULT (datetime('now'))
);

-- ============================================================
-- CATEGORIAS
-- ============================================================
CREATE TABLE IF NOT EXISTS categorias (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  nome TEXT NOT NULL UNIQUE,
  slug TEXT NOT NULL UNIQUE,
  icone TEXT,
  ordem INTEGER DEFAULT 0,
  ativo INTEGER DEFAULT 1,
  created_at TEXT NOT NULL DEFAULT (datetime('now'))
);

-- ============================================================
-- PUBLICAÇÕES
-- ============================================================
CREATE TABLE IF NOT EXISTS publicacoes (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  criador_id INTEGER NOT NULL REFERENCES usuarios(id),
  tipo TEXT NOT NULL CHECK(tipo IN ('ordem','servico')),
  titulo TEXT NOT NULL,
  descricao TEXT NOT NULL,
  categoria_id INTEGER REFERENCES categorias(id),
  cidade TEXT NOT NULL,
  cep TEXT,
  prazo TEXT,
  preco_sugerido REAL,
  status TEXT NOT NULL DEFAULT 'aberta'
    CHECK(status IN ('aberta','em_negociacao','contratada','concluida','cancelada','arquivada')),
  hash_sync TEXT,
  assinatura TEXT,
  canal_origem TEXT,
  created_at TEXT NOT NULL DEFAULT (datetime('now')),
  updated_at TEXT NOT NULL DEFAULT (datetime('now'))
);

-- ============================================================
-- ACORDOS
-- ============================================================
CREATE TABLE IF NOT EXISTS acordos (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  publicacao_id INTEGER NOT NULL REFERENCES publicacoes(id),
  proponente_id INTEGER NOT NULL REFERENCES usuarios(id),
  valor_proposto REAL,
  mensagem TEXT,
  status TEXT NOT NULL DEFAULT 'proposto'
    CHECK(status IN ('proposto','aceito','recusado','em_andamento','concluido','cancelado','disputado')),
  created_at TEXT NOT NULL DEFAULT (datetime('now')),
  updated_at TEXT NOT NULL DEFAULT (datetime('now')),
  UNIQUE(publicacao_id, proponente_id)
);

-- ============================================================
-- AVALIAÇÕES
-- ============================================================
CREATE TABLE IF NOT EXISTS avaliacoes (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  acordo_id INTEGER NOT NULL REFERENCES acordos(id),
  avaliador_id INTEGER NOT NULL REFERENCES usuarios(id),
  avaliado_id INTEGER NOT NULL REFERENCES usuarios(id),
  nota INTEGER NOT NULL CHECK(nota BETWEEN 1 AND 5),
  comentario TEXT,
  tipo TEXT CHECK(tipo IN ('positiva','neutra','negativa')),
  sinalizada INTEGER DEFAULT 0,
  created_at TEXT NOT NULL DEFAULT (datetime('now')),
  UNIQUE(acordo_id, avaliador_id)
);

-- ============================================================
-- HISTÓRICO
-- ============================================================
CREATE TABLE IF NOT EXISTS historico_status (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  entidade TEXT NOT NULL CHECK(entidade IN ('publicacao','acordo','usuario')),
  entidade_id INTEGER NOT NULL,
  status_anterior TEXT,
  status_novo TEXT NOT NULL,
  autor_id INTEGER REFERENCES usuarios(id),
  observacao TEXT,
  created_at TEXT NOT NULL DEFAULT (datetime('now'))
);

-- ============================================================
-- DENÚNCIAS
-- ============================================================
CREATE TABLE IF NOT EXISTS denuncias (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  denunciante_id INTEGER NOT NULL REFERENCES usuarios(id),
  alvo_tipo TEXT NOT NULL CHECK(alvo_tipo IN ('usuario','publicacao','acordo','avaliacao')),
  alvo_id INTEGER NOT NULL,
  motivo TEXT NOT NULL CHECK(motivo IN ('golpe','ofensa','spam','informacao_falsa','outro')),
  descricao TEXT,
  status TEXT NOT NULL DEFAULT 'aberta'
    CHECK(status IN ('aberta','em_analise','resolvida','arquivada')),
  resolucao TEXT,
  moderador_id INTEGER REFERENCES usuarios(id),
  created_at TEXT NOT NULL DEFAULT (datetime('now')),
  updated_at TEXT NOT NULL DEFAULT (datetime('now'))
);

-- ============================================================
-- LOG ENCADEADO (tamper-evidente, cifrado por usuário)
-- ============================================================
CREATE TABLE IF NOT EXISTS log_entries (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  usuario_id INTEGER NOT NULL REFERENCES usuarios(id),
  seq INTEGER NOT NULL,
  entidade TEXT NOT NULL,
  entidade_id INTEGER,
  acao TEXT NOT NULL,
  payload_enc TEXT NOT NULL,
  hash_anterior TEXT NOT NULL,
  hash_atual TEXT NOT NULL,
  created_at TEXT NOT NULL DEFAULT (datetime('now')),
  UNIQUE(usuario_id, seq)
);

-- ============================================================
-- CACHE DE PUBLICAÇÕES (redundância P2P)
-- ============================================================
CREATE TABLE IF NOT EXISTS cache_publicacoes (
  hash TEXT PRIMARY KEY,
  publicacao_id INTEGER,
  autor_id INTEGER NOT NULL,
  autor_pubkey TEXT,
  conteudo_json TEXT NOT NULL,
  assinatura TEXT,
  canal_origem TEXT,
  origem TEXT,
  viu_em TEXT NOT NULL DEFAULT (datetime('now')),
  expira_em TEXT
);

CREATE INDEX IF NOT EXISTS idx_cache_expira ON cache_publicacoes(expira_em);
CREATE INDEX IF NOT EXISTS idx_cache_autor  ON cache_publicacoes(autor_id);

-- ============================================================
-- PEERS CONHECIDOS (para descoberta P2P)
-- ============================================================
CREATE TABLE IF NOT EXISTS peers_conhecidos (
  peer_id TEXT PRIMARY KEY,
  url TEXT NOT NULL,
  public_key TEXT,
  canal_origem TEXT,
  ultima_visto TEXT NOT NULL DEFAULT (datetime('now')),
  ativo INTEGER DEFAULT 1
);

-- ============================================================
-- TRIGGERS updated_at
-- ============================================================
CREATE TRIGGER IF NOT EXISTS trg_usuarios_updated
  AFTER UPDATE ON usuarios FOR EACH ROW
  BEGIN UPDATE usuarios SET updated_at = datetime('now') WHERE id = OLD.id; END;

CREATE TRIGGER IF NOT EXISTS trg_publicacoes_updated
  AFTER UPDATE ON publicacoes FOR EACH ROW
  BEGIN UPDATE publicacoes SET updated_at = datetime('now') WHERE id = OLD.id; END;

CREATE TRIGGER IF NOT EXISTS trg_acordos_updated
  AFTER UPDATE ON acordos FOR EACH ROW
  BEGIN UPDATE acordos SET updated_at = datetime('now') WHERE id = OLD.id; END;

CREATE TRIGGER IF NOT EXISTS trg_denuncias_updated
  AFTER UPDATE ON denuncias FOR EACH ROW
  BEGIN UPDATE denuncias SET updated_at = datetime('now') WHERE id = OLD.id; END;

-- ============================================================
-- ÍNDICES
-- ============================================================
CREATE INDEX IF NOT EXISTS idx_publicacoes_tipo_status ON publicacoes(tipo, status);
CREATE INDEX IF NOT EXISTS idx_publicacoes_criador     ON publicacoes(criador_id);
CREATE INDEX IF NOT EXISTS idx_publicacoes_categoria   ON publicacoes(categoria_id);
CREATE INDEX IF NOT EXISTS idx_publicacoes_cidade      ON publicacoes(cidade);
CREATE INDEX IF NOT EXISTS idx_publicacoes_hash        ON publicacoes(hash_sync);
CREATE INDEX IF NOT EXISTS idx_acordos_publicacao      ON acordos(publicacao_id);
CREATE INDEX IF NOT EXISTS idx_acordos_proponente      ON acordos(proponente_id);
CREATE INDEX IF NOT EXISTS idx_acordos_status          ON acordos(status);
CREATE INDEX IF NOT EXISTS idx_avaliacoes_avaliado     ON avaliacoes(avaliado_id);
CREATE INDEX IF NOT EXISTS idx_historico_entidade      ON historico_status(entidade, entidade_id);
CREATE INDEX IF NOT EXISTS idx_denuncias_alvo          ON denuncias(alvo_tipo, alvo_id);
CREATE INDEX IF NOT EXISTS idx_denuncias_status        ON denuncias(status);

CREATE UNIQUE INDEX IF NOT EXISTS idx_acordo_ativo_publicacao
  ON acordos(publicacao_id)
  WHERE status IN ('aceito', 'em_andamento', 'concluido');

-- ============================================================
-- SEMENTES
-- ============================================================
INSERT OR IGNORE INTO categorias (nome, slug, icone, ordem) VALUES
  ('Elétrica',   'eletrica',   '⚡', 10),
  ('Hidráulica', 'hidraulica', '🚿', 20),
  ('Pintura',    'pintura',    '🎨', 30),
  ('Montagem',   'montagem',   '🔧', 40),
  ('Limpeza',    'limpeza',    '🧹', 50),
  ('Frete',      'frete',      '🚚', 60),
  ('Jardinagem', 'jardinagem', '🌿', 70),
  ('Reforma',    'reforma',    '🏗️', 80),
  ('Tecnologia', 'tecnologia', '💻', 90),
  ('Aulas',      'aulas',      '📚', 100),
  ('Outros',     'outros',     '📦', 999);