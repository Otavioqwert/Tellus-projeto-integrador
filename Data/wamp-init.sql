CREATE DATABASE IF NOT EXISTS tellus_wamp
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE tellus_wamp;

-- ============================================================
-- 1. USUÁRIOS
-- ============================================================
CREATE TABLE IF NOT EXISTS usuarios (
  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  papel ENUM('user','vendedor','ambos') NOT NULL,
  nome VARCHAR(191) NOT NULL,
  cpf_cnpj VARCHAR(20) NOT NULL,
  pin_hash VARCHAR(255) NOT NULL,
  telefone VARCHAR(30) NOT NULL,
  email VARCHAR(191) NULL,
  cidade VARCHAR(120) NOT NULL,
  cep VARCHAR(12) NOT NULL,
  logradouro VARCHAR(191) NULL,
  numero VARCHAR(20) NULL,
  bairro VARCHAR(120) NULL,
  uf CHAR(2) NULL,
  complemento VARCHAR(120) NULL,
  bio TEXT NULL,
  foto_perfil TEXT NULL,
  media_avaliacao DECIMAL(3,2) NOT NULL DEFAULT 0.00,
  total_avaliacoes INT UNSIGNED NOT NULL DEFAULT 0,
  verificado TINYINT(1) NOT NULL DEFAULT 0,
  status_conta ENUM('ativo','suspenso','banido') NOT NULL DEFAULT 'ativo',
  motivo_status TEXT NULL,
  status_alterado_em DATETIME NULL,
  status_alterado_por BIGINT UNSIGNED NULL,
  log_salt VARCHAR(64) NULL,
  log_key_enc TEXT NULL,
  verificacao_salt VARCHAR(64) NULL,
  verificacao_hash VARCHAR(128) NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_usuarios_cpf_cnpj (cpf_cnpj),
  CONSTRAINT fk_usuarios_alterado_por FOREIGN KEY (status_alterado_por) REFERENCES usuarios(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 2. CATEGORIAS
-- ============================================================
CREATE TABLE IF NOT EXISTS categorias (
  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  nome VARCHAR(100) NOT NULL,
  slug VARCHAR(100) NOT NULL,
  icone VARCHAR(32) NULL,
  ordem INT NOT NULL DEFAULT 0,
  ativo TINYINT(1) NOT NULL DEFAULT 1,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_categorias_nome (nome),
  UNIQUE KEY uq_categorias_slug (slug)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 3. PUBLICAÇÕES
-- ============================================================
CREATE TABLE IF NOT EXISTS publicacoes (
  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  criador_id BIGINT UNSIGNED NOT NULL,
  tipo ENUM('ordem','servico') NOT NULL,
  titulo VARCHAR(191) NOT NULL,
  descricao TEXT NOT NULL,
  categoria_id BIGINT UNSIGNED NULL,
  cidade VARCHAR(120) NOT NULL,
  cep VARCHAR(12) NULL,
  prazo DATE NULL,
  preco_sugerido DECIMAL(10,2) NULL,
  status ENUM('aberta','em_negociacao','contratada','concluida','cancelada','arquivada') NOT NULL DEFAULT 'aberta',
  hash_sync VARCHAR(64) NULL,
  assinatura TEXT NULL,
  canal_origem VARCHAR(255) NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  KEY idx_publicacoes_tipo_status (tipo, status),
  KEY idx_publicacoes_criador (criador_id),
  KEY idx_publicacoes_categoria (categoria_id),
  KEY idx_publicacoes_cidade (cidade),
  KEY idx_publicacoes_hash (hash_sync),
  CONSTRAINT fk_publicacoes_criador FOREIGN KEY (criador_id) REFERENCES usuarios(id),
  CONSTRAINT fk_publicacoes_categoria FOREIGN KEY (categoria_id) REFERENCES categorias(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 4. ACORDOS (com coluna gerada para substituir índice parcial do SQLite)
-- ============================================================
CREATE TABLE IF NOT EXISTS acordos (
  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  publicacao_id BIGINT UNSIGNED NOT NULL,
  proponente_id BIGINT UNSIGNED NOT NULL,
  valor_proposto DECIMAL(10,2) NULL,
  mensagem TEXT NULL,
  status ENUM('proposto','aceito','recusado','em_andamento','concluido','cancelado','disputado') NOT NULL DEFAULT 'proposto',
  ativo_unico TINYINT AS (IF(status IN ('aceito','em_andamento','concluido'), 1, NULL)) STORED,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_acordo_pub_prop (publicacao_id, proponente_id),
  UNIQUE KEY uq_acordo_ativo_publicacao (publicacao_id, ativo_unico),
  KEY idx_acordos_publicacao (publicacao_id),
  KEY idx_acordos_proponente (proponente_id),
  KEY idx_acordos_status (status),
  CONSTRAINT fk_acordos_publicacao FOREIGN KEY (publicacao_id) REFERENCES publicacoes(id),
  CONSTRAINT fk_acordos_proponente FOREIGN KEY (proponente_id) REFERENCES usuarios(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 5. AVALIAÇÕES
-- ============================================================
CREATE TABLE IF NOT EXISTS avaliacoes (
  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  acordo_id BIGINT UNSIGNED NOT NULL,
  avaliador_id BIGINT UNSIGNED NOT NULL,
  avaliado_id BIGINT UNSIGNED NOT NULL,
  nota TINYINT UNSIGNED NOT NULL,
  comentario TEXT NULL,
  tipo ENUM('positiva','neutra','negativa') NULL,
  sinalizada TINYINT(1) NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_avaliacoes_acordo_avaliador (acordo_id, avaliador_id),
  KEY idx_avaliacoes_avaliado (avaliado_id),
  CONSTRAINT chk_avaliacoes_nota CHECK (nota BETWEEN 1 AND 5),
  CONSTRAINT fk_avaliacoes_acordo FOREIGN KEY (acordo_id) REFERENCES acordos(id),
  CONSTRAINT fk_avaliacoes_avaliador FOREIGN KEY (avaliador_id) REFERENCES usuarios(id),
  CONSTRAINT fk_avaliacoes_avaliado FOREIGN KEY (avaliado_id) REFERENCES usuarios(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 6. HISTÓRICO DE STATUS
-- ============================================================
CREATE TABLE IF NOT EXISTS historico_status (
  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  entidade ENUM('publicacao','acordo','usuario') NOT NULL,
  entidade_id BIGINT UNSIGNED NOT NULL,
  status_anterior VARCHAR(50) NULL,
  status_novo VARCHAR(50) NOT NULL,
  autor_id BIGINT UNSIGNED NULL,
  observacao TEXT NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  KEY idx_historico_entidade (entidade, entidade_id),
  CONSTRAINT fk_historico_autor FOREIGN KEY (autor_id) REFERENCES usuarios(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 7. DENÚNCIAS
-- ============================================================
CREATE TABLE IF NOT EXISTS denuncias (
  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  denunciante_id BIGINT UNSIGNED NOT NULL,
  alvo_tipo ENUM('usuario','publicacao','acordo','avaliacao') NOT NULL,
  alvo_id BIGINT UNSIGNED NOT NULL,
  motivo ENUM('golpe','ofensa','spam','informacao_falsa','outro') NOT NULL,
  descricao TEXT NULL,
  status ENUM('aberta','em_analise','resolvida','arquivada') NOT NULL DEFAULT 'aberta',
  resolucao TEXT NULL,
  moderador_id BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  KEY idx_denuncias_alvo (alvo_tipo, alvo_id),
  KEY idx_denuncias_status (status),
  CONSTRAINT fk_denuncias_denunciante FOREIGN KEY (denunciante_id) REFERENCES usuarios(id),
  CONSTRAINT fk_denuncias_moderador FOREIGN KEY (moderador_id) REFERENCES usuarios(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 8. LOG ENCADEADO
-- ============================================================
CREATE TABLE IF NOT EXISTS log_entries (
  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  usuario_id BIGINT UNSIGNED NOT NULL,
  seq INT UNSIGNED NOT NULL,
  entidade VARCHAR(64) NOT NULL,
  entidade_id BIGINT UNSIGNED NULL,
  acao VARCHAR(64) NOT NULL,
  payload_enc MEDIUMTEXT NOT NULL,
  hash_anterior VARCHAR(64) NOT NULL,
  hash_atual VARCHAR(64) NOT NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_log_usuario_seq (usuario_id, seq),
  CONSTRAINT fk_log_usuario FOREIGN KEY (usuario_id) REFERENCES usuarios(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 9. CACHE DE PUBLICAÇÕES
-- ============================================================
CREATE TABLE IF NOT EXISTS cache_publicacoes (
  hash VARCHAR(64) NOT NULL,
  publicacao_id BIGINT UNSIGNED NULL,
  autor_id BIGINT UNSIGNED NOT NULL,
  autor_pubkey TEXT NULL,
  conteudo_json LONGTEXT NOT NULL,
  assinatura TEXT NULL,
  canal_origem VARCHAR(255) NULL,
  origem VARCHAR(255) NULL,
  viu_em DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  expira_em DATETIME NULL,
  PRIMARY KEY (hash),
  KEY idx_cache_expira (expira_em),
  KEY idx_cache_autor (autor_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 10. PEERS CONHECIDOS
-- ============================================================
CREATE TABLE IF NOT EXISTS peers_conhecidos (
  peer_id VARCHAR(128) NOT NULL,
  url VARCHAR(255) NOT NULL,
  public_key TEXT NULL,
  canal_origem VARCHAR(255) NULL,
  ultima_visto DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  ativo TINYINT(1) NOT NULL DEFAULT 1,
  PRIMARY KEY (peer_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 11. TABELAS DO CANAL (opcional no mesmo banco ou em tellus_canal)
-- ============================================================
CREATE TABLE IF NOT EXISTS publicacoes_index (
  hash VARCHAR(64) NOT NULL,
  autor_id BIGINT UNSIGNED NOT NULL,
  autor_pubkey TEXT NULL,
  tipo ENUM('ordem','servico') NOT NULL,
  titulo VARCHAR(191) NOT NULL,
  cidade VARCHAR(120) NULL,
  categoria VARCHAR(100) NULL,
  canal VARCHAR(120) NOT NULL,
  criada_em DATETIME NOT NULL,
  expira_em DATETIME NULL,
  status ENUM('ativa','expirada','removida') NOT NULL DEFAULT 'ativa',
  PRIMARY KEY (hash),
  KEY idx_canal_pub_status (status, canal),
  KEY idx_canal_pub_cidade (cidade)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS peers (
  peer_id VARCHAR(128) NOT NULL,
  url VARCHAR(255) NOT NULL,
  public_key TEXT NULL,
  canal VARCHAR(120) NULL,
  ultima_visto DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  ativo TINYINT(1) NOT NULL DEFAULT 1,
  PRIMARY KEY (peer_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS peers_publicacoes (
  peer_id VARCHAR(128) NOT NULL,
  publicacao_hash VARCHAR(64) NOT NULL,
  registrado_em DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (peer_id, publicacao_hash),
  KEY idx_peers_pub_hash (publicacao_hash),
  CONSTRAINT fk_pp_peer FOREIGN KEY (peer_id) REFERENCES peers(peer_id),
  CONSTRAINT fk_pp_pub FOREIGN KEY (publicacao_hash) REFERENCES publicacoes_index(hash)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- SEMENTES: CATEGORIAS
-- ============================================================
INSERT IGNORE INTO categorias (nome, slug, icone, ordem) VALUES
  ('Elétrica', 'eletrica', '⚡', 10),
  ('Hidráulica', 'hidraulica', '🚿', 20),
  ('Pintura', 'pintura', '🎨', 30),
  ('Montagem', 'montagem', '🔧', 40),
  ('Limpeza', 'limpeza', '🧹', 50),
  ('Frete', 'frete', '🚚', 60),
  ('Jardinagem', 'jardinagem', '🌿', 70),
  ('Reforma', 'reforma', '🏗️', 80),
  ('Tecnologia', 'tecnologia', '💻', 90),
  ('Aulas', 'aulas', '📚', 100),
  ('Outros', 'outros', '📦', 999);
