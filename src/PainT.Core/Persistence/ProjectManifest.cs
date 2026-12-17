using System.Text.Json.Serialization;

namespace PainT.Core.Persistence;

/// <summary>The <c>manifest.json</c> of a <c>.s2d</c> project: canvas size and ordered layer metadata.</summary>
public sealed class ProjectManifest
{
    public const string FormatId = "pain-t-project";
    public const int CurrentVersion = 1;

    [JsonPropertyName("format")]
    public string Format { get; set; } = FormatId;

    [JsonPropertyName("version")]
    public int Version { get; set; } = CurrentVersion;

    [JsonPropertyName("application")]
    public string? Application { get; set; }

    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }

    [JsonPropertyName("activeLayer")]
    public int ActiveLayer { get; set; }

    /// <summary>Layers from bottom to top.</summary>
    [JsonPropertyName("layers")]
    public List<ProjectLayerEntry> Layers { get; set; } = [];
}

public sealed class ProjectLayerEntry
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;

    [JsonPropertyName("opacity")]
    public double Opacity { get; set; } = 1.0;

    [JsonPropertyName("blendMode")]
    [JsonConverter(typeof(JsonStringEnumConverter<LayerBlendMode>))]
    public LayerBlendMode BlendMode { get; set; } = LayerBlendMode.Normal;

    [JsonPropertyName("locked")]
    public bool Locked { get; set; }

    /// <summary>Archive path of the raw straight-alpha RGBA8 pixel data, <c>layers/&lt;32 hex digits&gt;.bin</c>.</summary>
    [JsonPropertyName("file")]
    public string? File { get; set; }

    /// <summary>Lower-case hex SHA-256 of the raw pixel data.</summary>
    [JsonPropertyName("sha256")]
    public string? Sha256 { get; set; }
}
