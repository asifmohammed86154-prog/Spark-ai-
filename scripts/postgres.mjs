import { spawnSync } from "node:child_process";
import fs from "node:fs";
import net from "node:net";
import path from "node:path";
import { fileURLToPath } from "node:url";
import EmbeddedPostgres from "embedded-postgres";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");

function canConnect(port, host = "127.0.0.1") {
  return new Promise((resolve) => {
    const socket = net.connect({ port, host });
    socket.on("connect", () => {
      socket.end();
      resolve(true);
    });
    socket.on("error", () => resolve(false));
    socket.setTimeout(1000, () => {
      socket.destroy();
      resolve(false);
    });
  });
}

function waitForPort(port, host = "127.0.0.1", timeoutMs = 30000) {
  const started = Date.now();
  return new Promise((resolve, reject) => {
    const attempt = () => {
      const socket = net.connect({ port, host });
      socket.on("connect", () => {
        socket.end();
        resolve();
      });
      socket.on("error", () => {
        socket.destroy();
        if (Date.now() - started > timeoutMs) {
          reject(new Error(`Timed out waiting for PostgreSQL on ${host}:${port}`));
          return;
        }
        setTimeout(attempt, 400);
      });
    };
    attempt();
  });
}

export async function ensureLocalDatabase() {
  const existing = process.env.DATABASE_URL;
  const embeddedEnabled = (process.env.EMBEDDED_POSTGRES ?? "true") !== "false";
  const port = Number(process.env.POSTGRES_PORT || 5432);
  const user = "infinity";
  const password = "infinity";
  const database = "infinity_games";
  const localUrl = `postgresql://${user}:${password}@127.0.0.1:${port}/${database}`;

  if (existing && !embeddedEnabled) {
    return existing;
  }

  if (await canConnect(port)) {
    return existing || localUrl;
  }

  if (!embeddedEnabled) {
    if (!existing) {
      throw new Error("DATABASE_URL is required when EMBEDDED_POSTGRES=false");
    }
    return existing;
  }

  const hydrate = path.join(
    root,
    "node_modules/@embedded-postgres/linux-x64/scripts/hydrate-symlinks.js",
  );
  if (fs.existsSync(hydrate)) {
    spawnSync(process.execPath, [hydrate], { stdio: "ignore" });
  }

  const databaseDir = path.join(root, ".data", "postgres");
  fs.mkdirSync(databaseDir, { recursive: true });

  const pg = new EmbeddedPostgres({
    databaseDir,
    user,
    password,
    port,
    persistent: true,
    initdbFlags: ["--encoding=UTF8", "--locale=C"],
  });

  console.log("Starting embedded PostgreSQL for local development...");
  await pg.initialise();
  await pg.start();
  try {
    await pg.createDatabase(database);
  } catch (error) {
    const message = String(error);
    if (!/already exists/i.test(message)) {
      console.warn("createDatabase:", message);
    }
  }

  await waitForPort(port);
  console.log(`PostgreSQL is ready on 127.0.0.1:${port}`);

  process.on("exit", () => {
    void pg.stop();
  });

  return localUrl;
}
