using System;
using System.Collections.Generic;

namespace Spark.Rendering;

/// <summary>
/// Maps GPU name substrings to a 0-100 score. Data, not code: the table lives in
/// <c>engine-data/quality-tiers.json</c> so it can be extended for a new card without rebuilding
/// Spark or the game.
///
/// Matching is case-insensitive and longest-substring-wins, so "RTX 4090" beats "RTX 40" beats "RTX".
/// </summary>
public sealed class GpuScoreDatabase
{
    private readonly Dictionary<string, int> _scores;

    public GpuScoreDatabase(IReadOnlyDictionary<string, int> scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        _scores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach ((string key, int value) in scores)
        {
            if (!string.IsNullOrWhiteSpace(key)) _scores[key.Trim()] = value;
        }
    }

    public int Count => _scores.Count;

    /// <summary>Best score for a GPU name, or false when the card is not in the table.</summary>
    public bool TryGetScore(string? gpuName, out int score)
    {
        score = 0;
        if (string.IsNullOrWhiteSpace(gpuName)) return false;

        string bestKey = string.Empty;
        foreach ((string key, int value) in _scores)
        {
            if (gpuName.Contains(key, StringComparison.OrdinalIgnoreCase) && key.Length > bestKey.Length)
            {
                bestKey = key;
                score = value;
            }
        }

        return bestKey.Length > 0;
    }

    /// <summary>The key that matched, for diagnostics. Empty when nothing matched.</summary>
    public string MatchedKey(string? gpuName)
    {
        if (string.IsNullOrWhiteSpace(gpuName)) return string.Empty;

        string bestKey = string.Empty;
        foreach (string key in _scores.Keys)
        {
            if (gpuName.Contains(key, StringComparison.OrdinalIgnoreCase) && key.Length > bestKey.Length)
                bestKey = key;
        }
        return bestKey;
    }
}
