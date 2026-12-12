-- phpMyAdmin SQL Dump
-- version 5.2.3
-- https://www.phpmyadmin.net/
--
-- Host: 127.0.0.1:3306
-- Tempo de geração: 11/12/2026 às 20:26
-- Versão do servidor: 9.7.4
-- Versão do PHP: 8.5.13

SET SQL_MODE = "NO_AUTO_VALUE_ON_ZERO";
START TRANSACTION;
SET time_zone = "+00:00";


/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!40101 SET NAMES utf8mb4 */;

--
-- Banco de dados: `tellus_wamp`
--

-- --------------------------------------------------------

--
-- Estrutura para tabela `acordos`
--

DROP TABLE IF EXISTS `acordos`;
CREATE TABLE IF NOT EXISTS `acordos` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `publicacao_id` bigint UNSIGNED NOT NULL,
  `proponente_id` bigint UNSIGNED NOT NULL,
  `valor_proposto` decimal(10,2) DEFAULT NULL,
  `mensagem` text COLLATE utf8mb4_unicode_ci,
  `status` enum('proposto','aceito','recusado','em_andamento','concluido','cancelado','disputado') COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'proposto',
  `ativo_unico` tinyint GENERATED ALWAYS AS (if((`status` in (_utf8mb4'aceito',_utf8mb4'em_andamento',_utf8mb4'concluido')),1,NULL)) STORED,
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uq_acordo_pub_prop` (`publicacao_id`,`proponente_id`),
  UNIQUE KEY `uq_acordo_ativo_publicacao` (`publicacao_id`,`ativo_unico`),
  KEY `idx_acordos_publicacao` (`publicacao_id`),
  KEY `idx_acordos_proponente` (`proponente_id`),
  KEY `idx_acordos_status` (`status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `avaliacoes`
--

DROP TABLE IF EXISTS `avaliacoes`;
CREATE TABLE IF NOT EXISTS `avaliacoes` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `acordo_id` bigint UNSIGNED NOT NULL,
  `avaliador_id` bigint UNSIGNED NOT NULL,
  `avaliado_id` bigint UNSIGNED NOT NULL,
  `nota` tinyint UNSIGNED NOT NULL,
  `comentario` text COLLATE utf8mb4_unicode_ci,
  `tipo` enum('positiva','neutra','negativa') COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `sinalizada` tinyint(1) NOT NULL DEFAULT '0',
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uq_avaliacoes_acordo_avaliador` (`acordo_id`,`avaliador_id`),
  KEY `idx_avaliacoes_avaliado` (`avaliado_id`),
  KEY `fk_avaliacoes_avaliador` (`avaliador_id`)
) ;

-- --------------------------------------------------------

--
-- Estrutura para tabela `cache_publicacoes`
--

DROP TABLE IF EXISTS `cache_publicacoes`;
CREATE TABLE IF NOT EXISTS `cache_publicacoes` (
  `hash` varchar(64) COLLATE utf8mb4_unicode_ci NOT NULL,
  `publicacao_id` bigint UNSIGNED DEFAULT NULL,
  `autor_id` bigint UNSIGNED NOT NULL,
  `autor_pubkey` text COLLATE utf8mb4_unicode_ci,
  `conteudo_json` longtext COLLATE utf8mb4_unicode_ci NOT NULL,
  `assinatura` text COLLATE utf8mb4_unicode_ci,
  `canal_origem` varchar(255) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `origem` varchar(255) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `viu_em` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `expira_em` datetime DEFAULT NULL,
  PRIMARY KEY (`hash`),
  KEY `idx_cache_expira` (`expira_em`),
  KEY `idx_cache_autor` (`autor_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `categorias`
--

DROP TABLE IF EXISTS `categorias`;
CREATE TABLE IF NOT EXISTS `categorias` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `nome` varchar(100) COLLATE utf8mb4_unicode_ci NOT NULL,
  `slug` varchar(100) COLLATE utf8mb4_unicode_ci NOT NULL,
  `icone` varchar(32) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `ordem` int NOT NULL DEFAULT '0',
  `ativo` tinyint(1) NOT NULL DEFAULT '1',
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uq_categorias_nome` (`nome`),
  UNIQUE KEY `uq_categorias_slug` (`slug`)
) ENGINE=InnoDB AUTO_INCREMENT=12 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Despejando dados para a tabela `categorias`
--

INSERT INTO `categorias` (`id`, `nome`, `slug`, `icone`, `ordem`, `ativo`, `created_at`) VALUES
(1, 'Elétrica', 'eletrica', '⚡', 10, 1, '2026-12-11 20:25:15'),
(2, 'Hidráulica', 'hidraulica', '🚿', 20, 1, '2026-12-11 20:25:15'),
(3, 'Pintura', 'pintura', '🎨', 30, 1, '2026-12-11 20:25:15'),
(4, 'Montagem', 'montagem', '🔧', 40, 1, '2026-12-11 20:25:15'),
(5, 'Limpeza', 'limpeza', '🧹', 50, 1, '2026-12-11 20:25:15'),
(6, 'Frete', 'frete', '🚚', 60, 1, '2026-12-11 20:25:15'),
(7, 'Jardinagem', 'jardinagem', '🌿', 70, 1, '2026-12-11 20:25:15'),
(8, 'Reforma', 'reforma', '🏗️', 80, 1, '2026-12-11 20:25:15'),
(9, 'Tecnologia', 'tecnologia', '💻', 90, 1, '2026-12-11 20:25:15'),
(10, 'Aulas', 'aulas', '📚', 100, 1, '2026-12-11 20:25:15'),
(11, 'Outros', 'outros', '📦', 999, 1, '2026-12-11 20:25:15');

-- --------------------------------------------------------

--
-- Estrutura para tabela `denuncias`
--

DROP TABLE IF EXISTS `denuncias`;
CREATE TABLE IF NOT EXISTS `denuncias` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `denunciante_id` bigint UNSIGNED NOT NULL,
  `alvo_tipo` enum('usuario','publicacao','acordo','avaliacao') COLLATE utf8mb4_unicode_ci NOT NULL,
  `alvo_id` bigint UNSIGNED NOT NULL,
  `motivo` enum('golpe','ofensa','spam','informacao_falsa','outro') COLLATE utf8mb4_unicode_ci NOT NULL,
  `descricao` text COLLATE utf8mb4_unicode_ci,
  `status` enum('aberta','em_analise','resolvida','arquivada') COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'aberta',
  `resolucao` text COLLATE utf8mb4_unicode_ci,
  `moderador_id` bigint UNSIGNED DEFAULT NULL,
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_denuncias_alvo` (`alvo_tipo`,`alvo_id`),
  KEY `idx_denuncias_status` (`status`),
  KEY `fk_denuncias_denunciante` (`denunciante_id`),
  KEY `fk_denuncias_moderador` (`moderador_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `historico_status`
--

DROP TABLE IF EXISTS `historico_status`;
CREATE TABLE IF NOT EXISTS `historico_status` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `entidade` enum('publicacao','acordo','usuario') COLLATE utf8mb4_unicode_ci NOT NULL,
  `entidade_id` bigint UNSIGNED NOT NULL,
  `status_anterior` varchar(50) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `status_novo` varchar(50) COLLATE utf8mb4_unicode_ci NOT NULL,
  `autor_id` bigint UNSIGNED DEFAULT NULL,
  `observacao` text COLLATE utf8mb4_unicode_ci,
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_historico_entidade` (`entidade`,`entidade_id`),
  KEY `fk_historico_autor` (`autor_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `log_entries`
--

DROP TABLE IF EXISTS `log_entries`;
CREATE TABLE IF NOT EXISTS `log_entries` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `usuario_id` bigint UNSIGNED NOT NULL,
  `seq` int UNSIGNED NOT NULL,
  `entidade` varchar(64) COLLATE utf8mb4_unicode_ci NOT NULL,
  `entidade_id` bigint UNSIGNED DEFAULT NULL,
  `acao` varchar(64) COLLATE utf8mb4_unicode_ci NOT NULL,
  `payload_enc` mediumtext COLLATE utf8mb4_unicode_ci NOT NULL,
  `hash_anterior` varchar(64) COLLATE utf8mb4_unicode_ci NOT NULL,
  `hash_atual` varchar(64) COLLATE utf8mb4_unicode_ci NOT NULL,
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uq_log_usuario_seq` (`usuario_id`,`seq`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `peers`
--

DROP TABLE IF EXISTS `peers`;
CREATE TABLE IF NOT EXISTS `peers` (
  `peer_id` varchar(128) COLLATE utf8mb4_unicode_ci NOT NULL,
  `url` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `public_key` text COLLATE utf8mb4_unicode_ci,
  `canal` varchar(120) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `ultima_visto` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `ativo` tinyint(1) NOT NULL DEFAULT '1',
  PRIMARY KEY (`peer_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `peers_conhecidos`
--

DROP TABLE IF EXISTS `peers_conhecidos`;
CREATE TABLE IF NOT EXISTS `peers_conhecidos` (
  `peer_id` varchar(128) COLLATE utf8mb4_unicode_ci NOT NULL,
  `url` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `public_key` text COLLATE utf8mb4_unicode_ci,
  `canal_origem` varchar(255) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `ultima_visto` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `ativo` tinyint(1) NOT NULL DEFAULT '1',
  PRIMARY KEY (`peer_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `peers_publicacoes`
--

DROP TABLE IF EXISTS `peers_publicacoes`;
CREATE TABLE IF NOT EXISTS `peers_publicacoes` (
  `peer_id` varchar(128) COLLATE utf8mb4_unicode_ci NOT NULL,
  `publicacao_hash` varchar(64) COLLATE utf8mb4_unicode_ci NOT NULL,
  `registrado_em` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`peer_id`,`publicacao_hash`),
  KEY `idx_peers_pub_hash` (`publicacao_hash`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `publicacoes`
--

DROP TABLE IF EXISTS `publicacoes`;
CREATE TABLE IF NOT EXISTS `publicacoes` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `criador_id` bigint UNSIGNED NOT NULL,
  `tipo` enum('ordem','servico') COLLATE utf8mb4_unicode_ci NOT NULL,
  `titulo` varchar(191) COLLATE utf8mb4_unicode_ci NOT NULL,
  `descricao` text COLLATE utf8mb4_unicode_ci NOT NULL,
  `categoria_id` bigint UNSIGNED DEFAULT NULL,
  `cidade` varchar(120) COLLATE utf8mb4_unicode_ci NOT NULL,
  `cep` varchar(12) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `prazo` date DEFAULT NULL,
  `preco_sugerido` decimal(10,2) DEFAULT NULL,
  `status` enum('aberta','em_negociacao','contratada','concluida','cancelada','arquivada') COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'aberta',
  `hash_sync` varchar(64) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `assinatura` text COLLATE utf8mb4_unicode_ci,
  `canal_origem` varchar(255) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_publicacoes_tipo_status` (`tipo`,`status`),
  KEY `idx_publicacoes_criador` (`criador_id`),
  KEY `idx_publicacoes_categoria` (`categoria_id`),
  KEY `idx_publicacoes_cidade` (`cidade`),
  KEY `idx_publicacoes_hash` (`hash_sync`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `publicacoes_index`
--

DROP TABLE IF EXISTS `publicacoes_index`;
CREATE TABLE IF NOT EXISTS `publicacoes_index` (
  `hash` varchar(64) COLLATE utf8mb4_unicode_ci NOT NULL,
  `autor_id` bigint UNSIGNED NOT NULL,
  `autor_pubkey` text COLLATE utf8mb4_unicode_ci,
  `tipo` enum('ordem','servico') COLLATE utf8mb4_unicode_ci NOT NULL,
  `titulo` varchar(191) COLLATE utf8mb4_unicode_ci NOT NULL,
  `cidade` varchar(120) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `categoria` varchar(100) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `canal` varchar(120) COLLATE utf8mb4_unicode_ci NOT NULL,
  `criada_em` datetime NOT NULL,
  `expira_em` datetime DEFAULT NULL,
  `status` enum('ativa','expirada','removida') COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'ativa',
  PRIMARY KEY (`hash`),
  KEY `idx_canal_pub_status` (`status`,`canal`),
  KEY `idx_canal_pub_cidade` (`cidade`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Estrutura para tabela `usuarios`
--

DROP TABLE IF EXISTS `usuarios`;
CREATE TABLE IF NOT EXISTS `usuarios` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `papel` enum('user','vendedor','ambos') COLLATE utf8mb4_unicode_ci NOT NULL,
  `nome` varchar(191) COLLATE utf8mb4_unicode_ci NOT NULL,
  `cpf_cnpj` varchar(20) COLLATE utf8mb4_unicode_ci NOT NULL,
  `pin_hash` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `telefone` varchar(30) COLLATE utf8mb4_unicode_ci NOT NULL,
  `email` varchar(191) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `cidade` varchar(120) COLLATE utf8mb4_unicode_ci NOT NULL,
  `cep` varchar(12) COLLATE utf8mb4_unicode_ci NOT NULL,
  `logradouro` varchar(191) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `numero` varchar(20) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `bairro` varchar(120) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `uf` char(2) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `complemento` varchar(120) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `bio` text COLLATE utf8mb4_unicode_ci,
  `foto_perfil` text COLLATE utf8mb4_unicode_ci,
  `media_avaliacao` decimal(3,2) NOT NULL DEFAULT '0.00',
  `total_avaliacoes` int UNSIGNED NOT NULL DEFAULT '0',
  `verificado` tinyint(1) NOT NULL DEFAULT '0',
  `status_conta` enum('ativo','suspenso','banido') COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'ativo',
  `motivo_status` text COLLATE utf8mb4_unicode_ci,
  `status_alterado_em` datetime DEFAULT NULL,
  `status_alterado_por` bigint UNSIGNED DEFAULT NULL,
  `log_salt` varchar(64) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `log_key_enc` text COLLATE utf8mb4_unicode_ci,
  `verificacao_salt` varchar(64) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `verificacao_hash` varchar(128) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uq_usuarios_cpf_cnpj` (`cpf_cnpj`),
  KEY `fk_usuarios_alterado_por` (`status_alterado_por`)
) ENGINE=InnoDB AUTO_INCREMENT=2 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Despejando dados para a tabela `usuarios`
--

INSERT INTO `usuarios` (`id`, `papel`, `nome`, `cpf_cnpj`, `pin_hash`, `telefone`, `email`, `cidade`, `cep`, `logradouro`, `numero`, `bairro`, `uf`, `complemento`, `bio`, `foto_perfil`, `media_avaliacao`, `total_avaliacoes`, `verificado`, `status_conta`, `motivo_status`, `status_alterado_em`, `status_alterado_por`, `log_salt`, `log_key_enc`, `verificacao_salt`, `verificacao_hash`, `created_at`, `updated_at`) VALUES
(1, 'ambos', 'Teste User', '12345678901', '$2a$10$q97GUWz.SCPrNtiUIRqOFuTTPZ0rom2z5xWEYOdY5H5GIUM8d7owW', '+5519999000001', NULL, 'Campinas', '13010000', NULL, NULL, NULL, NULL, NULL, NULL, NULL, 0.00, 0, 0, 'ativo', NULL, NULL, NULL, '24a14a6156b67e52b7fd55aaa161bd1a', 'bPWQVACxuahi2MJId+Y6pveP+YTK30uT5IDlvW6iAR7VPGhUT3T7lsO/D/o0ycavhEwl86WrKRPdmc7jawp8+Gk8m/BNUcd3i/EnnNwIgkb2bvoLDaXOHwexi/g=', NULL, NULL, '2026-12-11 20:25:16', '2026-12-11 20:25:16');

--
-- Restrições para tabelas despejadas
--

--
-- Restrições para tabelas `acordos`
--
ALTER TABLE `acordos`
  ADD CONSTRAINT `fk_acordos_proponente` FOREIGN KEY (`proponente_id`) REFERENCES `usuarios` (`id`),
  ADD CONSTRAINT `fk_acordos_publicacao` FOREIGN KEY (`publicacao_id`) REFERENCES `publicacoes` (`id`);

--
-- Restrições para tabelas `avaliacoes`
--
ALTER TABLE `avaliacoes`
  ADD CONSTRAINT `fk_avaliacoes_acordo` FOREIGN KEY (`acordo_id`) REFERENCES `acordos` (`id`),
  ADD CONSTRAINT `fk_avaliacoes_avaliado` FOREIGN KEY (`avaliado_id`) REFERENCES `usuarios` (`id`),
  ADD CONSTRAINT `fk_avaliacoes_avaliador` FOREIGN KEY (`avaliador_id`) REFERENCES `usuarios` (`id`);

--
-- Restrições para tabelas `denuncias`
--
ALTER TABLE `denuncias`
  ADD CONSTRAINT `fk_denuncias_denunciante` FOREIGN KEY (`denunciante_id`) REFERENCES `usuarios` (`id`),
  ADD CONSTRAINT `fk_denuncias_moderador` FOREIGN KEY (`moderador_id`) REFERENCES `usuarios` (`id`);

--
-- Restrições para tabelas `historico_status`
--
ALTER TABLE `historico_status`
  ADD CONSTRAINT `fk_historico_autor` FOREIGN KEY (`autor_id`) REFERENCES `usuarios` (`id`);

--
-- Restrições para tabelas `log_entries`
--
ALTER TABLE `log_entries`
  ADD CONSTRAINT `fk_log_usuario` FOREIGN KEY (`usuario_id`) REFERENCES `usuarios` (`id`);

--
-- Restrições para tabelas `peers_publicacoes`
--
ALTER TABLE `peers_publicacoes`
  ADD CONSTRAINT `fk_pp_peer` FOREIGN KEY (`peer_id`) REFERENCES `peers` (`peer_id`),
  ADD CONSTRAINT `fk_pp_pub` FOREIGN KEY (`publicacao_hash`) REFERENCES `publicacoes_index` (`hash`);

--
-- Restrições para tabelas `publicacoes`
--
ALTER TABLE `publicacoes`
  ADD CONSTRAINT `fk_publicacoes_categoria` FOREIGN KEY (`categoria_id`) REFERENCES `categorias` (`id`),
  ADD CONSTRAINT `fk_publicacoes_criador` FOREIGN KEY (`criador_id`) REFERENCES `usuarios` (`id`);

--
-- Restrições para tabelas `usuarios`
--
ALTER TABLE `usuarios`
  ADD CONSTRAINT `fk_usuarios_alterado_por` FOREIGN KEY (`status_alterado_por`) REFERENCES `usuarios` (`id`);
COMMIT;

/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
