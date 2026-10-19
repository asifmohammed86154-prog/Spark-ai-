#!/usr/bin/env node
/**
 * Static checks over the preview's own files.
 *
 *   node preview/tools/check-preview.mjs
 *
 * There is no headless browser in CI or in the sandbox, so a broken import or a mistyped element id
 * would otherwise only show up as a blank page in front of the user. These checks catch that class of
 * failure before it gets there:
 *
 *   • every `el("id")` in the JS exists in index.html
 *   • every import specifier resolves to a real file, through the importmap
 *   • every named import is actually exported by the module it comes from
 *   • every fetch() path maps to a file the server will serve
 */

import { readFile, access } from "node:fs/promises";
import { dirname, resolve, join } from "node:path";
import { fileURLToPath } from "node:url";

const HERE = dirname(fileURLToPath(import.meta.url));
const PREVIEW = resolve(HERE, "..");
const REPO = resolve(PREVIEW, "..");

let passed = 0;
const failures = [];

function test(name, body) {
  return body().then(
    () => { passed += 1; console.log(`  ok   ${name}`); },
    (error) => { failures.push(`${name} — ${error.message}`); console.log(`  FAIL ${name} — ${error.message}`); },
  );
}

function assert(condition, message) {
  if (!condition) throw new Error(message);
}

const exists = (path) => access(path).then(() => true, () => false);
const read = (path) => readFile(path, "utf-8");

const JS_FILES = ["js/main.js", "js/spark-quality.js", "js/spark-scene.js", "js/machines.js"];
const html = await read(join(PREVIEW, "index.html"));
const sources = new Map();
for (const file of JS_FILES) sources.set(file, await read(join(PREVIEW, file)));

console.log("Spark preview wiring");
console.log("--------------------");

await test("every el(\"id\") in the JS exists in index.html", async () => {
  const declared = new Set([...html.matchAll(/\bid="([^"]+)"/g)].map((m) => m[1]));
  const missing = [];

  for (const [file, text] of sources) {
    for (const match of text.matchAll(/\bel\(\s*"([^"]+)"\s*\)/g)) {
      if (!declared.has(match[1])) missing.push(`${file} -> #${match[1]}`);
    }
    for (const match of text.matchAll(/getElementById\(\s*"([^"]+)"\s*\)/g)) {
      if (!declared.has(match[1])) missing.push(`${file} -> #${match[1]}`);
    }
  }

  assert(missing.length === 0, `missing ids: ${missing.join(", ")}`);
  console.log(`       ${declared.size} ids in the page, all referenced ones present`);
});

/** Mirrors the importmap in index.html. */
function resolveSpecifier(specifier, fromFile) {
  if (specifier.startsWith("./") || specifier.startsWith("../")) {
    return resolve(dirname(join(PREVIEW, fromFile)), specifier);
  }
  if (specifier === "three") return join(PREVIEW, "node_modules/three/build/three.module.js");
  if (specifier.startsWith("three/addons/")) {
    return join(PREVIEW, "node_modules/three/examples/jsm", specifier.slice("three/addons/".length));
  }
  return null;
}

await test("every import specifier resolves to a real file", async () => {
  const importmap = JSON.parse(/<script type="importmap">([\s\S]*?)<\/script>/.exec(html)[1]);
  assert(importmap.imports.three === "./node_modules/three/build/three.module.js",
    "the importmap no longer points three at the installed package");

  const missing = [];
  for (const [file, text] of sources) {
    for (const match of text.matchAll(/from\s+"([^"]+)"/g)) {
      const target = resolveSpecifier(match[1], file);
      if (!target) { missing.push(`${file} -> ${match[1]} (unmapped)`); continue; }
      if (!await exists(target)) missing.push(`${file} -> ${match[1]}`);
    }
  }

  assert(missing.length === 0, `unresolved imports: ${missing.join(", ")}`);
});

await test("every named import is actually exported by its module", async () => {
  const localExports = new Map();
  for (const [file, text] of sources) {
    const names = new Set();
    for (const match of text.matchAll(/^export\s+(?:async\s+)?(?:class|function|const|let|var)\s+(\w+)/gm)) {
      names.add(match[1]);
    }
    for (const match of text.matchAll(/^export\s*\{([^}]+)\}/gm)) {
      for (const part of match[1].split(",")) names.add(part.trim().split(/\s+as\s+/).pop());
    }
    localExports.set(resolve(PREVIEW, file), names);
  }

  const problems = [];
  for (const [file, text] of sources) {
    for (const match of text.matchAll(/import\s*\{([^}]+)\}\s*from\s*"(\.[^"]+)"/g)) {
      const target = resolveSpecifier(match[2], file);
      const exported = localExports.get(target);
      if (!exported) continue;   // third-party module; its exports are not ours to check
      for (const part of match[1].split(",")) {
        const name = part.trim().split(/\s+as\s+/)[0];
        if (name && !exported.has(name)) problems.push(`${file} imports '${name}' which ${match[2]} does not export`);
      }
    }
  }

  assert(problems.length === 0, problems.join("; "));
});

await test("every fetch() path maps to a file the server serves", async () => {
  // Same routing rules as server.mjs.
  const route = (pathname) => {
    if (pathname.startsWith("/engine-data/")) return join(REPO, "engine-data", pathname.slice("/engine-data/".length));
    if (pathname.startsWith("/samples/")) return join(REPO, "samples", pathname.slice("/samples/".length));
    return join(PREVIEW, pathname);
  };

  const missing = [];
  for (const [file, text] of sources) {
    for (const match of text.matchAll(/fetch\(\s*"(\.[^"]+)"/g)) {
      const pathname = match[1].replace(/^\./, "");
      if (!await exists(route(pathname))) missing.push(`${file} -> ${match[1]}`);
    }
  }

  assert(missing.length === 0, `fetch targets that would 404: ${missing.join(", ")}`);
});

await test("the preview reads the real engine data, not a copy", async () => {
  const main = sources.get("js/main.js");
  assert(main.includes('"./engine-data/quality-tiers.json"'), "main.js no longer fetches the repo's quality table");
  assert(main.includes('"./samples/CubeSample/Scenes/Sample.sparkscene"'), "main.js no longer fetches the repo's scene");

  const table = JSON.parse(await read(join(REPO, "engine-data/quality-tiers.json")));
  const scene = JSON.parse(await read(join(REPO, "samples/CubeSample/Scenes/Sample.sparkscene")));
  assert(table.tiers.length === 5, "quality table does not have 5 tiers");
  assert(scene.objects.length >= 5, "sample scene looks too small to be the real one");
  console.log(`       ${table.tiers.length} tiers, ${Object.keys(table.gpuDatabase).length} GPUs, ` +
    `${scene.objects.length} scene objects — all read from the repository`);
});

await test("no preview file duplicates the quality numbers by hand", async () => {
  // One source of truth: quality values live in quality-tiers.json. The UI must read the governor's
  // settings, never restate them, and the port must build them from the table row.
  const qualityKeys = ["renderScale", "shadowsEnabled", "shadowResolution", "antiAliasing",
    "anisotropicFiltering", "textureMipBias", "drawDistance", "maxVisibleLights",
    "postProcessing", "particleBudget", "targetFrameRate", "maxPixelCount"];

  for (const [file, text] of sources) {
    if (file === "js/spark-quality.js") continue;
    for (const key of qualityKeys) {
      assert(!new RegExp(`\\b${key}\\s*:`).test(text),
        `${file} restates '${key}'; it must read it from the governor's settings`);
    }
  }

  // In the port, every one of those keys must be assigned straight from the table row (`def.`).
  const body = /buildSettings\(tierIndex\)\s*\{([\s\S]*?)\n  \}/.exec(sources.get("js/spark-quality.js"))[1];
  for (const key of qualityKeys) {
    const assignment = new RegExp(`${key}:\\s*([^,\\n]+)`).exec(body);
    assert(assignment, `buildSettings does not set '${key}' from the table`);
    assert(assignment[1].trim().startsWith("def."),
      `buildSettings sets '${key}' from '${assignment[1].trim()}' instead of the table row`);
  }
});

console.log();
if (failures.length) {
  console.log(`FAILED — ${passed} passed, ${failures.length} failed`);
  for (const failure of failures) console.log(`  ✗ ${failure}`);
  process.exit(1);
}
console.log(`PASSED — ${passed} checks`);
