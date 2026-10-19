#!/usr/bin/env node
/**
 * Spark preview server.
 *
 * Serves preview/ as the web root, plus two read-only routes into the real repository so the browser
 * loads the *actual* engine data rather than a copy:
 *
 *   /engine-data/quality-tiers.json   ->  ../engine-data/quality-tiers.json
 *   /samples/...                      ->  ../samples/...
 *
 * One source of truth: the C# engine and this preview read the same quality table and the same scene.
 *
 *   node preview/server.mjs [port]
 */

import { createServer } from "node:http";
import { readFile, stat } from "node:fs/promises";
import { extname, join, normalize, resolve, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const HERE = dirname(fileURLToPath(import.meta.url));
const REPO = resolve(HERE, "..");
const PORT = Number(process.argv[2] ?? process.env.PORT ?? 5173);

const MIME = {
  ".html": "text/html; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".mjs": "text/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".map": "application/json; charset=utf-8",
  ".svg": "image/svg+xml",
  ".png": "image/png",
  ".ico": "image/x-icon",
  ".woff2": "font/woff2",
  ".sparkscene": "application/json; charset=utf-8",
  ".sparkproj": "application/json; charset=utf-8",
};

/** Maps a URL path to a file on disk, refusing anything that escapes the allowed roots. */
function resolvePath(pathname) {
  const clean = decodeURIComponent(pathname.split("?")[0]);

  if (clean.startsWith("/engine-data/")) return join(REPO, "engine-data", clean.slice("/engine-data/".length));
  if (clean.startsWith("/samples/")) return join(REPO, "samples", clean.slice("/samples/".length));

  const relative = clean === "/" ? "/index.html" : clean;
  return join(HERE, relative);
}

const server = createServer(async (req, res) => {
  try {
    const target = resolvePath(req.url ?? "/");

    // Containment check: node_modules lives under preview/, everything else must stay in its root.
    const allowed = [resolve(HERE), resolve(REPO, "engine-data"), resolve(REPO, "samples")];
    if (!allowed.some((root) => target === root || target.startsWith(root + "/"))) {
      res.writeHead(403).end("forbidden");
      return;
    }

    const info = await stat(target).catch(() => null);
    if (!info?.isFile()) {
      res.writeHead(404, { "Content-Type": "text/plain" }).end(`404 ${req.url}`);
      return;
    }

    const body = await readFile(target);
    res.writeHead(200, {
      "Content-Type": MIME[extname(target)] ?? "application/octet-stream",
      "Content-Length": body.length,
      "Cache-Control": "no-cache",
    });
    res.end(body);
  } catch (error) {
    res.writeHead(500, { "Content-Type": "text/plain" }).end(String(error));
  }
});

server.listen(PORT, "0.0.0.0", () => {
  console.log(`Spark preview  http://0.0.0.0:${PORT}`);
  console.log(`  web root     ${HERE}`);
  console.log(`  engine data  ${join(REPO, "engine-data")}`);
  console.log(`  samples      ${join(REPO, "samples")}`);
});
