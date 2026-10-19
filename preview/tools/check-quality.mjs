#!/usr/bin/env node
/**
 * Runs the browser port of Spark's adaptive graphics against the REAL quality table and asserts the
 * same outcomes the C# test suite asserts (tests/Spark.Tests/Program.cs).
 *
 *   node preview/tools/check-quality.mjs
 *
 * This executes the shipped js/spark-quality.js — not a copy — so it catches the port drifting away
 * from the C# behaviour. Exit code 0 means every expectation held.
 */

import { readFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

import { FrameGovernor, GovernorAction, QualityScaler } from "../js/spark-quality.js";
import { MACHINES } from "../js/machines.js";

const HERE = dirname(fileURLToPath(import.meta.url));
const TABLE_PATH = resolve(HERE, "../../engine-data/quality-tiers.json");

let passed = 0;
const failures = [];

function test(name, body) {
  try {
    body();
    passed += 1;
    console.log(`  ok   ${name}`);
  } catch (error) {
    failures.push(`${name} — ${error.message}`);
    console.log(`  FAIL ${name} — ${error.message}`);
  }
}

function assert(condition, message) {
  if (!condition) throw new Error(message);
}

function near(actual, expected, tolerance, what) {
  if (Math.abs(actual - expected) > tolerance) {
    throw new Error(`${what}: expected ${expected}, got ${actual}`);
  }
}

const table = JSON.parse(await readFile(TABLE_PATH, "utf-8"));
const scaler = new QualityScaler(table);
const cfg = table.governor;

const flagship = { gpuName: "NVIDIA GeForce RTX 4090", vramGb: 24, cpuLogicalCores: 16, systemMemoryGb: 32 };
const weak = { gpuName: "", vramGb: 0, cpuLogicalCores: 2, systemMemoryGb: 2 };
const oldIgpu = { gpuName: "Intel(R) UHD Graphics 630", vramGb: 2, cpuLogicalCores: 4, systemMemoryGb: 8 };
const mystery = { gpuName: "Some Unreleased GPU 9000", vramGb: 0, cpuLogicalCores: 16, systemMemoryGb: 32 };
const software = { ...flagship, vramGb: 0, isSoftwareRasterizer: true };

console.log("Spark adaptive-graphics port (preview)");
console.log("-------------------------------------");

test("table exposes the five tiers in order", () => {
  assert(scaler.tierNames.join(",") === "Minimal,Low,Medium,High,Ultra", `got ${scaler.tierNames}`);
});

test("a flagship is classified Ultra", () => {
  const score = scaler.score(flagship);
  assert(!score.gpuWasEstimated, "an RTX 4090 should come from the database, not an estimate");
  assert(score.gpuScore >= 99, `gpu score was ${score.gpuScore}`);
  assert(scaler.classify(flagship) === 4, `classified as ${scaler.nameOf(scaler.classify(flagship))}`);
});

test("a weak machine is classified Minimal", () => {
  const score = scaler.score(weak);
  assert(score.composite < 25, `composite ${score.composite} is not below the Low threshold`);
  assert(scaler.classify(weak) === 0, `classified as ${scaler.nameOf(scaler.classify(weak))}`);
});

test("an old iGPU lands on Low", () => {
  assert(scaler.classify(oldIgpu) === 1, `classified as ${scaler.nameOf(scaler.classify(oldIgpu))}`);
});

test("an unknown GPU is capped and never starts on Ultra", () => {
  const score = scaler.score(mystery);
  assert(score.gpuWasEstimated, "an unknown card must be marked estimated");
  assert(score.gpuScore <= QualityScaler.UNKNOWN_GPU_SCORE_CAP + 1e-6,
    `unknown gpu score ${score.gpuScore} exceeded the cap`);
  assert(scaler.classify(mystery) < 4, "an unknown GPU must never start on Ultra");
});

test("a software rasterizer cannot score high", () => {
  const score = scaler.score(software);
  assert(score.gpuScore <= 8, `software rasterizer scored ${score.gpuScore}`);
});

test("the gpu database prefers the longest match", () => {
  const hit = scaler.gpus.tryGetScore("NVIDIA GeForce RTX 4090 24GB");
  assert(hit.found && hit.score === 100, `matched ${hit.key} -> ${hit.score}`);
  assert(!scaler.gpus.tryGetScore("Completely Unknown Card").found, "unknown card must not match");
});

test("sustained overshoot pulls the ladder down", () => {
  const governor = new FrameGovernor(table, scaler.buildSettings(3)); // High
  const before = governor.settings.renderScale;

  let third = GovernorAction.None;
  for (let i = 0; i < 3; i += 1) third = governor.update(40);
  assert(third === GovernorAction.ScaledDown, `third overshoot frame returned ${third}`);
  assert(governor.settings.renderScale < before, "render scale did not drop");

  for (let i = 0; i < 300; i += 1) governor.update(40);
  assert(governor.settings.renderScale <= cfg.renderScaleFloor + 1e-6,
    `render scale was ${governor.settings.renderScale}`);
  assert(governor.tier < 3, `tier was ${governor.tierName}`);
  assert(governor.adjustmentsMade > 20, `only ${governor.adjustmentsMade} adjustments`);
});

test("sustained headroom climbs out of a low tier", () => {
  const governor = new FrameGovernor(table, scaler.buildSettings(1)); // Low
  let last = GovernorAction.None;
  for (let i = 0; i < cfg.headroomSamplesRequired; i += 1) last = governor.update(5);
  assert(last === GovernorAction.TierRaised, `expected a tier raise, got ${last}`);
  assert(governor.tierName === "Medium", `tier after raise was ${governor.tierName}`);
});

test("a machine sitting on budget is left alone", () => {
  const settings = scaler.buildSettings(3);
  const governor = new FrameGovernor(table, settings);
  const budget = 1000 / settings.targetFrameRate;
  for (let i = 0; i < 600; i += 1) governor.update(budget);
  assert(governor.adjustmentsMade === 0, `adjusted ${governor.adjustmentsMade} times while on budget`);
});

test("quality never drops below the hard floor", () => {
  const governor = new FrameGovernor(table, scaler.buildSettings(0)); // Minimal
  for (let i = 0; i < 3000; i += 1) governor.update(5000);
  assert(governor.settings.renderScale >= cfg.renderScaleHardFloor - 1e-6,
    `render scale ${governor.settings.renderScale} went below the hard floor`);
  assert(governor.tier === 0, "there is no tier below Minimal");
});

test("fixed mode observes but never changes", () => {
  const governor = new FrameGovernor(table, scaler.buildSettings(4), false);
  const scale = governor.settings.renderScale;
  for (let i = 0; i < 200; i += 1) {
    assert(governor.update(200) === GovernorAction.None, "fixed mode acted");
  }
  near(governor.settings.renderScale, scale, 1e-6, "render scale");
  assert(governor.tierName === "Ultra", "fixed mode changed the tier");
});

test("every simulated machine in the dropdown classifies as documented", () => {
  for (const [key, machine] of Object.entries(MACHINES)) {
    if (!machine.overrides) continue;   // "real" depends on the machine running the check

    const score = scaler.score(machine.overrides);
    const tier = scaler.nameOf(scaler.classify(machine.overrides));
    console.log(`       ${key.padEnd(9)} gpu ${score.gpuScore.toFixed(0).padStart(3)}` +
      ` composite ${score.composite.toFixed(1).padStart(5)} -> ${tier}`);
    assert(tier === machine.expectedTier,
      `${key}: the quality table now gives ${tier}, but machines.js documents ${machine.expectedTier}`);
  }
});

test("the simulated machines span every tier", () => {
  const tiers = new Set(
    Object.values(MACHINES)
      .filter((m) => m.expectedTier)
      .map((m) => scaler.nameOf(scaler.classify(m.overrides))),
  );
  for (const tier of scaler.tierNames) {
    assert(tiers.has(tier), `no simulated machine reaches ${tier}`);
  }
});

console.log();
if (failures.length) {
  console.log(`FAILED — ${passed} passed, ${failures.length} failed`);
  for (const failure of failures) console.log(`  ✗ ${failure}`);
  process.exit(1);
}
console.log(`PASSED — ${passed} checks`);
