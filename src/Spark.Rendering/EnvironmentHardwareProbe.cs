using System;
using System.IO;

namespace Spark.Rendering;

/// <summary>
/// Probes the real machine. This is where Spark learns what it is running on.
///
/// Honest limitation (documented in docs/02-ADAPTIVE-GRAPHICS.md §2): a managed process cannot
/// enumerate GPUs portably without a native call. So <see cref="HardwareProfile.GpuName"/> and
/// <see cref="HardwareProfile.VramGb"/> come from <see cref="IRenderBackend.QueryDeviceCapabilities"/>
/// when a real backend is present. Until then Spark estimates conservatively — the correct failure
/// direction, because <see cref="FrameGovernor"/> raises quality once frame times prove headroom.
///
/// Every value can be overridden with an environment variable, which is how CI pins a "machine".
/// </summary>
public sealed class EnvironmentHardwareProbe : IHardwareProbe
{
    public const string EnvCpuName = "SPARK_CPU_NAME";
    public const string EnvCpuCores = "SPARK_CPU_CORES";
    public const string EnvMemoryGb = "SPARK_MEMORY_GB";
    public const string EnvGpuName = "SPARK_GPU_NAME";
    public const string EnvVramGb = "SPARK_VRAM_GB";
    public const string EnvSoftwareRasterizer = "SPARK_SOFTWARE_RASTERIZER";
    public const string EnvOnBattery = "SPARK_ON_BATTERY";
    public const string EnvDisplayWidth = "SPARK_DISPLAY_WIDTH";
    public const string EnvDisplayHeight = "SPARK_DISPLAY_HEIGHT";

    private readonly IRenderBackend? _backend;

    public EnvironmentHardwareProbe(IRenderBackend? backend = null) => _backend = backend;

    public HardwareProfile Probe()
    {
        DeviceCapabilities? caps = null;
        if (_backend is not null)
        {
            try { caps = _backend.QueryDeviceCapabilities(); }
            catch (Exception) { caps = null; }
        }

        string gpuName = EnvString(EnvGpuName) ?? caps?.DeviceName ?? string.Empty;
        float vramGb = EnvFloat(EnvVramGb, caps?.VramGb ?? 0f);
        bool software = EnvBool(EnvSoftwareRasterizer, caps?.IsSoftwareRasterizer ?? false);

        return new HardwareProfile
        {
            CpuName = EnvString(EnvCpuName) ?? ReadCpuName(),
            CpuLogicalCores = EnvInt(EnvCpuCores, Environment.ProcessorCount),
            SystemMemoryGb = EnvFloat(EnvMemoryGb, ReadSystemMemoryGb()),
            GpuName = gpuName,
            VramGb = vramGb,
            IsSoftwareRasterizer = software,
            IsBatteryPowered = EnvBool(EnvOnBattery, ReadOnBatteryPower()),
            DisplayWidth = EnvInt(EnvDisplayWidth, 1280),
            DisplayHeight = EnvInt(EnvDisplayHeight, 720),
            OsDescription = System.Runtime.InteropServices.RuntimeInformation.OSDescription
        };
    }

    private static string ReadCpuName()
    {
        if (OperatingSystem.IsLinux())
        {
            try
            {
                foreach (string line in File.ReadLines("/proc/cpuinfo"))
                {
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    if (!line.StartsWith("model name", StringComparison.OrdinalIgnoreCase)) continue;
                    string value = line.Substring(colon + 1).Trim();
                    if (value.Length > 0) return value;
                }
            }
            catch (IOException) { /* /proc unavailable; fall through to Unknown */ }
            catch (UnauthorizedAccessException) { }
        }

        if (OperatingSystem.IsWindows())
        {
            string? id = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER");
            if (!string.IsNullOrWhiteSpace(id)) return id;
        }

        return "Unknown CPU";
    }

    private static float ReadSystemMemoryGb()
    {
        try
        {
            long bytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            if (bytes > 0) return bytes / (1024f * 1024f * 1024f);
        }
        catch (NotSupportedException) { }

        return 4f;
    }

    /// <summary>Best-effort battery detection. Unknown means "assume plugged in".</summary>
    private static bool ReadOnBatteryPower()
    {
        if (!OperatingSystem.IsLinux()) return false;

        try
        {
            const string root = "/sys/class/power_supply";
            if (!Directory.Exists(root)) return false;

            foreach (string supply in Directory.EnumerateDirectories(root))
            {
                string typePath = Path.Combine(supply, "type");
                if (!File.Exists(typePath)) continue;
                if (!File.ReadAllText(typePath).Trim().Equals("Mains", StringComparison.OrdinalIgnoreCase)) continue;

                string onlinePath = Path.Combine(supply, "online");
                if (File.Exists(onlinePath) && File.ReadAllText(onlinePath).Trim() == "0") return true;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return false;
    }

    private static string? EnvString(string name)
    {
        string? value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static float EnvFloat(string name, float fallback)
    {
        string? value = EnvString(name);
        if (value is null) return fallback;
        return float.TryParse(value, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float parsed) ? parsed : fallback;
    }

    private static int EnvInt(string name, int fallback)
    {
        string? value = EnvString(name);
        if (value is null) return fallback;
        return int.TryParse(value, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int parsed) ? parsed : fallback;
    }

    private static bool EnvBool(string name, bool fallback)
    {
        string? value = EnvString(name);
        if (value is null) return fallback;
        if (bool.TryParse(value, out bool parsed)) return parsed;
        if (int.TryParse(value, out int numeric)) return numeric != 0;
        return fallback;
    }
}
