/**
 * The simulated machines the preview offers.
 *
 * These are the browser equivalent of the SPARK_* environment overrides that
 * EnvironmentHardwareProbe accepts in the C# engine: they pin the probe's inputs so you can watch the
 * same build classify differently.
 *
 * `expectedTier` is the tier the shipped quality table produces for that profile.
 * preview/tools/check-quality.mjs asserts it, so this list cannot drift away from the data file.
 */

export const MACHINES = {
  real: {
    label: "This computer (real probe)",
    short: "real",
    overrides: null,
    expectedTier: null,
  },
  flagship: {
    label: "Flagship — RTX 4090, 16 cores, 32 GB, 24 GB VRAM",
    short: "flagship",
    expectedTier: "Ultra",
    overrides: {
      gpuName: "NVIDIA GeForce RTX 4090",
      vramGb: 24,
      cpuLogicalCores: 16,
      systemMemoryGb: 32,
      cpuName: "Flagship CPU (16 logical cores)",
    },
  },
  high: {
    label: "Strong — RTX 3060 12 GB, 6 cores, 16 GB",
    short: "high",
    expectedTier: "High",
    overrides: {
      gpuName: "NVIDIA GeForce RTX 3060",
      vramGb: 12,
      cpuLogicalCores: 6,
      systemMemoryGb: 16,
      cpuName: "6-core CPU (6 logical cores)",
    },
  },
  medium: {
    label: "Mid — GTX 1660 6 GB, 6 cores, 16 GB",
    short: "medium",
    expectedTier: "Medium",
    overrides: {
      gpuName: "NVIDIA GeForce GTX 1660 Ti",
      vramGb: 6,
      cpuLogicalCores: 6,
      systemMemoryGb: 16,
      cpuName: "6-core CPU (6 logical cores)",
    },
  },
  low: {
    label: "Office iGPU — Iris Xe, 4 cores, 8 GB, no VRAM",
    short: "low",
    expectedTier: "Low",
    overrides: {
      gpuName: "Intel(R) Iris(R) Xe Graphics",
      vramGb: 0,
      cpuLogicalCores: 4,
      systemMemoryGb: 8,
      cpuName: "Office CPU (4 logical cores)",
    },
  },
  minimal: {
    label: "Old laptop — UHD 630, 2 cores, 4 GB",
    short: "minimal",
    expectedTier: "Minimal",
    overrides: {
      gpuName: "Intel(R) UHD Graphics 630",
      vramGb: 2,
      cpuLogicalCores: 2,
      systemMemoryGb: 4,
      cpuName: "Old laptop CPU (2 logical cores)",
    },
  },
  unknown: {
    label: "Unknown GPU — 8 cores, 16 GB (conservative start)",
    short: "unknown",
    expectedTier: "Low",
    overrides: {
      gpuName: "Some Unreleased GPU 9000",
      vramGb: 0,
      cpuLogicalCores: 8,
      systemMemoryGb: 16,
      cpuName: "Capable CPU (8 logical cores)",
    },
  },
  software: {
    label: "Software rasterizer — llvmpipe, no GPU",
    short: "software",
    expectedTier: "Minimal",
    overrides: {
      gpuName: "llvmpipe (LLVM 15.0.6, 256 bits)",
      vramGb: 0,
      cpuLogicalCores: 4,
      systemMemoryGb: 8,
      isSoftwareRasterizer: true,
      cpuName: "CPU only (4 logical cores)",
    },
  },
};

export const MACHINE_KEYS = Object.keys(MACHINES);
