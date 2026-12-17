using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PainT.Core.Persistence;

public sealed class ProjectFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Reads and writes the layered <c>.s2d</c> project format: a ZIP archive with a JSON manifest and one
/// losslessly compressed raw RGBA entry per layer. Saving never flattens. Loading validates sizes, paths,
/// version and SHA-256 hashes before and while allocating pixel memory (NFR-04, NFR-06).
/// </summary>
public static partial class ProjectFile
{
    public const string Extension = ".s2d";
    public const long MaxFileBytes = 4L * 1024 * 1024 * 1024;

    private const string ManifestName = "manifest.json";
    private const string LayerDirectory = "layers/";
    private const long MaxManifestBytes = 1024 * 1024;
    private const int MaxNameLength = 256;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    [GeneratedRegex("^layers/[0-9a-f]{32}\\.bin$", RegexOptions.CultureInvariant)]
    private static partial Regex LayerFileName();

    /// <summary>Saves the document atomically: a temporary file is written and then swapped in.</summary>
    public static void Save(Document document, string path) =>
        AtomicFile.Write(path, stream => Write(document, stream));

    public static void Write(Document document, Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        var manifest = new ProjectManifest
        {
            Application = "PainT",
            Width = document.Width,
            Height = document.Height,
            ActiveLayer = Math.Max(0, document.ActiveLayerIndex),
        };

        foreach (var layer in document.Layers)
        {
            string file = $"{LayerDirectory}{layer.Id:N}.bin";
            var data = layer.Pixels.Data;
            var entry = zip.CreateEntry(file, CompressionLevel.Fastest);
            using (var entryStream = entry.Open())
            {
                entryStream.Write(data, 0, data.Length);
            }

            manifest.Layers.Add(new ProjectLayerEntry
            {
                Id = layer.Id,
                Name = layer.Name,
                Visible = layer.Visible,
                Opacity = layer.Opacity,
                BlendMode = layer.BlendMode,
                Locked = layer.Locked,
                File = file,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(data)),
            });
        }

        var manifestEntry = zip.CreateEntry(ManifestName, CompressionLevel.Optimal);
        using var manifestStream = manifestEntry.Open();
        JsonSerializer.Serialize(manifestStream, manifest, JsonOptions);
    }

    public static Document Load(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > MaxFileBytes)
        {
            throw new LimitExceededException("The project file is too large.");
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var document = Read(stream);
        document.Name = Path.GetFileNameWithoutExtension(path);
        document.FilePath = path;
        document.MarkClean();
        return document;
    }

    public static Document Read(Stream stream)
    {
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException ex)
        {
            throw new ProjectFormatException("The file is not a valid PainT project (it is not a readable archive).", ex);
        }

        using (zip)
        {
            try
            {
                return ReadArchive(zip);
            }
            catch (InvalidDataException ex)
            {
                throw new ProjectFormatException("The project file is damaged and could not be read.", ex);
            }
        }
    }

    private static Document ReadArchive(ZipArchive zip)
    {
        if (zip.Entries.Count > Limits.MaxLayers + 2)
        {
            throw new ProjectFormatException("The project contains too many archive entries.");
        }

        foreach (var entry in zip.Entries)
        {
            ValidateEntryName(entry);
        }

        var manifestEntry = zip.GetEntry(ManifestName)
            ?? throw new ProjectFormatException("The project is missing its manifest.");
        var manifest = ReadManifest(manifestEntry);
        ValidateManifest(manifest);

        // Everything below allocates, so all declared sizes are validated first.
        Limits.ValidateDimensions(manifest.Width, manifest.Height);
        long layerBytes = (long)manifest.Width * manifest.Height * 4;
        Limits.ValidateDocumentBytes(layerBytes * manifest.Layers.Count);

        var entries = new List<(ProjectLayerEntry Meta, ZipArchiveEntry Entry)>();
        var seenFiles = new HashSet<string>(StringComparer.Ordinal);
        var seenIds = new HashSet<Guid>();
        foreach (var meta in manifest.Layers)
        {
            if (meta.File == null || !LayerFileName().IsMatch(meta.File))
            {
                throw new ProjectFormatException("A layer refers to an invalid archive path.");
            }

            if (!seenFiles.Add(meta.File) || !seenIds.Add(meta.Id))
            {
                throw new ProjectFormatException("The project contains duplicate layers.");
            }

            var entry = zip.GetEntry(meta.File)
                ?? throw new ProjectFormatException($"The pixel data of layer \"{meta.Name}\" is missing.");
            if (entry.Length != layerBytes)
            {
                throw new ProjectFormatException($"The pixel data of layer \"{meta.Name}\" has the wrong size.");
            }

            entries.Add((meta, entry));
        }

        var document = new Document(manifest.Width, manifest.Height);
        foreach (var (meta, entry) in entries)
        {
            var data = new byte[layerBytes];
            using (var entryStream = entry.Open())
            {
                ReadExactly(entryStream, data, meta.Name);
            }

            string hash = Convert.ToHexStringLower(SHA256.HashData(data));
            if (!string.Equals(hash, meta.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new ProjectFormatException($"Integrity check failed for layer \"{meta.Name}\": the project file is corrupt.");
            }

            var layer = new Layer(meta.Name ?? "Layer", PixelBuffer.FromRgba(manifest.Width, manifest.Height, data), meta.Id)
            {
                Visible = meta.Visible,
                Opacity = meta.Opacity,
                BlendMode = meta.BlendMode,
                Locked = meta.Locked,
            };
            document.InsertLayer(layer);
        }

        document.ActiveLayerIndex = Math.Clamp(manifest.ActiveLayer, 0, document.Layers.Count - 1);
        document.MarkClean();
        return document;
    }

    private static void ValidateEntryName(ZipArchiveEntry entry)
    {
        string name = entry.FullName;
        if (name == ManifestName || LayerFileName().IsMatch(name))
        {
            return;
        }

        if (name == LayerDirectory && entry.Length == 0)
        {
            return;
        }

        throw new ProjectFormatException("The project contains an unexpected or unsafe archive path and was rejected.");
    }

    private static ProjectManifest ReadManifest(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxManifestBytes)
        {
            throw new ProjectFormatException("The project manifest is too large.");
        }

        using var buffer = new MemoryStream();
        using (var entryStream = entry.Open())
        {
            var chunk = new byte[8192];
            int read;
            while ((read = entryStream.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (buffer.Length + read > MaxManifestBytes)
                {
                    throw new ProjectFormatException("The project manifest is too large.");
                }

                buffer.Write(chunk, 0, read);
            }
        }

        try
        {
            return JsonSerializer.Deserialize<ProjectManifest>(buffer.ToArray(), JsonOptions)
                ?? throw new ProjectFormatException("The project manifest is empty.");
        }
        catch (JsonException ex)
        {
            throw new ProjectFormatException("The project manifest is not valid.", ex);
        }
    }

    private static void ValidateManifest(ProjectManifest manifest)
    {
        if (manifest.Format != ProjectManifest.FormatId)
        {
            throw new ProjectFormatException("The file is not a PainT project.");
        }

        if (manifest.Version > ProjectManifest.CurrentVersion)
        {
            throw new ProjectFormatException(
                $"The project was created by a newer version of PainT (format version {manifest.Version}). Please update the application.");
        }

        if (manifest.Version < 1)
        {
            throw new ProjectFormatException("The project has an invalid format version.");
        }

        if (manifest.Layers.Count < 1 || manifest.Layers.Count > Limits.MaxLayers)
        {
            throw new ProjectFormatException($"The project must contain between 1 and {Limits.MaxLayers} layers.");
        }

        foreach (var layer in manifest.Layers)
        {
            if (double.IsNaN(layer.Opacity) || layer.Opacity < 0 || layer.Opacity > 1)
            {
                throw new ProjectFormatException("A layer has an invalid opacity.");
            }

            if (!Enum.IsDefined(layer.BlendMode))
            {
                throw new ProjectFormatException("A layer has an invalid blend mode.");
            }

            if (layer.Name is { Length: > MaxNameLength })
            {
                throw new ProjectFormatException("A layer name is too long.");
            }
        }
    }

    private static void ReadExactly(Stream stream, byte[] buffer, string? layerName)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = stream.Read(buffer, total, buffer.Length - total);
            if (read == 0)
            {
                throw new ProjectFormatException($"The pixel data of layer \"{layerName}\" is truncated.");
            }

            total += read;
        }

        if (stream.ReadByte() != -1)
        {
            throw new ProjectFormatException($"The pixel data of layer \"{layerName}\" is larger than declared.");
        }
    }
}
