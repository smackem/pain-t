namespace PainT.Core;

/// <summary>A straight-alpha (non-premultiplied) 8-bit RGBA colour.</summary>
public readonly record struct Rgba32(byte R, byte G, byte B, byte A)
{
    public static Rgba32 Transparent => new(0, 0, 0, 0);

    public static Rgba32 White => new(255, 255, 255, 255);

    public static Rgba32 Black => new(0, 0, 0, 255);

    public Rgba32 WithAlpha(byte alpha) => this with { A = alpha };
}
