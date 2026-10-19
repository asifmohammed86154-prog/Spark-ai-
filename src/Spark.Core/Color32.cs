using System;

namespace Spark.Core;

/// <summary>RGBA colour packed into 32 bits. Value type, safe to store in bulk.</summary>
public readonly record struct Color32(byte R, byte G, byte B, byte A)
{
    public static readonly Color32 White = new(255, 255, 255, 255);
    public static readonly Color32 Black = new(0, 0, 0, 255);
    public static readonly Color32 Red = new(255, 0, 0, 255);
    public static readonly Color32 Green = new(0, 255, 0, 255);
    public static readonly Color32 Blue = new(0, 0, 255, 255);
    public static readonly Color32 Clear = new(0, 0, 0, 0);
    public static readonly Color32 Grey = new(128, 128, 128, 255);

    /// <summary>Parses <c>#RRGGBB</c> or <c>#RRGGBBAA</c>. Returns <see cref="White"/> on bad input.</summary>
    public static Color32 FromHex(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return White;

        ReadOnlySpan<char> s = hex.AsSpan().Trim();
        if (!s.IsEmpty && s[0] == '#') s = s.Slice(1);

        if (s.Length != 6 && s.Length != 8) return White;

        byte[] bytes = new byte[s.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            if (!byte.TryParse(s.Slice(i * 2, 2), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out bytes[i]))
            {
                return White;
            }
        }

        byte a = bytes.Length == 4 ? bytes[3] : (byte)255;
        return new Color32(bytes[0], bytes[1], bytes[2], a);
    }

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}{A:X2}";
}
