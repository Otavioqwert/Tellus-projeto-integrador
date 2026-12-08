// Data/export.js
const fs = require("fs");
const path = require("path");
const os = require("os");
const Database = require("better-sqlite3");

const DB_PATH = path.join(__dirname, "tellus.db");
const OUT_PATH = process.argv[2]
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

function main() {
  const db = new Database(DB_PATH, { readonly: true });

  const payload = {
    versao: 1,
    origem: os.hostname(),
    gerado_em: new Date().toISOString(),
    tabelas: {}
  };

  for (const t of TABELAS) {
    const rows = db.prepare(`SELECT * FROM "${t}"`).all();
    payload.tabelas[t] = rows;
    console.log(`  ${t}: ${rows.length} linha(s)`);
  }

  fs.writeFileSync(OUT_PATH, JSON.stringify(payload, null, 2), "utf8");
  db.close();

  console.log("");
  console.log(`✅ Exportado para: ${OUT_PATH}`);
  process.stdout.write(JSON.stringify({ ok: true, arquivo: OUT_PATH }));
}

try {
  main();
} catch (e) {
  console.error("Erro:", e.message);
  process.exit(1);
}