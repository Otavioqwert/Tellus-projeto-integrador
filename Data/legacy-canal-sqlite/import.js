// Data/import.js
const fs = require("fs");
const path = require("path");
const Database = require("better-sqlite3");

const DB_PATH = path.join(__dirname, "tellus.db");
const IN_PATH = process.argv[2]
  ? path.resolve(process.argv[2])
  : path.join(__dirname, "tellus-export.json");

const TABELAS = [
  "usuarios",
  "categorias",
  "publicacoes",
  "acordos",
  "avaliacoes",
  "historico_status",
  "denuncias"
];

function compararDatas(a, b) {
  if (!a) return -1;
  if (!b) return 1;
  return a < b ? -1 : a > b ? 1 : 0;
}

function importarTabela(db, nome, linhas) {
  const stats = { inseridos: 0, atualizados: 0, ignorados: 0 };
  if (linhas.length === 0) return stats;

  const colunas = Object.keys(linhas[0]);
  if (colunas.length === 0) return stats;

  // Pula updated_at se a tabela não tiver essa coluna
  const temUpdated = colunas.includes("updated_at");

  const getLocal = db.prepare(`SELECT * FROM "${nome}" WHERE id = ?`);

  const colsSql = colunas.map(c => `"${c}"`).join(", ");
  const valsSql = colunas.map(c => `@${c}`).join(", ");
  const updateSet = colunas
    .filter(c => c !== "id")
    .map(c => `"${c}" = @${c}`)
    .join(", ");

  const stmtInsert = db.prepare(`INSERT INTO "${nome}" (${colsSql}) VALUES (${valsSql})`);
  const stmtUpdate = db.prepare(`UPDATE "${nome}" SET ${updateSet} WHERE id = @id`);

  for (const linha of linhas) {
    const local = getLocal.get(linha.id);

    if (!local) {
      stmtInsert.run(linha);
      stats.inseridos++;
      continue;
    }

    if (!temUpdated) {
      stats.ignorados++;
      continue;
    }

    const cmp = compararDatas(local.updated_at, linha.updated_at);
    if (cmp < 0) {
      stmtUpdate.run(linha);
      stats.atualizados++;
    } else {
      stats.ignorados++;
    }
  }

  return stats;
}

function main() {
  if (!fs.existsSync(IN_PATH))
    throw new Error(`Arquivo não encontrado: ${IN_PATH}`);

  const payload = JSON.parse(fs.readFileSync(IN_PATH, "utf8"));
  if (!payload.tabelas)
    throw new Error("JSON inválido: campo 'tabelas' ausente.");

  const db = new Database(DB_PATH);
  db.pragma("foreign_keys = ON");

  const resultado = {
    ok: true,
    origem: payload.origem ?? "desconhecida",
    gerado_em: payload.gerado_em ?? null,
    tabelas: {}
  };

  const tx = db.transaction(() => {
    for (const t of TABELAS) {
      const linhas = payload.tabelas[t] ?? [];
      const stats = importarTabela(db, t, linhas);
      resultado.tabelas[t] = stats;
      console.log(`  ${t}: +${stats.inseridos} ~${stats.atualizados} =${stats.ignorados}`);
    }
  });

  try {
    tx();
  } catch (e) {
    db.close();
    throw new Error(`Falha ao importar (rollback aplicado): ${e.message}`);
  }

  db.close();
  console.log("");
  console.log("✅ Importação concluída.");
  process.stdout.write(JSON.stringify(resultado));
}

try {
  main();
} catch (e) {
  console.error("Erro:", e.message);
  process.exit(1);
}