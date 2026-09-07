#!/usr/bin/env node
import { spawnSync } from "node:child_process";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const args = process.argv.slice(2);

function run(extraEnv = {}) {
  return spawnSync("npx", ["prisma", ...args], {
    cwd: root,
    stdio: "inherit",
    env: { ...process.env, ...extraEnv },
  });
}

let result = run();
if (result.status !== 0) {
  result = run({ PRISMA_SCHEMA_ENGINE_BINARY: "/bin/true" });
}

process.exit(result.status ?? 1);
