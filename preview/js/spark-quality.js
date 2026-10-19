/**
 * Spark adaptive graphics — browser port.
 *
 * This is a line-for-line port of the C# in src/Spark.Rendering:
 *   QualityScaler.cs   -> QualityScaler
 *   FrameGovernor.cs   -> FrameGovernor
 *   GpuScoreDatabase.cs -> GpuScoreDatabase
 *
 * It is a port, not the engine: the real engine is C# and this preview cannot run it. What is shared
 * and therefore genuinely the same is the *data* — this module reads the real
 * engine-data/quality-tiers.json, the file embedded into Spark.Rendering.dll at build time. So the
 * tiers, thresholds, weights, governor constants and GPU scores you see here are the shipped ones.
 *
 * If you change a number in quality-tiers.json, this preview changes with it. That is the point.
 */

export const clamp = (value, min, max) => (value < min ? min : value > max ? max : value);

/** Case-insensitive substring match, longest key wins. Mirrors GpuScoreDatabase. */
export class GpuScoreDatabase {
  constructor(entries) {
    this.entries = Object.entries(entries ?? {}).filter(([key]) => !key.startsWith("$"));
  }

  get count() { return this.entries.length; }

  matchedKey(gpuName) {
    if (!gpuName) return "";
    let best = "";
    for (const [key] of this.entries) {
      if (gpuName.toLowerCase().includes(key.toLowerCase()) && key.length > best.length) best = key;
    }
    return best;
  }

  tryGetScore(gpuName) {
    const key = this.matchedKey(gpuName);
    if (!key) return { found: false, score: 0, key: "" };
    return { found: true, score: this.entries.find(([k]) => k === key)[1], key };
  }
}

export class QualityScaler {
  /** An unidentified GPU is never allowed to start here or above. */
  static UNKNOWN_GPU_SCORE_CAP = 55;

  constructor(table) {
    this.table = table;
    this.gpus = new GpuScoreDatabase(table.gpuDatabase);
    /** Tier names in ascending order, straight from the data file. */
    this.tierNames = table.tiers.map((t) => t.name);
  }

  indexOf(tierName) { return this.tierNames.indexOf(tierName); }
  nameOf(tierIndex) { return this.tierNames[tierIndex]; }
  definitionOf(tierIndex) { return this.table.tiers[tierIndex]; }
  get highestTier() { return this.table.tiers.length - 1; }

  /** Stage 2a: turn a machine into per-axis scores and a composite. */
  score(profile) {
    const cpu = clamp(profile.cpuLogicalCores * 7, 5, 100);
    const memory = clamp(profile.systemMemoryGb * 4, 2, 100);
    const vram = clamp(profile.vramGb * 8, 0, 100);

    const known = this.gpus.tryGetScore(profile.gpuName);
    let gpu;
    let estimated = true;

    if (known.found) {
      gpu = known.score;
      estimated = false;
    } else {
      // Unknown card: guess low. CPU capability is a weak proxy, VRAM a slightly better one.
      gpu = clamp(cpu * 0.5, 5, QualityScaler.UNKNOWN_GPU_SCORE_CAP);
      if (profile.vramGb > 0) {
        gpu = clamp(Math.max(gpu, vram * 0.8), 5, QualityScaler.UNKNOWN_GPU_SCORE_CAP + 15);
      }
    }

    if (profile.isSoftwareRasterizer) gpu = Math.min(gpu, 8);
    if (profile.isBatteryPowered) gpu *= 0.8;

    const w = this.table.classification.weights;
    const composite = w.gpuScore * gpu + w.cpuScore * cpu + w.memoryScore * memory + w.vramScore * vram;

    return {
      gpuScore: gpu,
      cpuScore: cpu,
      memoryScore: memory,
      vramScore: vram,
      composite,
      gpuMatchedKey: known.key,
      gpuWasEstimated: estimated,
    };
  }

  /** Stage 2b: composite -> tier. Thresholds are stored descending; first match wins. */
  classify(profile) {
    const { composite } = this.score(profile);
    for (const threshold of this.table.classification.thresholds) {
      if (composite >= threshold.minScore) return this.indexOf(threshold.tier);
    }
    return 0;
  }

  /** Stage 3: materialise a tier's row of the table into live settings. */
  buildSettings(tierIndex) {
    const def = this.definitionOf(tierIndex);
    return {
      tier: tierIndex,
      tierName: def.name,
      renderScale: def.renderScale,
      shadowsEnabled: def.shadowsEnabled,
      shadowResolution: def.shadowResolution,
      antiAliasing: def.antiAliasing,
      anisotropicFiltering: def.anisotropicFiltering,
      textureMipBias: def.textureMipBias,
      drawDistance: def.drawDistance,
      maxVisibleLights: def.maxVisibleLights,
      postProcessing: def.postProcessing,
      particleBudget: def.particleBudget,
      targetFrameRate: def.targetFrameRate,
      maxPixelCount: def.maxPixelCount,
    };
  }

  resolve(profile) { return this.buildSettings(this.classify(profile)); }
}

export const GovernorAction = {
  None: "none",
  ScaledDown: "scaled-down",
  ScaledUp: "scaled-up",
  TierDropped: "tier-dropped",
  TierRaised: "tier-raised",
  FloorReached: "floor",
  CeilingReached: "ceiling",
};

/**
 * Stage 4: the feedback loop.
 *
 * Scaling DOWN walks this ladder and stops at the first lever that recovers the budget:
 *   renderScale -> particleBudget -> shadowResolution -> shadows off -> lights -> MSAA -> drop a tier
 *
 * Scaling UP walks it backwards, only after a second of proven headroom, and can climb into a higher
 * tier once everything in the current one is restored. Hysteresis (0.80x / 1.15x budget) plus a
 * cooldown is what stops quality oscillating visibly.
 */
export class FrameGovernor {
  constructor(table, settings, enabled = true) {
    this.table = table;
    this.scaler = new QualityScaler(table);
    this.settings = { ...settings };
    this.enabled = enabled;
    this.smoothedFrameMs = 0;
    this.overshootStreak = 0;
    this.headroomStreak = 0;
    this.cooldownFrames = 0;
    this.frameIndex = 0;
    this.adjustmentsMade = 0;
    this.lastAction = GovernorAction.None;
    this.history = [];
  }

  get tier() { return this.settings.tier; }
  get tierName() { return this.settings.tierName; }
  get targetFrameMs() { return this.settings.targetFrameRate > 0 ? 1000 / this.settings.targetFrameRate : 16.6; }

  get renderScaleFloor() {
    const g = this.table.governor;
    return this.settings.tier === 0 ? g.renderScaleHardFloor : g.renderScaleFloor;
  }

  update(frameMilliseconds) {
    this.frameIndex += 1;
    if (this.cooldownFrames > 0) this.cooldownFrames -= 1;

    const cfg = this.table.governor;

    if (!this.enabled || !(frameMilliseconds > 0) || Number.isNaN(frameMilliseconds)) {
      this.lastAction = GovernorAction.None;
      return this.lastAction;
    }

    this.smoothedFrameMs = this.smoothedFrameMs <= 0
      ? frameMilliseconds
      : this.smoothedFrameMs * (1 - cfg.smoothingAlpha) + frameMilliseconds * cfg.smoothingAlpha;

    const budget = this.targetFrameMs;

    if (this.smoothedFrameMs > budget * cfg.overshootRatio) {
      this.overshootStreak += 1;
      this.headroomStreak = 0;
    } else if (this.smoothedFrameMs < budget * cfg.headroomRatio) {
      this.headroomStreak += 1;
      this.overshootStreak = 0;
    } else {
      // Inside the hysteresis band: the machine is coping, so deliberately do nothing.
      this.overshootStreak = 0;
      this.headroomStreak = 0;
    }

    if (this.overshootStreak >= cfg.overshootSamplesRequired) {
      this.overshootStreak = 0;
      this.lastAction = this.stepDown();
    } else if (this.headroomStreak >= cfg.headroomSamplesRequired) {
      this.headroomStreak = 0;
      this.lastAction = this.stepUp();
    } else {
      this.lastAction = GovernorAction.None;
    }

    if (this.lastAction !== GovernorAction.None) {
      this.history.push({ frame: this.frameIndex, action: this.lastAction, ...this.summary() });
      if (this.history.length > 200) this.history.shift();
    }

    return this.lastAction;
  }

  stepDown() {
    const cfg = this.table.governor;
    const s = this.settings;
    const floor = this.renderScaleFloor;

    if (s.renderScale - cfg.renderScaleStep >= floor - 1e-4) {
      s.renderScale = Math.max(floor, s.renderScale - cfg.renderScaleStep);
      return this.bumped(GovernorAction.ScaledDown);
    }
    if (s.particleBudget > 200) {
      s.particleBudget = Math.max(200, Math.floor(s.particleBudget / 2));
      return this.bumped(GovernorAction.ScaledDown);
    }
    if (s.shadowsEnabled && s.shadowResolution > 512) {
      s.shadowResolution = Math.floor(s.shadowResolution / 2);
      return this.bumped(GovernorAction.ScaledDown);
    }
    if (s.shadowsEnabled) {
      s.shadowsEnabled = false;
      s.shadowResolution = 0;
      return this.bumped(GovernorAction.ScaledDown);
    }
    if (s.maxVisibleLights > 1) {
      s.maxVisibleLights = Math.max(1, Math.floor(s.maxVisibleLights / 2));
      return this.bumped(GovernorAction.ScaledDown);
    }
    if (s.antiAliasing > 0) {
      s.antiAliasing = Math.max(0, Math.floor(s.antiAliasing / 2));
      return this.bumped(GovernorAction.ScaledDown);
    }
    if (s.tier > 0 && this.cooldownFrames === 0) {
      this.dropTier();
      return GovernorAction.TierDropped;
    }
    return GovernorAction.FloorReached;
  }

  stepUp() {
    const cfg = this.table.governor;
    const s = this.settings;
    const def = this.scaler.definitionOf(s.tier);

    if (s.antiAliasing < def.antiAliasing) {
      s.antiAliasing = Math.min(def.antiAliasing, Math.max(1, s.antiAliasing * 2));
      return this.bumped(GovernorAction.ScaledUp);
    }
    if (s.maxVisibleLights < def.maxVisibleLights) {
      s.maxVisibleLights = Math.min(def.maxVisibleLights, Math.max(1, s.maxVisibleLights * 2));
      return this.bumped(GovernorAction.ScaledUp);
    }
    if (!s.shadowsEnabled && def.shadowsEnabled) {
      s.shadowsEnabled = true;
      s.shadowResolution = Math.max(512, Math.floor(def.shadowResolution / 2));
      return this.bumped(GovernorAction.ScaledUp);
    }
    if (s.shadowsEnabled && s.shadowResolution < def.shadowResolution) {
      s.shadowResolution = Math.min(def.shadowResolution, Math.max(512, s.shadowResolution * 2));
      return this.bumped(GovernorAction.ScaledUp);
    }
    if (s.particleBudget < def.particleBudget) {
      s.particleBudget = Math.min(def.particleBudget, Math.max(200, s.particleBudget * 2));
      return this.bumped(GovernorAction.ScaledUp);
    }
    if (s.renderScale < def.renderScale - 1e-4) {
      s.renderScale = Math.min(def.renderScale, s.renderScale + cfg.renderScaleStep);
      return this.bumped(GovernorAction.ScaledUp);
    }
    // Everything this tier offers is restored and there is still headroom: the tier itself was too
    // pessimistic. This is how an unidentified GPU climbs out of the conservative guess.
    if (s.tier < this.scaler.highestTier && this.cooldownFrames === 0) {
      this.raiseTier();
      return GovernorAction.TierRaised;
    }
    return GovernorAction.CeilingReached;
  }

  bumped(action) { this.adjustmentsMade += 1; return action; }

  dropTier() {
    this.settings = this.scaler.buildSettings(this.settings.tier - 1);
    this.cooldownFrames = this.table.governor.tierDropCooldownFrames;
    this.overshootStreak = 0;
    this.adjustmentsMade += 1;
  }

  raiseTier() {
    this.settings = this.scaler.buildSettings(this.settings.tier + 1);
    this.cooldownFrames = this.table.governor.tierDropCooldownFrames;
    this.headroomStreak = 0;
    this.adjustmentsMade += 1;
  }

  summary() {
    const s = this.settings;
    return {
      tierName: s.tierName,
      renderScale: s.renderScale,
      shadows: s.shadowsEnabled ? s.shadowResolution : 0,
      antiAliasing: s.antiAliasing,
      lights: s.maxVisibleLights,
      postProcessing: s.postProcessing,
      particleBudget: s.particleBudget,
      targetFrameRate: s.targetFrameRate,
    };
  }

  describeLastAction() {
    switch (this.lastAction) {
      case GovernorAction.ScaledDown: return "reduced quality to hold the frame budget";
      case GovernorAction.ScaledUp: return "headroom available, restoring quality";
      case GovernorAction.TierDropped: return `dropped to ${this.settings.tierName}`;
      case GovernorAction.TierRaised: return `raised to ${this.settings.tierName}`;
      case GovernorAction.FloorReached: return "already at the lowest quality Spark will go";
      case GovernorAction.CeilingReached: return "already at the highest quality this machine was given";
      default: return "governor idle";
    }
  }
}

/**
 * Stage 1: probe. Mirrors EnvironmentHardwareProbe, using what a browser can actually see.
 *
 * The C# probe gets GPU name and VRAM from IRenderBackend.QueryDeviceCapabilities(); here it gets the
 * name from WEBGL_debug_renderer_info. VRAM is not exposed to web pages, so it stays 0 unless a
 * profile overrides it — the same conservative failure direction the engine uses.
 */
export function probeHardware({ gl, overrides = {} } = {}) {
  const detectedGpu = overrides.gpuName !== undefined ? overrides.gpuName : readGpuName(gl);

  return {
    cpuName: overrides.cpuName ?? `${navigator.hardwareConcurrency ?? "?"} logical cores`,
    cpuLogicalCores: overrides.cpuLogicalCores ?? navigator.hardwareConcurrency ?? 4,
    systemMemoryGb: overrides.systemMemoryGb ?? navigator.deviceMemory ?? 8,
    gpuName: detectedGpu,
    vramGb: overrides.vramGb ?? 0,
    isSoftwareRasterizer: overrides.isSoftwareRasterizer ?? /swiftshader|software|llvmpipe|basic render/i.test(detectedGpu),
    isBatteryPowered: overrides.isBatteryPowered ?? false,
    displayWidth: window.innerWidth,
    displayHeight: window.innerHeight,
    osDescription: navigator.platform || navigator.userAgent,
  };
}

function readGpuName(gl) {
  try {
    const ext = gl?.getExtension("WEBGL_debug_renderer_info");
    if (!ext) return "";
    return gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) || "";
  } catch {
    return "";
  }
}

/** Battery state, where the browser exposes it. Unknown means "assume plugged in". */
export async function readBatteryState() {
  try {
    if (!navigator.getBattery) return false;
    const battery = await navigator.getBattery();
    return battery.discharging && battery.level < 0.35;
  } catch {
    return false;
  }
}

export function describe(profile) {
  const gpu = profile.gpuName || "not identified";
  return `${profile.cpuName} · ${profile.systemMemoryGb} GB RAM · ${gpu}` +
    (profile.vramGb ? ` · ${profile.vramGb} GB VRAM` : "") +
    (profile.isSoftwareRasterizer ? " [software]" : "");
}
