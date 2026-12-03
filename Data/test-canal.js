const Database = require("better-sqlite3");
const fs = require("fs");

const dbPath = "canal.db";
if (!fs.existsSync(dbPath)) {
  console.log("canal.db NAO EXISTE");
  process.exit(0);
}

const db = new Database(dbPath);
const tabelas = db.prepare("SELECT name FROM sqlite_master WHERE type='table'").all();
console.log("Tabelas em canal.db:", tabelas);
db.close();
