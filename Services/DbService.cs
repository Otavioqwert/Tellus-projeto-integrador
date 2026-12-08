using System.Data;
using System.Data.Common;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MySqlConnector;
using Tellus.Desktop.Models;

namespace Tellus.Desktop.Services;

public sealed class DbService
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private static string? _cachedConnectionString;
    private static bool _bancoInicializado;
    private static readonly SemaphoreSlim _initLock = new(1, 1);

    public sealed class DbConfig
    {
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 3306;
        public string Database { get; set; } = "tellus_wamp";
        public string User { get; set; } = "root";
        public string Password { get; set; } = "";
    }

    public static string GetConnectionString()
    {
        var env = Environment.GetEnvironmentVariable("TELLUS_MYSQL_CONN");
        if (!string.IsNullOrWhiteSpace(env))
            return env;

        if (_cachedConnectionString is not null)
            return _cachedConnectionString;

        var pasta = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Tellus");
        Directory.CreateDirectory(pasta);
        var cfgPath = Path.Combine(pasta, "db.json");

        DbConfig cfg;
        if (File.Exists(cfgPath))
        {
            try
            {
                cfg = JsonSerializer.Deserialize<DbConfig>(File.ReadAllText(cfgPath), _json) ?? new DbConfig();
            }
            catch
            {
                cfg = new DbConfig();
            }
        }
        else
        {
            cfg = new DbConfig();
            File.WriteAllText(cfgPath, JsonSerializer.Serialize(cfg, _json), Encoding.UTF8);
        }

        var builder = new MySqlConnectionStringBuilder
        {
            Server = cfg.Host,
            Port = (uint)cfg.Port,
            Database = cfg.Database,
            UserID = cfg.User,
            Password = cfg.Password,
            CharacterSet = "utf8mb4",
            AllowUserVariables = true
        };

        _cachedConnectionString = builder.ConnectionString;
        return _cachedConnectionString;
    }

    public async Task<MySqlConnection> OpenConnectionAsync()
    {
        await GarantirBancoInicializadoAsync();
        var conn = new MySqlConnection(GetConnectionString());
        await conn.OpenAsync();
        return conn;
    }

    private static async Task GarantirColunasMigracaoAsync(MySqlConnection conn, string dbName)
    {
        var cols = new[]
        {
            ("verificacao_salt", "VARCHAR(64) NULL"),
            ("verificacao_hash", "VARCHAR(128) NULL"),
            ("logradouro", "VARCHAR(191) NULL"),
            ("numero", "VARCHAR(20) NULL"),
            ("bairro", "VARCHAR(120) NULL"),
            ("uf", "CHAR(2) NULL"),
            ("complemento", "VARCHAR(120) NULL")
        };

        foreach (var (colName, colDef) in cols)
        {
            await using var check = new MySqlCommand(
                @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                  WHERE TABLE_SCHEMA = @db AND TABLE_NAME = 'usuarios' AND COLUMN_NAME = @col", conn);
            check.Parameters.AddWithValue("@db", dbName);
            check.Parameters.AddWithValue("@col", colName);
            var exists = Convert.ToInt64(await check.ExecuteScalarAsync()) > 0;
            if (!exists)
            {
                await using var alter = new MySqlCommand(
                    $"ALTER TABLE usuarios ADD COLUMN {colName} {colDef};", conn);
                await alter.ExecuteNonQueryAsync();
            }
        }
    }

    private static async Task GarantirBancoInicializadoAsync()
    {
        if (_bancoInicializado) return;

        await _initLock.WaitAsync();
        try
        {
            if (_bancoInicializado) return;

            var csb = new MySqlConnectionStringBuilder(GetConnectionString());
            var dbName = string.IsNullOrWhiteSpace(csb.Database) ? "tellus_wamp" : csb.Database;

            // Fast-path: se o banco e tabelas já existem e têm usuário, pula wamp-init.sql
            try
            {
                await using var fastConn = new MySqlConnection(csb.ConnectionString);
                await fastConn.OpenAsync();
                await using var fastCmd = new MySqlCommand("SELECT COUNT(*) FROM usuarios", fastConn);
                var count = Convert.ToInt64(await fastCmd.ExecuteScalarAsync());
                if (count > 0)
                {
                    await GarantirColunasMigracaoAsync(fastConn, dbName);
                    _bancoInicializado = true;
                    return;
                }
            }
            catch
            {
                // Banco ou tabela ainda não existem — segue inicialização completa abaixo
            }

            csb.Database = "";

            MySqlConnection? conn = null;
            try
            {
                conn = new MySqlConnection(csb.ConnectionString);
                await conn.OpenAsync();
            }
            catch (MySqlException) when (csb.Port == 3306 && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TELLUS_MYSQL_CONN")))
            {
                if (conn is not null) await conn.DisposeAsync();
                csb.Port = 3307;
                conn = new MySqlConnection(csb.ConnectionString);
                await conn.OpenAsync();

                // Atualiza cache e persiste porta 3307 em db.json para próximas aberturas serem instantâneas
                var fullCsb = new MySqlConnectionStringBuilder(GetConnectionString()) { Port = 3307 };
                _cachedConnectionString = fullCsb.ConnectionString;
                try
                {
                    var cfgPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Tellus", "db.json");
                    if (File.Exists(cfgPath))
                    {
                        var cfg = JsonSerializer.Deserialize<DbConfig>(File.ReadAllText(cfgPath), _json) ?? new DbConfig();
                        cfg.Port = 3307;
                        File.WriteAllText(cfgPath, JsonSerializer.Serialize(cfg, _json), Encoding.UTF8);
                    }
                }
                catch { }
            }
            catch (MySqlException ex)
            {
                if (conn is not null) await conn.DisposeAsync();
                throw new InvalidOperationException(
                    $"Não foi possível conectar ao MySQL/MariaDB do WAMP (portas 3306/3307). Verifique se o WampServer está ativo (ícone verde).\nDetalhe: {ex.Message}", ex);
            }

            await using var _connScope = conn;

            await using (var cmdDb = new MySqlCommand(
                $"CREATE DATABASE IF NOT EXISTS `{dbName.Replace("`", "")}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;",
                conn))
            {
                await cmdDb.ExecuteNonQueryAsync();
            }

            await conn.ChangeDatabaseAsync(dbName);

            var sqlPath = Path.Combine(AppContext.BaseDirectory, "Data", "wamp-init.sql");
            if (File.Exists(sqlPath))
            {
                var sql = await File.ReadAllTextAsync(sqlPath, Encoding.UTF8);
                foreach (var raw in sql.Split(';'))
                {
                    var stmt = string.Join("\n",
                        raw.Split('\n')
                           .Where(l => !l.TrimStart().StartsWith("--"))
                           .Select(l => l.TrimEnd('\r'))).Trim();

                    if (string.IsNullOrWhiteSpace(stmt)) continue;
                    if (stmt.StartsWith("CREATE DATABASE", StringComparison.OrdinalIgnoreCase)) continue;
                    if (stmt.StartsWith("USE ", StringComparison.OrdinalIgnoreCase)) continue;

                    await using var cmd = new MySqlCommand(stmt, conn);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            await using (var cmdCount = new MySqlCommand("SELECT COUNT(*) FROM usuarios", conn))
            {
                var total = Convert.ToInt64(await cmdCount.ExecuteScalarAsync());
                if (total == 0)
                {
                    var pinHash = BCrypt.Net.BCrypt.HashPassword("1234", 10);
                    var (salt, keyEnc) = GerarChaveLog("1234");
                    await using var cmdSeed = new MySqlCommand(
                        @"INSERT INTO usuarios
                            (papel, nome, cpf_cnpj, pin_hash, telefone, email, cidade, cep, status_conta, log_salt, log_key_enc)
                          VALUES
                            ('ambos', 'Teste User', '12345678901', @pin, '+5519999000001', NULL, 'Campinas', '13010000', 'ativo', @salt, @key)",
                        conn);
                    cmdSeed.Parameters.AddWithValue("@pin", pinHash);
                    cmdSeed.Parameters.AddWithValue("@salt", salt);
                    cmdSeed.Parameters.AddWithValue("@key", keyEnc);
                    await cmdSeed.ExecuteNonQueryAsync();
                }
            }

            await GarantirColunasMigracaoAsync(conn, dbName);
            _bancoInicializado = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    // =========================================================
    // CRIPTOGRAFIA (compatível com read.js / write.js)
    // =========================================================

    private static (string saltHex, string keyEncBase64) GerarChaveLog(string pin)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var saltHex = Convert.ToHexString(salt).ToLowerInvariant();
        var chaveLog = RandomNumberGenerator.GetBytes(32);
        var chaveLogHexBytes = Encoding.UTF8.GetBytes(Convert.ToHexString(chaveLog).ToLowerInvariant());

        var chaveDerivada = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(pin),
            salt,
            100_000,
            HashAlgorithmName.SHA256,
            32);

        var iv = RandomNumberGenerator.GetBytes(12);
        var enc = new byte[chaveLogHexBytes.Length];
        var tag = new byte[16];

        using (var aes = new AesGcm(chaveDerivada, 16))
        {
            aes.Encrypt(iv, chaveLogHexBytes, enc, tag);
        }

        var combinado = new byte[12 + 16 + enc.Length];
        Buffer.BlockCopy(iv, 0, combinado, 0, 12);
        Buffer.BlockCopy(tag, 0, combinado, 12, 16);
        Buffer.BlockCopy(enc, 0, combinado, 28, enc.Length);

        return (saltHex, Convert.ToBase64String(combinado));
    }

    private static string? DerivarChaveLog(string pin, string? saltHex, string? keyEncBase64)
    {
        if (string.IsNullOrWhiteSpace(saltHex) || string.IsNullOrWhiteSpace(keyEncBase64))
            return null;

        try
        {
            var salt = Convert.FromHexString(saltHex);
            var buf = Convert.FromBase64String(keyEncBase64);
            if (buf.Length <= 28) return null;

            var iv = buf.AsSpan(0, 12);
            var tag = buf.AsSpan(12, 16);
            var enc = buf.AsSpan(28);
            var plain = new byte[enc.Length];

            var chaveDerivada = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(pin),
                salt,
                100_000,
                HashAlgorithmName.SHA256,
                32);

            using (var aes = new AesGcm(chaveDerivada, 16))
            {
                aes.Decrypt(iv, enc, tag, plain);
            }

            var hex = Encoding.UTF8.GetString(plain);
            return Convert.ToBase64String(Convert.FromHexString(hex));
        }
        catch
        {
            return null;
        }
    }

    public static string GerarHashPublicacao(
        long criadorId, string tipo, string titulo, string descricao, string cidade, decimal? preco, string createdAtIso)
    {
        var chave = string.Join("|",
            criadorId,
            tipo,
            titulo,
            descricao ?? "",
            cidade ?? "",
            preco?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "",
            createdAtIso ?? "");

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(chave));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..32];
    }

    // =========================================================
    // USUÁRIOS & AUTENTICAÇÃO
    // =========================================================

    public async Task<LoginResultado> LoginAsync(string cpfCnpj, string pin)
    {
        var cpfLimpo = new string(cpfCnpj.Where(char.IsDigit).ToArray());

        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"SELECT id, papel, nome, cpf_cnpj, pin_hash, telefone, email, cidade, cep, bio, foto_perfil,
                     media_avaliacao, total_avaliacoes, verificado, status_conta, motivo_status,
                     log_salt, log_key_enc
              FROM usuarios
              WHERE cpf_cnpj = @cpf
              LIMIT 1", conn);
        cmd.Parameters.AddWithValue("@cpf", cpfLimpo);

        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync())
            return new LoginResultado(false, "nao_encontrado", null, null);

        var statusConta = r.GetString("status_conta");
        if (statusConta != "ativo")
            return new LoginResultado(false, statusConta, null, null);

        var pinHash = r.GetString("pin_hash");
        if (!BCrypt.Net.BCrypt.Verify(pin, pinHash))
            return new LoginResultado(false, "pin_incorreto", null, null);

        var usuario = LerUsuario(r);
        var logSalt = r.IsDBNull(r.GetOrdinal("log_salt")) ? null : r.GetString("log_salt");
        var logKeyEnc = r.IsDBNull(r.GetOrdinal("log_key_enc")) ? null : r.GetString("log_key_enc");
        var logKey = DerivarChaveLog(pin, logSalt, logKeyEnc);

        return new LoginResultado(true, null, usuario, logKey);
    }

    public async Task<Usuario?> ObterUsuarioPorIdAsync(long id)
    {
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"SELECT id, papel, nome, cpf_cnpj, telefone, email, cidade, cep, bio, foto_perfil,
                     media_avaliacao, total_avaliacoes, verificado, status_conta, motivo_status
              FROM usuarios
              WHERE id = @id
              LIMIT 1", conn);
        cmd.Parameters.AddWithValue("@id", id);

        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? LerUsuario(r) : null;
    }

    public async Task<(Usuario usuario, string? logKey)> CadastrarUsuarioAsync(
        string papel, string nome, string cpfCnpj, string pin,
        string telefone, string? email, string cidade, string cep,
        string? verificacaoSalt = null, string? verificacaoHash = null,
        string? logradouro = null, string? numero = null, string? bairro = null,
        string? uf = null, string? complemento = null)
    {
        var cpfLimpo = new string(cpfCnpj.Where(char.IsDigit).ToArray());
        var cepLimpo = new string(cep.Where(char.IsDigit).ToArray());
        var pinHash = BCrypt.Net.BCrypt.HashPassword(pin, 10);
        var (logSalt, logKeyEnc) = GerarChaveLog(pin);
        var logKey = DerivarChaveLog(pin, logSalt, logKeyEnc);

        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"INSERT INTO usuarios
                (papel, nome, cpf_cnpj, pin_hash, telefone, email, cidade, cep,
                 logradouro, numero, bairro, uf, complemento,
                 status_conta, log_salt, log_key_enc, verificacao_salt, verificacao_hash)
              VALUES
                (@papel, @nome, @cpf, @pin_hash, @tel, @email, @cidade, @cep,
                 @logradouro, @numero, @bairro, @uf, @complemento,
                 'ativo', @salt, @key_enc, @vsalt, @vhash)", conn);
        cmd.Parameters.AddWithValue("@papel", papel);
        cmd.Parameters.AddWithValue("@nome", nome.Trim());
        cmd.Parameters.AddWithValue("@cpf", cpfLimpo);
        cmd.Parameters.AddWithValue("@pin_hash", pinHash);
        cmd.Parameters.AddWithValue("@tel", telefone.Trim());
        cmd.Parameters.AddWithValue("@email", string.IsNullOrWhiteSpace(email) ? DBNull.Value : email.Trim());
        cmd.Parameters.AddWithValue("@cidade", cidade.Trim());
        cmd.Parameters.AddWithValue("@cep", cepLimpo);
        cmd.Parameters.AddWithValue("@logradouro", string.IsNullOrWhiteSpace(logradouro) ? DBNull.Value : logradouro.Trim());
        cmd.Parameters.AddWithValue("@numero", string.IsNullOrWhiteSpace(numero) ? DBNull.Value : numero.Trim());
        cmd.Parameters.AddWithValue("@bairro", string.IsNullOrWhiteSpace(bairro) ? DBNull.Value : bairro.Trim());
        cmd.Parameters.AddWithValue("@uf", string.IsNullOrWhiteSpace(uf) ? DBNull.Value : uf.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@complemento", string.IsNullOrWhiteSpace(complemento) ? DBNull.Value : complemento.Trim());
        cmd.Parameters.AddWithValue("@salt", logSalt);
        cmd.Parameters.AddWithValue("@key_enc", logKeyEnc);
        cmd.Parameters.AddWithValue("@vsalt", (object?)verificacaoSalt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@vhash", (object?)verificacaoHash ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
        var id = cmd.LastInsertedId;

        var usuario = await ObterUsuarioPorIdAsync(id)
            ?? throw new InvalidOperationException("Usuário criado, mas não foi possível carregá-lo.");
        return (usuario, logKey);
    }

    // =========================================================
    // CATEGORIAS & FEED
    // =========================================================

    public async Task<List<Categoria>> ListarCategoriasAsync()
    {
        var lista = new List<Categoria>();
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"SELECT id, nome, slug, icone, ordem, ativo
              FROM categorias
              WHERE ativo = 1
              ORDER BY ordem, nome", conn);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new Categoria
            {
                Id = r.GetInt64("id"),
                Nome = r.GetString("nome"),
                Slug = r.GetString("slug"),
                Icone = GetNullableString(r, "icone"),
                Ordem = r.GetInt32("ordem"),
                Ativo = r.GetBoolean("ativo")
            });
        }
        return lista;
    }

    public async Task<List<Publicacao>> ListarFeedAsync(string? tipo, long usuarioId)
    {
        var lista = new List<Publicacao>();
        await using var conn = await OpenConnectionAsync();

        var sql = new StringBuilder(
            @"SELECT
                p.id, p.criador_id, p.tipo, p.titulo, p.descricao, p.categoria_id,
                p.cidade, p.cep, DATE_FORMAT(p.prazo, '%Y-%m-%d') AS prazo, p.preco_sugerido,
                p.status, DATE_FORMAT(p.created_at, '%Y-%m-%d %H:%i:%s') AS created_at,
                DATE_FORMAT(p.updated_at, '%Y-%m-%d %H:%i:%s') AS updated_at,
                c.nome AS categoria_nome,
                c.icone AS categoria_icone,
                u.nome AS criador_nome,
                u.cidade AS criador_cidade,
                u.media_avaliacao AS criador_media,
                u.total_avaliacoes AS criador_total_aval,
                u.verificado AS criador_verificado,
                (SELECT COUNT(*) FROM acordos a WHERE a.publicacao_id = p.id) AS total_propostas,
                (SELECT COUNT(*) FROM acordos a WHERE a.publicacao_id = p.id AND a.proponente_id = @uid) AS ja_propos
              FROM publicacoes p
              LEFT JOIN categorias c ON c.id = p.categoria_id
              INNER JOIN usuarios u ON u.id = p.criador_id
              WHERE p.status IN ('aberta', 'em_negociacao')
                AND p.criador_id <> @uid");

        if (!string.IsNullOrWhiteSpace(tipo))
            sql.Append(" AND p.tipo = @tipo");

        sql.Append(" ORDER BY p.created_at DESC LIMIT 100");

        await using var cmd = new MySqlCommand(sql.ToString(), conn);
        cmd.Parameters.AddWithValue("@uid", usuarioId);
        if (!string.IsNullOrWhiteSpace(tipo))
            cmd.Parameters.AddWithValue("@tipo", tipo);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new Publicacao
            {
                Id = r.GetInt64("id"),
                CriadorId = r.GetInt64("criador_id"),
                Tipo = r.GetString("tipo"),
                Titulo = r.GetString("titulo"),
                Descricao = r.GetString("descricao"),
                CategoriaId = GetNullableInt64(r, "categoria_id"),
                Cidade = r.GetString("cidade"),
                Cep = GetNullableString(r, "cep"),
                Prazo = GetNullableString(r, "prazo"),
                PrecoSugerido = GetNullableDecimal(r, "preco_sugerido"),
                Status = r.GetString("status"),
                CreatedAt = r.GetString("created_at"),
                UpdatedAt = r.GetString("updated_at"),
                CategoriaNome = GetNullableString(r, "categoria_nome"),
                CategoriaIcone = GetNullableString(r, "categoria_icone"),
                CriadorNome = GetNullableString(r, "criador_nome"),
                CriadorCidade = GetNullableString(r, "criador_cidade"),
                CriadorMedia = GetNullableDecimal(r, "criador_media"),
                CriadorTotalAval = GetNullableInt32(r, "criador_total_aval"),
                CriadorVerificado = r.GetBoolean("criador_verificado"),
                TotalPropostas = Convert.ToInt32(r.GetInt64("total_propostas")),
                JaPropos = Convert.ToInt32(r.GetInt64("ja_propos"))
            });
        }
        return lista;
    }

    public async Task<List<Publicacao>> ListarMinhasPublicacoesAsync(long usuarioId)
    {
        var lista = new List<Publicacao>();
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"SELECT
                p.id, p.criador_id, p.tipo, p.titulo, p.descricao, p.categoria_id,
                p.cidade, p.cep, DATE_FORMAT(p.prazo, '%Y-%m-%d') AS prazo, p.preco_sugerido,
                p.status, DATE_FORMAT(p.created_at, '%Y-%m-%d %H:%i:%s') AS created_at,
                DATE_FORMAT(p.updated_at, '%Y-%m-%d %H:%i:%s') AS updated_at,
                c.nome AS categoria_nome,
                c.icone AS categoria_icone,
                (SELECT COUNT(*) FROM acordos a WHERE a.publicacao_id = p.id) AS total_propostas,
                (SELECT COUNT(*) FROM acordos a WHERE a.publicacao_id = p.id
                  AND a.status IN ('aceito','em_andamento','concluido')) AS tem_contratacao
              FROM publicacoes p
              LEFT JOIN categorias c ON c.id = p.categoria_id
              WHERE p.criador_id = @uid
              ORDER BY p.created_at DESC", conn);
        cmd.Parameters.AddWithValue("@uid", usuarioId);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new Publicacao
            {
                Id = r.GetInt64("id"),
                CriadorId = r.GetInt64("criador_id"),
                Tipo = r.GetString("tipo"),
                Titulo = r.GetString("titulo"),
                Descricao = r.GetString("descricao"),
                CategoriaId = GetNullableInt64(r, "categoria_id"),
                Cidade = r.GetString("cidade"),
                Cep = GetNullableString(r, "cep"),
                Prazo = GetNullableString(r, "prazo"),
                PrecoSugerido = GetNullableDecimal(r, "preco_sugerido"),
                Status = r.GetString("status"),
                CreatedAt = r.GetString("created_at"),
                UpdatedAt = r.GetString("updated_at"),
                CategoriaNome = GetNullableString(r, "categoria_nome"),
                CategoriaIcone = GetNullableString(r, "categoria_icone"),
                TotalPropostas = Convert.ToInt32(r.GetInt64("total_propostas")),
                TemContratacao = Convert.ToInt32(r.GetInt64("tem_contratacao"))
            });
        }
        return lista;
    }

    public async Task<long> CriarPublicacaoAsync(
        long criadorId, string tipo, string titulo, string descricao,
        long? categoriaId, string cidade, string? cep, DateTime? prazo, decimal? precoSugerido)
    {
        var agoraIso = DateTime.UtcNow.ToString("O");
        var hashSync = GerarHashPublicacao(criadorId, tipo, titulo.Trim(), descricao.Trim(), cidade.Trim(), precoSugerido, agoraIso);

        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"INSERT INTO publicacoes
                (criador_id, tipo, titulo, descricao, categoria_id, cidade, cep, prazo, preco_sugerido, status, hash_sync)
              VALUES
                (@criador_id, @tipo, @titulo, @descricao, @categoria_id, @cidade, @cep, @prazo, @preco, 'aberta', @hash)", conn);
        cmd.Parameters.AddWithValue("@criador_id", criadorId);
        cmd.Parameters.AddWithValue("@tipo", tipo);
        cmd.Parameters.AddWithValue("@titulo", titulo.Trim());
        cmd.Parameters.AddWithValue("@descricao", descricao.Trim());
        cmd.Parameters.AddWithValue("@categoria_id", categoriaId.HasValue ? categoriaId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@cidade", cidade.Trim());
        cmd.Parameters.AddWithValue("@cep", string.IsNullOrWhiteSpace(cep) ? DBNull.Value : cep);
        cmd.Parameters.AddWithValue("@prazo", prazo.HasValue ? prazo.Value.ToString("yyyy-MM-dd") : DBNull.Value);
        cmd.Parameters.AddWithValue("@preco", precoSugerido.HasValue ? precoSugerido.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@hash", hashSync);

        await cmd.ExecuteNonQueryAsync();
        return cmd.LastInsertedId;
    }

    public async Task CancelarPublicacaoAsync(long publicacaoId, long autorId)
    {
        await using var conn = await OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        string? statusAtual;
        long criadorId;
        await using (var q = new MySqlCommand(
            "SELECT status, criador_id FROM publicacoes WHERE id = @id FOR UPDATE", conn, tx))
        {
            q.Parameters.AddWithValue("@id", publicacaoId);
            await using var r = await q.ExecuteReaderAsync();
            if (!await r.ReadAsync())
                throw new InvalidOperationException("Publicação não encontrada.");
            statusAtual = r.GetString("status");
            criadorId = r.GetInt64("criador_id");
        }

        if (criadorId != autorId)
            throw new InvalidOperationException("Apenas o autor pode cancelar esta publicação.");
        if (statusAtual is not ("aberta" or "em_negociacao"))
            throw new InvalidOperationException($"Publicação em status '{statusAtual}' não pode ser cancelada.");

        await using (var u = new MySqlCommand(
            "UPDATE publicacoes SET status = 'cancelada' WHERE id = @id", conn, tx))
        {
            u.Parameters.AddWithValue("@id", publicacaoId);
            await u.ExecuteNonQueryAsync();
        }

        await InserirHistoricoAsync(conn, tx, "publicacao", publicacaoId, statusAtual, "cancelada", autorId);

        // Cancela acordos ainda pendentes vinculados à publicação
        var acordosParaCancelar = new List<(long id, string status)>();
        await using (var qa = new MySqlCommand(
            "SELECT id, status FROM acordos WHERE publicacao_id = @pid AND status IN ('proposto','aceito','em_andamento') FOR UPDATE",
            conn, tx))
        {
            qa.Parameters.AddWithValue("@pid", publicacaoId);
            await using var ra = await qa.ExecuteReaderAsync();
            while (await ra.ReadAsync())
                acordosParaCancelar.Add((ra.GetInt64("id"), ra.GetString("status")));
        }

        foreach (var (acordoId, st) in acordosParaCancelar)
        {
            await using var ua = new MySqlCommand(
                "UPDATE acordos SET status = 'cancelado' WHERE id = @id", conn, tx);
            ua.Parameters.AddWithValue("@id", acordoId);
            await ua.ExecuteNonQueryAsync();
            await InserirHistoricoAsync(conn, tx, "acordo", acordoId, st, "cancelado", autorId);
        }

        await tx.CommitAsync();
    }

    // =========================================================
    // ACORDOS (COM MÁQUINA DE ESTADOS TRANSACIONAL)
    // =========================================================

    public async Task<List<Acordo>> ListarMeusAcordosAsync(long usuarioId)
    {
        var lista = new List<Acordo>();
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"SELECT
                a.id, a.publicacao_id, a.proponente_id, a.valor_proposto, a.mensagem, a.status,
                DATE_FORMAT(a.created_at, '%Y-%m-%d %H:%i:%s') AS created_at,
                DATE_FORMAT(a.updated_at, '%Y-%m-%d %H:%i:%s') AS updated_at,
                p.titulo AS publicacao_titulo,
                p.tipo AS publicacao_tipo,
                p.cidade AS publicacao_cidade,
                dono.id AS dono_id,
                dono.nome AS dono_nome,
                prop.nome AS proponente_nome,
                CASE WHEN a.proponente_id = @uid THEN 'enviado' ELSE 'recebido' END AS direcao
              FROM acordos a
              INNER JOIN publicacoes p ON p.id = a.publicacao_id
              INNER JOIN usuarios dono ON dono.id = p.criador_id
              INNER JOIN usuarios prop ON prop.id = a.proponente_id
              WHERE a.proponente_id = @uid OR p.criador_id = @uid
              ORDER BY a.created_at DESC", conn);
        cmd.Parameters.AddWithValue("@uid", usuarioId);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new Acordo
            {
                Id = r.GetInt64("id"),
                PublicacaoId = r.GetInt64("publicacao_id"),
                ProponenteId = r.GetInt64("proponente_id"),
                ValorProposto = GetNullableDecimal(r, "valor_proposto"),
                Mensagem = GetNullableString(r, "mensagem"),
                Status = r.GetString("status"),
                CreatedAt = r.GetString("created_at"),
                UpdatedAt = r.GetString("updated_at"),
                PublicacaoTitulo = GetNullableString(r, "publicacao_titulo"),
                PublicacaoTipo = GetNullableString(r, "publicacao_tipo"),
                PublicacaoCidade = GetNullableString(r, "publicacao_cidade"),
                DonoId = r.GetInt64("dono_id"),
                DonoNome = GetNullableString(r, "dono_nome"),
                ProponenteNome = GetNullableString(r, "proponente_nome"),
                Direcao = GetNullableString(r, "direcao")
            });
        }
        return lista;
    }

    public async Task ProporAcordoAsync(long publicacaoId, long proponenteId, decimal? valorProposto, string? mensagem)
    {
        await using var conn = await OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        string pubStatus;
        long criadorId;
        await using (var q = new MySqlCommand(
            "SELECT status, criador_id FROM publicacoes WHERE id = @pid FOR UPDATE", conn, tx))
        {
            q.Parameters.AddWithValue("@pid", publicacaoId);
            await using var r = await q.ExecuteReaderAsync();
            if (!await r.ReadAsync())
                throw new InvalidOperationException("Publicação não encontrada.");
            pubStatus = r.GetString("status");
            criadorId = r.GetInt64("criador_id");
        }

        if (criadorId == proponenteId)
            throw new InvalidOperationException("Você não pode propor na própria publicação.");
        if (pubStatus is not ("aberta" or "em_negociacao"))
            throw new InvalidOperationException($"Esta publicação está '{pubStatus}' e não aceita novas propostas.");

        await using (var ins = new MySqlCommand(
            @"INSERT INTO acordos (publicacao_id, proponente_id, valor_proposto, mensagem, status)
              VALUES (@pid, @uid, @valor, @msg, 'proposto')", conn, tx))
        {
            ins.Parameters.AddWithValue("@pid", publicacaoId);
            ins.Parameters.AddWithValue("@uid", proponenteId);
            ins.Parameters.AddWithValue("@valor", valorProposto.HasValue ? valorProposto.Value : DBNull.Value);
            ins.Parameters.AddWithValue("@msg", string.IsNullOrWhiteSpace(mensagem) ? DBNull.Value : mensagem.Trim());
            await ins.ExecuteNonQueryAsync();
        }

        if (pubStatus == "aberta")
        {
            await using var upd = new MySqlCommand(
                "UPDATE publicacoes SET status = 'em_negociacao' WHERE id = @pid", conn, tx);
            upd.Parameters.AddWithValue("@pid", publicacaoId);
            await upd.ExecuteNonQueryAsync();
            await InserirHistoricoAsync(conn, tx, "publicacao", publicacaoId, "aberta", "em_negociacao", proponenteId);
        }

        await tx.CommitAsync();
    }

    public async Task MudarStatusAcordoAsync(long acordoId, string novoStatus, long autorId)
    {
        await using var conn = await OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        string statusAtual;
        long publicacaoId;
        long proponenteId;
        long donoId;
        string pubStatus;

        await using (var q = new MySqlCommand(
            @"SELECT a.status, a.publicacao_id, a.proponente_id, p.criador_id, p.status AS pub_status
              FROM acordos a
              INNER JOIN publicacoes p ON p.id = a.publicacao_id
              WHERE a.id = @aid
              FOR UPDATE", conn, tx))
        {
            q.Parameters.AddWithValue("@aid", acordoId);
            await using var r = await q.ExecuteReaderAsync();
            if (!await r.ReadAsync())
                throw new InvalidOperationException("Acordo não encontrado.");

            statusAtual = r.GetString("status");
            publicacaoId = r.GetInt64("publicacao_id");
            proponenteId = r.GetInt64("proponente_id");
            donoId = r.GetInt64("criador_id");
            pubStatus = r.GetString("pub_status");
        }

        if (autorId != donoId && autorId != proponenteId)
            throw new InvalidOperationException("Você não participa deste acordo.");

        var transicaoValida = (statusAtual, novoStatus) switch
        {
            ("proposto", "aceito")       => autorId == donoId,
            ("proposto", "recusado")     => autorId == donoId,
            ("proposto", "cancelado")    => autorId == proponenteId || autorId == donoId,
            ("aceito", "em_andamento")   => true,
            ("aceito", "concluido")      => true,
            ("aceito", "cancelado")      => true,
            ("em_andamento", "concluido")=> true,
            ("em_andamento", "cancelado")=> true,
            _ => false
        };

        if (!transicaoValida)
            throw new InvalidOperationException($"Transição inválida: '{statusAtual}' → '{novoStatus}'.");

        await using (var u = new MySqlCommand(
            "UPDATE acordos SET status = @novo WHERE id = @aid", conn, tx))
        {
            u.Parameters.AddWithValue("@novo", novoStatus);
            u.Parameters.AddWithValue("@aid", acordoId);
            await u.ExecuteNonQueryAsync();
        }
        await InserirHistoricoAsync(conn, tx, "acordo", acordoId, statusAtual, novoStatus, autorId);

        if (novoStatus == "aceito")
        {
            // Recusa automaticamente outras propostas pendentes da mesma publicação
            var outros = new List<long>();
            await using (var qo = new MySqlCommand(
                "SELECT id FROM acordos WHERE publicacao_id = @pid AND id <> @aid AND status = 'proposto' FOR UPDATE",
                conn, tx))
            {
                qo.Parameters.AddWithValue("@pid", publicacaoId);
                qo.Parameters.AddWithValue("@aid", acordoId);
                await using var ro = await qo.ExecuteReaderAsync();
                while (await ro.ReadAsync()) outros.Add(ro.GetInt64("id"));
            }

            foreach (var outroId in outros)
            {
                await using var uo = new MySqlCommand(
                    "UPDATE acordos SET status = 'recusado' WHERE id = @id", conn, tx);
                uo.Parameters.AddWithValue("@id", outroId);
                await uo.ExecuteNonQueryAsync();
                await InserirHistoricoAsync(conn, tx, "acordo", outroId, "proposto", "recusado", autorId);
            }

            if (pubStatus != "contratada")
            {
                await using var up = new MySqlCommand(
                    "UPDATE publicacoes SET status = 'contratada' WHERE id = @pid", conn, tx);
                up.Parameters.AddWithValue("@pid", publicacaoId);
                await up.ExecuteNonQueryAsync();
                await InserirHistoricoAsync(conn, tx, "publicacao", publicacaoId, pubStatus, "contratada", autorId);
            }
        }
        else if (novoStatus == "concluido")
        {
            if (pubStatus != "concluida")
            {
                await using var up = new MySqlCommand(
                    "UPDATE publicacoes SET status = 'concluida' WHERE id = @pid", conn, tx);
                up.Parameters.AddWithValue("@pid", publicacaoId);
                await up.ExecuteNonQueryAsync();
                await InserirHistoricoAsync(conn, tx, "publicacao", publicacaoId, pubStatus, "concluida", autorId);
            }
        }
        else if (novoStatus is "recusado" or "cancelado")
        {
            await using var qc = new MySqlCommand(
                "SELECT COUNT(*) FROM acordos WHERE publicacao_id = @pid AND status IN ('proposto','aceito','em_andamento')",
                conn, tx);
            qc.Parameters.AddWithValue("@pid", publicacaoId);
            var ativos = Convert.ToInt64(await qc.ExecuteScalarAsync());

            if (ativos == 0 && pubStatus is "em_negociacao" or "contratada")
            {
                await using var up = new MySqlCommand(
                    "UPDATE publicacoes SET status = 'aberta' WHERE id = @pid", conn, tx);
                up.Parameters.AddWithValue("@pid", publicacaoId);
                await up.ExecuteNonQueryAsync();
                await InserirHistoricoAsync(conn, tx, "publicacao", publicacaoId, pubStatus, "aberta", autorId);
            }
        }

        await tx.CommitAsync();
    }

    // =========================================================
    // SINCRONIZAÇÃO & CACHE
    // =========================================================

    public async Task<List<PublicacaoSyncItem>> ListarPendentesSyncAsync(long usuarioId)
    {
        var lista = new List<PublicacaoSyncItem>();
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"SELECT p.id, p.criador_id, p.tipo, p.titulo, p.descricao, p.cidade, p.preco_sugerido,
                     p.hash_sync, p.assinatura, DATE_FORMAT(p.created_at, '%Y-%m-%dT%H:%i:%sZ') AS created_at,
                     c.slug AS categoria_slug
              FROM publicacoes p
              LEFT JOIN categorias c ON c.id = p.categoria_id
              WHERE p.criador_id = @uid
                AND p.status IN ('aberta', 'em_negociacao')
                AND (p.canal_origem IS NULL OR p.canal_origem = '')
              ORDER BY p.created_at DESC", conn);
        cmd.Parameters.AddWithValue("@uid", usuarioId);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var id = r.GetInt64("id");
            var criadorId = r.GetInt64("criador_id");
            var tipo = r.GetString("tipo");
            var titulo = r.GetString("titulo");
            var descricao = r.GetString("descricao");
            var cidade = r.GetString("cidade");
            var preco = GetNullableDecimal(r, "preco_sugerido");
            var createdAt = r.GetString("created_at");
            var hash = GetNullableString(r, "hash_sync")
                ?? GerarHashPublicacao(criadorId, tipo, titulo, descricao, cidade, preco, createdAt);

            lista.Add(new PublicacaoSyncItem(
                id, criadorId, tipo, titulo, descricao, cidade, preco,
                GetNullableString(r, "categoria_slug"),
                hash,
                GetNullableString(r, "assinatura"),
                createdAt));
        }
        return lista;
    }

    public async Task MarcarCanalSincronizadoAsync(long publicacaoId, string hashSync, string canalUrl)
    {
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE publicacoes SET hash_sync = @hash, canal_origem = @canal WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("@hash", hashSync);
        cmd.Parameters.AddWithValue("@canal", canalUrl);
        cmd.Parameters.AddWithValue("@id", publicacaoId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task GravarCacheAsync(
        string hash, long? publicacaoId, long autorId, string? autorPubkey,
        string conteudoJson, string? assinatura, string? canalOrigem, string origem, int ttlHoras)
    {
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"INSERT INTO cache_publicacoes
                (hash, publicacao_id, autor_id, autor_pubkey, conteudo_json, assinatura, canal_origem, origem, expira_em)
              VALUES
                (@hash, @pub_id, @autor_id, @pubkey, @json, @ass, @canal, @origem,
                 IF(@ttl > 0, DATE_ADD(UTC_TIMESTAMP(), INTERVAL @ttl HOUR), NULL))
              ON DUPLICATE KEY UPDATE
                conteudo_json = VALUES(conteudo_json),
                assinatura = VALUES(assinatura),
                canal_origem = VALUES(canal_origem),
                origem = VALUES(origem),
                viu_em = UTC_TIMESTAMP(),
                expira_em = VALUES(expira_em)", conn);
        cmd.Parameters.AddWithValue("@hash", hash);
        cmd.Parameters.AddWithValue("@pub_id", publicacaoId.HasValue ? publicacaoId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@autor_id", autorId);
        cmd.Parameters.AddWithValue("@pubkey", (object?)autorPubkey ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@json", conteudoJson);
        cmd.Parameters.AddWithValue("@ass", (object?)assinatura ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@canal", (object?)canalOrigem ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@origem", origem);
        cmd.Parameters.AddWithValue("@ttl", ttlHoras);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<CacheEntry>> ListarCacheAsync(string? tipo = null, string? cidade = null)
    {
        var lista = new List<CacheEntry>();
        await using var conn = await OpenConnectionAsync();

        var sql = new StringBuilder(
            @"SELECT hash, publicacao_id, autor_id, autor_pubkey, conteudo_json, assinatura,
                     canal_origem, origem,
                     DATE_FORMAT(viu_em, '%Y-%m-%d %H:%i:%s') AS viu_em,
                     DATE_FORMAT(expira_em, '%Y-%m-%d %H:%i:%s') AS expira_em
              FROM cache_publicacoes
              WHERE (expira_em IS NULL OR expira_em > UTC_TIMESTAMP())");

        if (!string.IsNullOrWhiteSpace(tipo))
            sql.Append(" AND JSON_UNQUOTE(JSON_EXTRACT(conteudo_json, '$.tipo')) = @tipo");
        if (!string.IsNullOrWhiteSpace(cidade))
            sql.Append(" AND LOWER(JSON_UNQUOTE(JSON_EXTRACT(conteudo_json, '$.cidade'))) LIKE @cidade");

        sql.Append(" ORDER BY viu_em DESC LIMIT 200");

        await using var cmd = new MySqlCommand(sql.ToString(), conn);
        if (!string.IsNullOrWhiteSpace(tipo))
            cmd.Parameters.AddWithValue("@tipo", tipo);
        if (!string.IsNullOrWhiteSpace(cidade))
            cmd.Parameters.AddWithValue("@cidade", $"%{cidade.Trim().ToLowerInvariant()}%");

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            using var doc = JsonDocument.Parse(r.GetString("conteudo_json"));
            lista.Add(new CacheEntry
            {
                Hash = r.GetString("hash"),
                PublicacaoId = GetNullableInt64(r, "publicacao_id"),
                AutorId = r.GetInt64("autor_id"),
                AutorPubkey = GetNullableString(r, "autor_pubkey"),
                Conteudo = doc.RootElement.Clone(),
                Assinatura = GetNullableString(r, "assinatura"),
                CanalOrigem = GetNullableString(r, "canal_origem"),
                Origem = GetNullableString(r, "origem"),
                ViuEm = r.GetString("viu_em"),
                ExpiraEm = GetNullableString(r, "expira_em")
            });
        }
        return lista;
    }

    public async Task<List<string>> ListarHashesCacheAsync()
    {
        var lista = new List<string>();
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            "SELECT hash FROM cache_publicacoes WHERE expira_em IS NULL OR expira_em > UTC_TIMESTAMP()", conn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lista.Add(r.GetString("hash"));
        return lista;
    }

    public async Task<int> ExpirarCacheAsync()
    {
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            "DELETE FROM cache_publicacoes WHERE expira_em IS NOT NULL AND expira_em < UTC_TIMESTAMP()", conn);
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task RegistrarPeerAsync(string peerId, string url, string? pubkey = null)
    {
        await using var conn = await OpenConnectionAsync();
        await using var cmd = new MySqlCommand(
            @"INSERT INTO peers_conhecidos (peer_id, url, public_key, ultima_visto, ativo)
              VALUES (@pid, @url, @pub, UTC_TIMESTAMP(), 1)
              ON DUPLICATE KEY UPDATE
                url = VALUES(url),
                public_key = VALUES(public_key),
                ultima_visto = UTC_TIMESTAMP(),
                ativo = 1", conn);
        cmd.Parameters.AddWithValue("@pid", peerId);
        cmd.Parameters.AddWithValue("@url", url);
        cmd.Parameters.AddWithValue("@pub", (object?)pubkey ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    // =========================================================
    // EXPORTAÇÃO JSON (compatível com formato Tellus)
    // =========================================================

    public async Task<string> ExportarAsync(string caminhoDestino)
    {
        var tabelas = new[] { "usuarios", "categorias", "publicacoes", "acordos", "avaliacoes", "historico_status", "denuncias" };
        var export = new Dictionary<string, object?>
        {
            ["versao"] = 2,
            ["origem"] = Environment.MachineName,
            ["gerado_em"] = DateTime.UtcNow.ToString("O")
        };

        var dadosTabelas = new Dictionary<string, List<Dictionary<string, object?>>>();
        await using var conn = await OpenConnectionAsync();

        foreach (var t in tabelas)
        {
            var rows = new List<Dictionary<string, object?>>();
            var sql = t == "usuarios"
                ? "SELECT id, papel, nome, cpf_cnpj, telefone, email, cidade, cep, bio, foto_perfil, media_avaliacao, total_avaliacoes, verificado, status_conta, created_at, updated_at FROM usuarios"
                : $"SELECT * FROM `{t}`";

            await using var cmd = new MySqlCommand(sql, conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var row = new Dictionary<string, object?>();
                for (int i = 0; i < r.FieldCount; i++)
                    row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
                rows.Add(row);
            }
            dadosTabelas[t] = rows;
        }

        export["tabelas"] = dadosTabelas;
        await File.WriteAllTextAsync(caminhoDestino, JsonSerializer.Serialize(export, _json), Encoding.UTF8);
        return caminhoDestino;
    }

    // =========================================================
    // HELPERS
    // =========================================================

    private static async Task InserirHistoricoAsync(
        MySqlConnection conn, MySqlTransaction tx,
        string entidade, long entidadeId, string? anterior, string novo, long? autorId)
    {
        await using var cmd = new MySqlCommand(
            @"INSERT INTO historico_status (entidade, entidade_id, status_anterior, status_novo, autor_id)
              VALUES (@ent, @eid, @ant, @novo, @autor)", conn, tx);
        cmd.Parameters.AddWithValue("@ent", entidade);
        cmd.Parameters.AddWithValue("@eid", entidadeId);
        cmd.Parameters.AddWithValue("@ant", (object?)anterior ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@novo", novo);
        cmd.Parameters.AddWithValue("@autor", autorId.HasValue ? autorId.Value : DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    private static Usuario LerUsuario(DbDataReader r) => new()
    {
        Id = r.GetInt64(r.GetOrdinal("id")),
        Papel = r.GetString(r.GetOrdinal("papel")),
        Nome = r.GetString(r.GetOrdinal("nome")),
        CpfCnpj = r.GetString(r.GetOrdinal("cpf_cnpj")),
        Telefone = r.GetString(r.GetOrdinal("telefone")),
        Email = GetNullableString(r, "email"),
        Cidade = r.GetString(r.GetOrdinal("cidade")),
        Cep = r.GetString(r.GetOrdinal("cep")),
        Bio = GetNullableString(r, "bio"),
        FotoPerfil = GetNullableString(r, "foto_perfil"),
        MediaAvaliacao = r.GetDecimal(r.GetOrdinal("media_avaliacao")),
        TotalAvaliacoes = r.GetInt32(r.GetOrdinal("total_avaliacoes")),
        Verificado = r.GetBoolean(r.GetOrdinal("verificado")),
        StatusConta = r.GetString(r.GetOrdinal("status_conta")),
        MotivoStatus = GetNullableString(r, "motivo_status")
    };

    private static string? GetNullableString(DbDataReader r, string col)
    {
        var ord = r.GetOrdinal(col);
        return r.IsDBNull(ord) ? null : r.GetString(ord);
    }

    private static long? GetNullableInt64(DbDataReader r, string col)
    {
        var ord = r.GetOrdinal(col);
        return r.IsDBNull(ord) ? null : r.GetInt64(ord);
    }

    private static int? GetNullableInt32(DbDataReader r, string col)
    {
        var ord = r.GetOrdinal(col);
        return r.IsDBNull(ord) ? null : r.GetInt32(ord);
    }

    private static decimal? GetNullableDecimal(DbDataReader r, string col)
    {
        var ord = r.GetOrdinal(col);
        return r.IsDBNull(ord) ? null : r.GetDecimal(ord);
    }
}

public sealed record LoginResultado(bool Ok, string? Motivo, Usuario? Usuario, string? LogKey);

public sealed record PublicacaoSyncItem(
    long Id,
    long CriadorId,
    string Tipo,
    string Titulo,
    string Descricao,
    string Cidade,
    decimal? PrecoSugerido,
    string? CategoriaSlug,
    string HashSync,
    string? Assinatura,
    string CreatedAtIso
);
