namespace PainT.Core;

public sealed class Layer
{
    public Layer(string name, PixelBuffer pixels, Guid? id = null)
    {
        Name = name;
        Pixels = pixels;
        Id = id ?? Guid.NewGuid();
    }

    public Guid Id { get; }

    public string Name { get; set; }

    public bool Visible { get; set; } = true;

    /// <summary>Layer opacity in the range 0..1.</summary>
    public double Opacity { get; set; } = 1.0;

    public LayerBlendMode BlendMode { get; set; } = LayerBlendMode.Normal;

    public bool Locked { get; set; }

    public PixelBuffer Pixels { get; internal set; }

    public byte Opacity255 => (byte)Math.Clamp((int)Math.Round(Opacity * 255.0), 0, 255);

    /// <summary>True when painting is allowed on this layer.</summary>
    public bool IsEditable => Visible && !Locked;
}
