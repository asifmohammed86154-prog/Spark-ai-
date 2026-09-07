#!/usr/bin/env node
import { spawn } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import dotenv from "dotenv";
import { ensureLocalDatabase } from "./postgres.mjs";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
dotenv.config({ path: path.join(root, ".env") });

function run(command, args, extraEnv = {}) {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, {
      cwd: root,
      stdio: "inherit",
      env: { ...process.env, ...extraEnv },
    });
    child.on("exit", (code) => {
      if (code === 0) resolve();
      else reject(new Error(`${command} ${args.join(" ")} exited with ${code}`));
    });
  });
}

function start(command, args, extraEnv = {}) {
  const child = spawn(command, args, {
    cwd: root,
    stdio: "inherit",
    env: { ...process.env, ...extraEnv },
  });
  child.on("exit", (code) => {
    if (code && code !== 0) {
      console.error(`${command} exited with ${code}`);
    }
  });
  return child;
}

async function main() {
  const envPath = path.join(root, ".env");
  if (!fs.existsSync(envPath)) {
    fs.copyFileSync(path.join(root, ".env.example"), envPath);
    console.log("Created .env from .env.example");
  }

  const databaseUrl = await ensureLocalDatabase();
  const extraEnv = {
    DATABASE_URL: databaseUrl,
    API_URL: process.env.API_URL || "http://127.0.0.1:4000",
    NEXT_PUBLIC_APP_URL: process.env.NEXT_PUBLIC_APP_URL || "http://localhost:3000",
  };
  process.env.DATABASE_URL = databaseUrl;

  await run("node", ["scripts/prisma-generate.mjs"], extraEnv);
  await run("node", ["scripts/migrate.mjs"], extraEnv);
  await run("npx", ["tsx", "prisma/seed.ts"], extraEnv);

  const api = start("npm", ["run", "dev:backend"], extraEnv);
  const web = start("npm", ["run", "dev:web"], extraEnv);

  const shutdown = () => {
    api.kill("SIGTERM");
    web.kill("SIGTERM");
  };
  process.on("SIGINT", shutdown);
  process.on("SIGTERM", shutdown);
}

main().catch((error) => {
  console.error(error);
  process.exit(1);
});
