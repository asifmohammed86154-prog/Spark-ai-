/**
 * Spark preview — the editor shell, viewport and the adaptive-graphics loop.
 *
 * What is real here:
 *   • engine-data/quality-tiers.json is fetched from the repo — the same file the C# engine embeds
 *   • samples/CubeSample/Scenes/Sample.sparkscene is fetched and parsed as-is
 *   • frame times are the browser's real measured frame times
 *   • the probe/scale/govern logic is a port of src/Spark.Rendering (see js/spark-quality.js)
 *
 * What is not: the C# engine is not running. Nothing here is compiled from src/. The SpinCube script's
 * behaviour is re-implemented below because C# cannot execute in a browser without a WASM toolchain
 * (roadmap M1+). Treat this as a faithful demonstration of the design, not the engine itself.
 */

import * as THREE from "three";
import { OrbitControls } from "three/addons/controls/OrbitControls.js";
import { EffectComposer } from "three/addons/postprocessing/EffectComposer.js";
import { RenderPass } from "three/addons/postprocessing/RenderPass.js";
import { UnrealBloomPass } from "three/addons/postprocessing/UnrealBloomPass.js";
import { OutputPass } from "three/addons/postprocessing/OutputPass.js";

import {
  FrameGovernor, GovernorAction, QualityScaler, clamp, describe, probeHardware, readBatteryState,
} from "./spark-quality.js";
import { buildParticles, buildSparkScene, buildStressContent, sparkPosition } from "./spark-scene.js";
import { MACHINES } from "./machines.js";

/* Field metadata mirrored from the [Range]/[Tooltip] attributes on the C# components.
   The preview cannot read C# attributes, so this table duplicates them by hand. */
const FIELD_META = {
  Camera: {
    FieldOfView: { range: [1, 179], tooltip: "Vertical field of view in degrees" },
    NearClipPlane: { range: [0.001, 10] },
    FarClipPlane: { range: [1, 20000] },
    BackgroundColor: { kind: "color" },
  },
  Light: {
    Type: { kind: "enum", values: ["Directional", "Point", "Spot"] },
    Color: { kind: "color" },
    Intensity: { range: [0, 10] },
    Range: { range: [0, 500] },
    CastsShadows: { kind: "bool" },
  },
  MeshRenderer: {
    mesh: { kind: "readonly" },
    albedo: { kind: "color" },
    Tint: { kind: "color" },
    CastsShadows: { kind: "bool" },
    ReceivesShadows: { kind: "bool" },
  },
};

/* ------------------------------------------------------------------ state */

const el = (id) => document.getElementById(id);

const state = {
  table: null,
  scaler: null,
  governor: null,
  profile: null,
  score: null,
  sceneFile: null,
  built: null,
  selected: null,
  playing: false,
  stepOnce: false,
  machine: "real",
  density: 0,
  particlesOn: true,
  addedLoadMs: 0,
  elapsed: 0,
  frameCount: 0,
  spinners: [],
  stress: null,
  particleField: null,
  samples: -1,
};

let renderer = null;
let composer = null;
let bloomPass = null;
let controls = null;
let activeCamera = null;
let scene = null;
let lastNow = performance.now();

/* ------------------------------------------------------------------ console */

function log(level, message) {
  const body = el("console-body");
  const row = document.createElement("div");
  row.className = `log ${level}`;
  row.innerHTML = `<span class="lvl">${level}</span><span class="frm">${state.frameCount}</span><span class="msg"></span>`;
  row.querySelector(".msg").textContent = message;
  body.appendChild(row);
  while (body.childElementCount > 400) body.removeChild(body.firstChild);
  body.scrollTop = body.scrollHeight;
}

const info = (m) => log("info", m);
const warn = (m) => log("warn", m);
const error = (m) => log("error", m);
const gov = (m) => log("gov", m);

/* ------------------------------------------------------------------ boot */

async function boot() {
  try {
    el("boot-text").textContent = "Loading engine data…";

    const [table, sceneFile, project] = await Promise.all([
      fetch("./engine-data/quality-tiers.json").then((r) => ok(r, "quality-tiers.json")),
      fetch("./samples/CubeSample/Scenes/Sample.sparkscene").then((r) => ok(r, "Sample.sparkscene")),
      fetch("./samples/CubeSample/CubeSample.sparkproj").then((r) => ok(r, "CubeSample.sparkproj")),
    ]);

    state.table = table;
    state.scaler = new QualityScaler(table);
    state.sceneFile = sceneFile;

    el("boot-text").textContent = "Building scene…";
    initThree();
    buildScene();
    wireUi();
    renderProject(project);

    await reprobe({ quiet: true });

    info(`Spark preview started. Quality table format ${table.format}, ${table.tiers.length} tiers, ${state.scaler.gpus.count} known GPUs.`);
    info("This page renders the real scene file with a JS port of the C# adaptive-graphics code.");
    info("The C# engine is not compiled here — see docs/05-ROADMAP.md for what each milestone adds.");

    el("boot").classList.add("done");
    requestAnimationFrame(frame);
  } catch (err) {
    el("boot-text").textContent = `Failed to start: ${err.message}`;
    error(err.message);
  }
}

async function ok(response, what) {
  if (!response.ok) throw new Error(`${what}: HTTP ${response.status}`);
  return response.json();
}

/* ------------------------------------------------------------------ three.js */

function initThree() {
  const canvas = el("canvas");
  scene = new THREE.Scene();

  renderer = createRenderer();
  controls = new OrbitControls(activeCameraFallback(), canvas);
  controls.enableDamping = true;
  controls.dampingFactor = 0.08;
  controls.target.set(0, 0.8, 0);
  controls.minDistance = 1.5;
  controls.maxDistance = 120;

  window.addEventListener("resize", resize);
  new ResizeObserver(resize).observe(el("viewport"));
  canvas.addEventListener("pointerdown", onPick);
}

function activeCameraFallback() {
  return new THREE.PerspectiveCamera(60, 16 / 9, 0.1, 1000);
}

function createRenderer() {
  const viewport = el("viewport");
  const next = new THREE.WebGLRenderer({
    canvas: el("canvas"),
    antialias: false,          // the composer owns MSAA, so the canvas context does not need it
    powerPreference: "high-performance",
  });
  next.shadowMap.enabled = true;
  next.shadowMap.type = THREE.PCFSoftShadowMap;
  next.toneMapping = THREE.ACESFilmicToneMapping;
  next.toneMappingExposure = 1.05;
  next.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  next.setSize(viewport.clientWidth || 800, viewport.clientHeight || 600, false);

  renderer = next;

  rebuildComposer();
  if (controls) controls.object = activeCamera ?? controls.object;
  return next;
}

/** WebGL2 caps multisampling at 4; a tier may ask for 8, so clamp to what the API allows. */
function samplesFor(antiAliasing) {
  return antiAliasing > 0 ? Math.min(antiAliasing, 4) : 0;
}

function rebuildComposer() {
  const viewport = el("viewport");
  const width = viewport.clientWidth || 800;
  const height = viewport.clientHeight || 600;
  const ratio = renderer.getPixelRatio();
  const samples = samplesFor(state.governor?.settings.antiAliasing ?? 0);

  const target = new THREE.WebGLRenderTarget(
    Math.max(1, Math.floor(width * ratio)),
    Math.max(1, Math.floor(height * ratio)),
    { samples, type: THREE.HalfFloatType },
  );

  composer = new EffectComposer(renderer, target);
  composer.setPixelRatio(ratio);
  composer.setSize(width, height);
  composer.addPass(new RenderPass(scene, activeCamera ?? activeCameraFallback()));

  bloomPass = new UnrealBloomPass(new THREE.Vector2(width, height), 0.55, 0.7, 0.82);
  composer.addPass(bloomPass);
  composer.addPass(new OutputPass());
}

/**
 * Pushes the renderer's pixel ratio into the composer.
 *
 * EffectComposer keeps its own _pixelRatio and only resizes its targets from it, so setting the
 * ratio on the renderer alone changes nothing on screen. Skipping this call is exactly how
 * renderScale — the first lever the governor pulls — would silently stop working.
 */
function applyResolution(width, height) {
  renderer.setSize(width, height, false);
  if (!composer) return;
  composer.setPixelRatio(renderer.getPixelRatio());
  composer.setSize(width, height);
}

function resize() {
  const viewport = el("viewport");
  const width = viewport.clientWidth || 1;
  const height = viewport.clientHeight || 1;

  if (activeCamera) {
    activeCamera.aspect = width / height;
    activeCamera.updateProjectionMatrix();
  }
  applyResolution(width, height);
}

function onPick(event) {
  if (!state.built || !activeCamera) return;

  const rect = renderer.domElement.getBoundingClientRect();
  const pointer = new THREE.Vector2(
    ((event.clientX - rect.left) / rect.width) * 2 - 1,
    -((event.clientY - rect.top) / rect.height) * 2 + 1,
  );

  const raycaster = new THREE.Raycaster();
  raycaster.setFromCamera(pointer, activeCamera);

  const meshes = [];
  for (const entry of state.built.entries) {
    entry.object3d.traverse((child) => { if (child.isMesh) meshes.push(child); });
  }

  const hit = raycaster.intersectObjects(meshes, false)[0];
  if (!hit) return;

  let node = hit.object;
  while (node && !node.userData?.spark?.entry) node = node.parent;
  if (node) select(node.userData.spark.entry);
}

/* ------------------------------------------------------------------ scene */

function buildScene() {
  const built = buildSparkScene(state.sceneFile);
  state.built = built;
  for (const warning of built.warnings) warn(warning);

  scene.add(built.group);
  scene.background = new THREE.Color(0x0f1115);
  scene.fog = new THREE.Fog(0x0f1115, 30, 130);

  activeCamera = built.cameras[0]?.camera ?? activeCameraFallback();
  if (!built.cameras.length) warn("No camera in the scene; using a fallback camera.");
  if (controls) { controls.object = activeCamera; controls.enabled = false; }

  // Orbit the *scene* camera rather than fighting it: park a preview camera and look through it.
  state.viewCamera = new THREE.PerspectiveCamera(60, 16 / 9, 0.1, 1000);
  state.viewCamera.position.set(0, 2.6, -7.5);
  controls.object = state.viewCamera;
  controls.enabled = true;
  activeCamera = state.viewCamera;

  const spinTarget = built.entries.find((e) => e.name === "Cube");
  if (spinTarget) {
    state.spinners.push({ entry: spinTarget, degreesPerSecond: 45, bobHeight: 0.25 });
    info("Attached SpinCube behaviour to 'Cube' (45 deg/s). The real one is samples/CubeSample/Scripts/SpinCube.cs.");
  }

  state.stress = buildStressContent(0);
  scene.add(state.stress.group);
  state.particleField = buildParticles(0);
  scene.add(state.particleField.group);

  renderHierarchy();
  resize();
}

/* ------------------------------------------------------------------ adaptive graphics */

async function reprobe({ quiet = false } = {}) {
  const preset = MACHINES[state.machine];
  const overrides = preset.overrides ? { ...preset.overrides } : {};

  if (!preset.overrides) overrides.isBatteryPowered = await readBatteryState();

  const probeGl = renderer.getContext();
  state.profile = probeHardware({ gl: probeGl, overrides });
  state.score = state.scaler.score(state.profile);

  const tierIndex = state.scaler.classify(state.profile);
  const settings = state.scaler.buildSettings(tierIndex);
  const fixedMode = false;

  state.governor = new FrameGovernor(state.table, settings, !fixedMode);

  applyQuality({ force: true });
  renderScores();
  renderHud();

  if (quiet) return;

  const estimated = state.score.gpuWasEstimated ? " [estimated — no GPU database match]" : ` [matched '${state.score.gpuMatchedKey}']`;
  info(`Probed: ${describe(state.profile)}`);
  info(`Scores: gpu ${state.score.gpuScore.toFixed(0)}${estimated}, cpu ${state.score.cpuScore.toFixed(0)}, ` +
       `ram ${state.score.memoryScore.toFixed(0)}, vram ${state.score.vramScore.toFixed(0)} ` +
       `-> composite ${state.score.composite.toFixed(1)} -> tier ${settings.tierName}`);
}

/** Pushes the governor's current settings into three.js. Called only when something changed. */
function applyQuality({ force = false } = {}) {
  const g = state.governor;
  if (!g) return;
  const s = g.settings;

  // MSAA lives in the composer's render target, so changing it means a new target, not a new context.
  const wantSamples = samplesFor(s.antiAliasing);
  if (wantSamples !== state.samples) {
    state.samples = wantSamples;
    rebuildComposer();
  }

  // renderScale, capped by the tier's pixel budget — a 4K display must not overwhelm a weak GPU.
  const viewport = el("viewport");
  const width = viewport.clientWidth || 1;
  const height = viewport.clientHeight || 1;
  let scale = s.renderScale;
  const pixels = width * height;
  if (pixels * scale * scale > s.maxPixelCount) scale = Math.sqrt(s.maxPixelCount / pixels);
  renderer.setPixelRatio(Math.max(0.15, scale));
  applyResolution(width, height);

  renderer.shadowMap.enabled = s.shadowsEnabled;

  state.built.lights.forEach(({ light }, index) => {
    const withinBudget = index < s.maxVisibleLights;
    light.visible = withinBudget;
    light.castShadow = s.shadowsEnabled && withinBudget && light.userData.spark.props.CastsShadows !== false;
    if (light.isDirectionalLight && s.shadowsEnabled) {
      const size = Math.max(256, s.shadowResolution || 512);
      if (light.shadow.mapSize.x !== size) {
        light.shadow.mapSize.set(size, size);
        light.shadow.map?.dispose();
        light.shadow.map = null;
      }
    }
  });

  // Draw distance culls the whole scene, not just what the camera frustum would.
  const cameraPosition = activeCamera ? activeCamera.position : new THREE.Vector3();
  let visible = 0;
  for (const { entry, renderer: mesh } of state.built.renderers) {
    const distance = mesh.getWorldPosition(new THREE.Vector3()).distanceTo(cameraPosition);
    const show = distance <= s.drawDistance;
    mesh.visible = show;
    if (show) visible += 1;
  }
  state.visibleRenderers = visible;

  if (bloomPass) bloomPass.enabled = s.postProcessing;

  rebuildParticlesIfNeeded(s.particleBudget);
  updateStressCulling(s.drawDistance);

  renderHud();
}

let lastParticleBudget = -1;
function rebuildParticlesIfNeeded(budget) {
  const wanted = state.particlesOn ? budget : 0;
  if (wanted === lastParticleBudget) return;
  lastParticleBudget = wanted;

  if (state.particleField) {
    scene.remove(state.particleField.group);
    state.particleField.points?.geometry.dispose();
    state.particleField.points?.material.dispose();
  }
  state.particleField = buildParticles(wanted);
  scene.add(state.particleField.group);
}

function updateStressCulling(drawDistance) {
  const stress = state.stress;
  if (!stress || !stress.mesh) return;

  const cameraPosition = activeCamera ? activeCamera.position : new THREE.Vector3();
  let count = 0;
  for (const position of stress.mesh.userData.positions) {
    if (position.distanceTo(cameraPosition) <= drawDistance) count += 1;
  }
  stress.mesh.count = count;
}

/* ------------------------------------------------------------------ frame loop */

function frame(now) {
  requestAnimationFrame(frame);

  const frameMs = Math.max(0.001, now - lastNow);
  lastNow = now;

  const advance = state.playing || state.stepOnce;
  state.stepOnce = false;

  if (advance) {
    const dt = Math.min(0.1, frameMs / 1000);
    state.elapsed += dt;
    state.frameCount += 1;
    simulate(dt);
  }

  if (state.addedLoadMs > 0 && advance) burn(state.addedLoadMs);

  if (controls) controls.update();
  if (state.particleField?.points) state.particleField.points.rotation.y += 0.0006;

  composer.render();

  if (advance && state.governor) {
    const action = state.governor.update(frameMs);
    if (action !== GovernorAction.None) {
      applyQuality();
      if (action !== GovernorAction.FloorReached && action !== GovernorAction.CeilingReached) {
        gov(`frame ${state.frameCount}: ${action} — ${state.governor.describeLastAction()}`);
      }
    }
    if (state.frameCount % 6 === 0) renderHud(frameMs);
  } else if (state.frameCount % 6 === 0) {
    renderHud(frameMs);
  }
}

/** Stands in for the C# SpinCube component. Same numbers as the script's [SerializeField] defaults. */
function simulate(dt) {
  for (const spinner of state.spinners) {
    const object = spinner.entry.object3d;
    object.rotation.y += spinner.degreesPerSecond * (Math.PI / 180) * dt;
    const base = sparkPosition(spinner.entry.file.transform);
    object.position.y = base.y + Math.sin(state.elapsed * 2) * spinner.bobHeight;
  }
}

function burn(ms) {
  const end = performance.now() + ms;
  while (performance.now() < end) { /* deliberate busy-wait: simulates a slow machine */ }
}

/* ------------------------------------------------------------------ panels */

function renderHierarchy() {
  const tree = el("hierarchy");
  tree.textContent = "";
  el("scene-name").textContent = state.sceneFile.name ?? "";

  const glyphs = { Camera: "🎥", Light: "💡", MeshRenderer: "▣" };

  for (const entry of state.built.entries) {
    const row = document.createElement("div");
    row.className = `row${entry.active ? "" : " inactive"}${state.selected === entry ? " selected" : ""}`;
    row.style.setProperty("--depth", entry.depth);

    const kinds = entry.components.map((c) => glyphs[c.type] ?? "•");
    row.innerHTML = `<span class="glyph">${kinds[0] ?? "○"}</span><span class="name"></span>`;
    row.querySelector(".name").textContent = entry.name;
    row.addEventListener("click", () => select(entry));
    tree.appendChild(row);
  }
}

function select(entry) {
  state.selected = entry;
  renderHierarchy();
  renderInspector();
}

function renderInspector() {
  const host = el("inspector");
  host.textContent = "";
  const entry = state.selected;

  if (!entry) {
    el("inspector-target").textContent = "nothing selected";
    host.innerHTML = '<div class="note">Select an object in the hierarchy or click it in the viewport.</div>';
    return;
  }

  el("inspector-target").textContent = `#${entry.id} ${entry.name}`;

  host.appendChild(transformCard(entry));
  for (const component of entry.components) host.appendChild(componentCard(entry, component));
}

function transformCard(entry) {
  const card = document.createElement("div");
  card.className = "component-card";
  card.innerHTML = `<div class="head"><span>Transform</span><span class="tag">id ${entry.id}</span></div><div class="body"></div>`;
  const body = card.querySelector(".body");

  const file = entry.file.transform ?? {};
  body.appendChild(vectorField("Position", file.position ?? [0, 0, 0], (value) => {
    entry.object3d.position.set(value[0], value[1], -value[2]);
  }));
  body.appendChild(vectorField("Rotation", file.rotation ?? [0, 0, 0], (value) => {
    const DEG = Math.PI / 180;
    entry.object3d.rotation.set(-value[0] * DEG, -value[1] * DEG, value[2] * DEG, "ZXY");
  }));
  body.appendChild(vectorField("Scale", file.scale ?? [1, 1, 1], (value) => {
    entry.object3d.scale.set(value[0], value[1], value[2]);
  }));

  return card;
}

function vectorField(label, values, onCommit) {
  const field = document.createElement("div");
  field.className = "field";
  field.innerHTML = `<div class="label"><span>${label}</span></div><div class="vec">
      <span data-axis="x"><input type="number" step="0.1" value="${values[0] ?? 0}" /></span>
      <span data-axis="y"><input type="number" step="0.1" value="${values[1] ?? 0}" /></span>
      <span data-axis="z"><input type="number" step="0.1" value="${values[2] ?? 0}" /></span>
    </div>`;

  const inputs = [...field.querySelectorAll("input")];
  inputs.forEach((input, index) => input.addEventListener("change", () => {
    const next = inputs.map((i, n) => (n === index ? Number(input.value) : Number(i.value)));
    values[0] = next[0]; values[1] = next[1]; values[2] = next[2];
    onCommit(next);
  }));

  return field;
}

function componentCard(entry, component) {
  const card = document.createElement("div");
  card.className = "component-card";
  card.innerHTML = `<div class="head"><span>${component.type}</span><span class="tag">component</span></div><div class="body"></div>`;
  const body = card.querySelector(".body");
  const meta = FIELD_META[component.type] ?? {};
  let header = "";

  for (const [key, value] of Object.entries(component.properties)) {
    const spec = meta[key] ?? {};
    if (spec.kind === "readonly") {
      body.appendChild(readonlyField(key, String(value)));
      continue;
    }

    const field = document.createElement("div");
    field.className = "field";

    const head = header ? `<div class="label"><span class="hdr">${header}</span></div>` : "";
    header = "";

    if (spec.kind === "color") {
      field.innerHTML = `${head}<div class="label"><span>${key}</span></div>
        <input type="color" value="${toHexColor(value)}" />`;
      field.querySelector("input").addEventListener("input", (event) => {
        component.properties[key] = `${event.target.value.toUpperCase()}FF`;
        applyComponentValue(entry, component, key, component.properties[key]);
      });
    } else if (spec.kind === "bool") {
      field.innerHTML = `${head}<div class="label"><span>${key}</span></div>
        <input type="checkbox" ${value ? "checked" : ""} />`;
      field.querySelector("input").addEventListener("change", (event) => {
        component.properties[key] = event.target.checked;
        applyComponentValue(entry, component, key, event.target.checked);
      });
    } else if (spec.kind === "enum") {
      field.innerHTML = `${head}<div class="label"><span>${key}</span></div>
        <select>${spec.values.map((v) => `<option${v === value ? " selected" : ""}>${v}</option>`).join("")}</select>`;
      field.querySelector("select").addEventListener("change", (event) => {
        component.properties[key] = event.target.value;
        info(`Changing '${key}' at runtime would rebuild the component in the real editor.`);
      });
    } else if (spec.range) {
      const [min, max] = spec.range;
      field.innerHTML = `${head}<div class="label"><span title="${spec.tooltip ?? ""}">${key}</span>
          <span class="val">${value}</span></div>
        <input type="range" min="${min}" max="${max}" step="${(max - min) / 400}" value="${value}" />`;
      const out = field.querySelector(".val");
      field.querySelector("input").addEventListener("input", (event) => {
        const next = Number(event.target.value);
        out.textContent = Number.isInteger(next) ? next : next.toFixed(2);
        component.properties[key] = next;
        applyComponentValue(entry, component, key, next);
      });
    } else {
      field.innerHTML = `${head}<div class="label"><span>${key}</span></div>
        <input type="text" value="${value}" />`;
      field.querySelector("input").addEventListener("change", (event) => {
        component.properties[key] = event.target.value;
      });
    }

    body.appendChild(field);
  }

  return card;
}

function readonlyField(key, value) {
  const field = document.createElement("div");
  field.className = "field";
  field.innerHTML = `<div class="label"><span>${key}</span><span class="val" style="color:var(--dim)">${value}</span></div>`;
  return field;
}

function applyComponentValue(entry, component, key, value) {
  const instance = component.instance;

  if (component.type === "Camera") {
    if (key === "FieldOfView") instance.fov = value;
    if (key === "NearClipPlane") instance.near = value;
    if (key === "FarClipPlane") instance.far = value;
    if (key === "BackgroundColor") instance.background = new THREE.Color(value.slice(0, 7));
    instance.updateProjectionMatrix();
    return;
  }

  if (component.type === "Light") {
    if (key === "Intensity") instance.intensity = value * (instance.isPointLight ? 12 : instance.isSpotLight ? 14 : 1.9);
    if (key === "Color") instance.color = new THREE.Color(value.slice(0, 7));
    if (key === "CastsShadows") { instance.castShadow = value; renderer.shadowMap.needsUpdate = true; }
    if (key === "Range") instance.distance = value;
    return;
  }

  if (component.type === "MeshRenderer") {
    if (key === "albedo") instance.material.color = new THREE.Color(value.slice(0, 7));
    if (key === "CastsShadows") instance.castShadow = value;
    if (key === "ReceivesShadows") instance.receiveShadow = value;
  }
}

function toHexColor(value) {
  const text = String(value).replace("#", "");
  return `#${text.slice(0, 6).padEnd(6, "F")}`;
}

function renderScores() {
  const host = el("scores");
  host.textContent = "";
  const s = state.score;
  if (!s) return;

  const rows = [
    ["GPU", s.gpuScore, s.gpuWasEstimated],
    ["CPU", s.cpuScore, false],
    ["Memory", s.memoryScore, false],
    ["VRAM", s.vramScore, false],
  ];

  for (const [label, value, estimated] of rows) {
    const row = document.createElement("div");
    row.className = `score-row${estimated ? " estimated" : ""}`;
    row.innerHTML = `<span>${label}</span><span class="val">${value.toFixed(0)}</span>
      <div class="bar"><i style="width:${clamp(value, 0, 100)}%"></i></div>`;
    host.appendChild(row);
  }

  const weights = state.table.classification.weights;
  const composite = document.createElement("div");
  composite.className = "composite";
  composite.innerHTML = `<span>composite</span><b>${s.composite.toFixed(1)}</b>`;
  host.appendChild(composite);

  const weightsNote = document.createElement("div");
  weightsNote.className = "note";
  weightsNote.textContent =
    `Weights: gpu ${(weights.gpuScore * 100).toFixed(0)}%, cpu ${(weights.cpuScore * 100).toFixed(0)}%, ` +
    `ram ${(weights.memoryScore * 100).toFixed(0)}%, vram ${(weights.vramScore * 100).toFixed(0)}%. ` +
    (s.gpuWasEstimated
      ? `GPU is not in the database, so it was estimated and capped at ${QualityScaler.UNKNOWN_GPU_SCORE_CAP}. ` +
        "The governor will climb if frame times prove there is headroom."
      : `GPU matched '${s.gpuMatchedKey}' in the table.`);
  host.appendChild(weightsNote);

  const machine = document.createElement("div");
  machine.className = "note";
  machine.style.marginTop = "10px";
  machine.style.color = "var(--text)";
  machine.textContent = describe(state.profile);
  host.appendChild(machine);
}

function renderHud(frameMs = null) {
  const g = state.governor;
  if (!g) return;
  const s = g.settings;

  el("chip-tier").querySelector(".v").textContent = s.tierName;
  el("chip-scale").querySelector(".v").textContent = s.renderScale.toFixed(2);

  const smoothed = g.smoothedFrameMs || frameMs || 0;
  const fps = smoothed > 0 ? 1000 / smoothed : 0;
  const fpsChip = el("chip-fps");
  fpsChip.querySelector(".v").textContent = fps.toFixed(0);
  const budget = g.targetFrameMs;
  fpsChip.className = `chip ${smoothed <= budget ? "good" : smoothed <= budget * 1.15 ? "warn" : "bad"}`;

  el("chip-draws").querySelector(".v").textContent =
    `${state.visibleRenderers ?? 0}+${state.stress?.mesh?.count ?? 0}`;

  const grid = el("hud-grid");
  grid.innerHTML = "";
  const rows = [
    ["render scale", s.renderScale.toFixed(2)],
    ["shadows", s.shadowsEnabled ? `${s.shadowResolution}px` : "off", s.shadowsEnabled],
    ["MSAA", s.antiAliasing > 0 ? `${s.antiAliasing}x` : "off", s.antiAliasing > 0],
    ["lights", `${s.maxVisibleLights}`, s.maxVisibleLights > 1],
    ["post", s.postProcessing ? "on" : "off", s.postProcessing],
    ["particles", s.particleBudget.toLocaleString(), s.particleBudget > 0],
    ["draw distance", `${s.drawDistance}m`],
    ["target", `${s.targetFrameRate} fps`],
  ];
  for (const [key, value, on] of rows) {
    const k = document.createElement("span");
    k.className = "k";
    k.textContent = key;
    const v = document.createElement("span");
    v.className = `v${on === undefined ? "" : on ? " on" : " off"}`;
    v.textContent = value;
    grid.append(k, v);
  }

  const ratio = smoothed > 0 ? clamp(smoothed / (budget * 1.6), 0, 1) : 0;
  el("hud-bar-fill").style.width = `${ratio * 100}%`;
  el("hud-bar-label").textContent = smoothed > 0
    ? `${smoothed.toFixed(1)} ms / ${budget.toFixed(1)} ms budget`
    : "waiting for frames";

  const last = el("hud-last");
  last.textContent = `${g.describeLastAction()} · ${g.adjustmentsMade} adjustment${g.adjustmentsMade === 1 ? "" : "s"}`;
  last.classList.toggle("act", g.lastAction !== GovernorAction.None && g.lastAction !== GovernorAction.FloorReached);
}

function renderProject(project) {
  const host = el("project");
  host.textContent = "";
  const rows = [
    [project.name + ".sparkproj", true],
    [project.entryScene, true],
    ["Scripts/SpinCube.cs", true],
    ["Scripts/QualityReadout.cs", true],
  ];
  for (const [name, okFlag] of rows) {
    const row = document.createElement("div");
    row.innerHTML = `<span class="${okFlag ? "ok" : ""}">${okFlag ? "✓" : "·"}</span><span>${name}</span>`;
    host.appendChild(row);
  }
  const mode = document.createElement("div");
  mode.style.marginTop = "8px";
  mode.textContent = `graphics: ${project.graphics?.mode ?? "Adaptive"}`;
  host.appendChild(mode);
}

/* ------------------------------------------------------------------ ui wiring */

function wireUi() {
  el("btn-play").addEventListener("click", togglePlay);
  el("btn-step").addEventListener("click", () => { state.stepOnce = true; });
  el("btn-clear").addEventListener("click", () => { el("console-body").textContent = ""; });
  el("btn-reprobe").addEventListener("click", () => reprobe());

  const select = el("sel-machine");
  select.textContent = "";
  for (const [key, machine] of Object.entries(MACHINES)) {
    const option = document.createElement("option");
    option.value = key;
    option.textContent = machine.label;
    select.appendChild(option);
  }
  select.value = state.machine;

  select.addEventListener("change", (event) => {
    state.machine = event.target.value;
    const machine = MACHINES[state.machine];
    info(`Switched simulated machine to '${machine.short}'.` +
      (machine.expectedTier ? ` The quality table should classify it as ${machine.expectedTier}.` : ""));
    reprobe();
  });

  el("rng-density").addEventListener("input", (event) => {
    state.density = Number(event.target.value);
    el("out-density").textContent = String(state.density);
    scene.remove(state.stress.group);
    state.stress.mesh?.geometry.dispose();
    state.stress = buildStressContent(state.density);
    scene.add(state.stress.group);
    applyQuality({ force: true });
  });

  el("rng-particles").addEventListener("input", (event) => {
    state.particlesOn = Number(event.target.value) > 0.5;
    el("out-particles").textContent = state.particlesOn ? "on" : "off";
    lastParticleBudget = -1;
    applyQuality({ force: true });
  });

  el("rng-load").addEventListener("input", (event) => {
    state.addedLoadMs = Number(event.target.value);
    el("out-load").textContent = `${state.addedLoadMs} ms`;
  });

  window.addEventListener("keydown", (event) => {
    if (event.key === "F5") { event.preventDefault(); togglePlay(); }
    if (event.key === "F7") { event.preventDefault(); state.stepOnce = true; }
  });
}

function togglePlay() {
  state.playing = !state.playing;
  const button = el("btn-play");
  button.textContent = state.playing ? "⏸ Pause" : "▶ Play";
  button.classList.toggle("playing", state.playing);
  info(state.playing
    ? "Play mode: the loop is running and the governor is adjusting quality from real frame times."
    : "Paused: the governor is holding its last decision.");
}

boot();
