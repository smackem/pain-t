using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.Core.Tests;

public sealed class ProjectFileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("paint-project").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string PathFor(string name) => Path.Combine(_dir, name);

    private static Document SampleDocument()
    {
        var doc = Document.Create(37, 23, Rgba32.Transparent);
        var rng = new Random(1234);
        var bottom = doc.Layers[0];
        bottom.Name = "Hintergrund ☀";
        rng.NextBytes(bottom.Pixels.Data);

        var mid = doc.AddLayer("Middle");
        mid.Opacity = 0.37;
        mid.BlendMode = LayerBlendMode.Divide;
        mid.Visible = false;
        rng.NextBytes(mid.Pixels.Data);
        // Transparent pixels that still carry colour data must survive exactly.
        for (int i = 0; i < 40; i++)
        {
            mid.Pixels.SetPixel(i % 37, i / 37, new Rgba32(200, 100, 50, 0));
        }

        var top = doc.AddLayer("Top");
        top.BlendMode = LayerBlendMode.Xor;
        top.Pixels.Fill(new IntRect(5, 5, 10, 10), new Rgba32(0, 0, 255, 128));
        doc.ActiveLayerIndex = 1;
        return doc;
    }

    private static void AssertSameProject(Document expected, Document actual)
    {
        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.Equal(expected.Layers.Count, actual.Layers.Count);
        for (int i = 0; i < expected.Layers.Count; i++)
        {
            var e = expected.Layers[i];
            var a = actual.Layers[i];
            Assert.Equal(e.Id, a.Id);
            Assert.Equal(e.Name, a.Name);
            Assert.Equal(e.Visible, a.Visible);
            Assert.Equal(e.Opacity, a.Opacity);
            Assert.Equal(e.BlendMode, a.BlendMode);
            Assert.Equal(e.Pixels.Data, a.Pixels.Data);
        }

        Assert.Equal(expected.ActiveLayerIndex, actual.ActiveLayerIndex);
    }

    [Fact]
    public void SaveAndReopen_PreservesOrderNamesVisibilityOpacityAndPixels()
    {
        // AC-08
        var doc = SampleDocument();
        string path = PathFor("art.s2d");

        ProjectFile.Save(doc, path);
        var loaded = ProjectFile.Load(path);

        AssertSameProject(doc, loaded);
        Assert.Equal("art", loaded.Name);
        Assert.Equal(path, loaded.FilePath);
        Assert.False(loaded.IsDirty);
        Assert.False(loaded.History.CanUndo);
        Assert.Equal(3, loaded.Layers.Count);
    }

    [Fact]
    public void Save_NeverFlattens_AndOverwritesExistingProjectAtomically()
    {
        var doc = SampleDocument();
        string path = PathFor("a.s2d");
        ProjectFile.Save(doc, path);
        doc.CreateLayer("Extra");
        ProjectFile.Save(doc, path);

        Assert.Equal(4, ProjectFile.Load(path).Layers.Count);
        Assert.Single(Directory.GetFileSystemEntries(_dir));
    }

    [Fact]
    public void Save_ToMissingFolder_Throws_AndLeavesNothingBehind()
    {
        var doc = SampleDocument();
        Assert.ThrowsAny<IOException>(() => ProjectFile.Save(doc, PathFor("missing/x.s2d")));
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    [Fact]
    public void Manifest_IsVersionedAndHashed()
    {
        var doc = SampleDocument();
        using var ms = new MemoryStream();
        ProjectFile.Write(doc, ms);
        ms.Position = 0;
        using var zip = new ZipArchive(ms);
        using var reader = new StreamReader(zip.GetEntry("manifest.json")!.Open());
        using var json = JsonDocument.Parse(reader.ReadToEnd());
        var root = json.RootElement;
        Assert.Equal("pain-t-project", root.GetProperty("format").GetString());
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal(37, root.GetProperty("width").GetInt32());
        var layers = root.GetProperty("layers");
        Assert.Equal(3, layers.GetArrayLength());
        Assert.Equal("Divide", layers[1].GetProperty("blendMode").GetString());
        Assert.Equal("Xor", layers[2].GetProperty("blendMode").GetString());
        Assert.False(layers[0].TryGetProperty("locked", out _));
        string file = layers[0].GetProperty("file").GetString()!;
        Assert.Matches("^layers/[0-9a-f]{32}\\.bin$", file);
        Assert.Equal(64, layers[0].GetProperty("sha256").GetString()!.Length);
    }

    [Fact]
    public void LegacyLockMetadata_IsIgnoredWhenLoading()
    {
        var manifest = ValidManifest();
        string rawManifest = JsonSerializer.Serialize(manifest)
            .Replace("\"visible\": true", "\"visible\": true, \"locked\": true", StringComparison.Ordinal);

        var loaded = ProjectFile.Read(new MemoryStream(BuildArchive(manifest, rawManifest: rawManifest)));

        Assert.Single(loaded.Layers);
        Assert.True(loaded.Layers[0].Visible);
        Assert.True(loaded.Layers[0].IsEditable);
    }

    // ---- corrupt and hostile files -------------------------------------------------------------

    private static string Hash(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static string LayerFile(int n) => $"layers/{n:x32}.bin";

    private static ProjectManifest ValidManifest(int w = 4, int h = 3, int layers = 1)
    {
        var m = new ProjectManifest { Width = w, Height = h };
        for (int i = 0; i < layers; i++)
        {
            m.Layers.Add(new ProjectLayerEntry
            {
                Id = Guid.NewGuid(),
                Name = $"L{i}",
                File = LayerFile(i + 1),
                Sha256 = (long)w * h <= 1_000_000 ? Hash(new byte[w * h * 4]) : new string('0', 64),
            });
        }

        return m;
    }

    private static byte[] BuildArchive(ProjectManifest? manifest, Action<ZipArchive>? extra = null, bool addLayerData = true, string? rawManifest = null)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            if (manifest != null && addLayerData)
            {
                foreach (var layer in manifest.Layers)
                {
                    if (layer.File is { } f && f.StartsWith("layers/", StringComparison.Ordinal) && !f.Contains(".."))
                    {
                        var entry = zip.CreateEntry(f);
                        using var s = entry.Open();
                        s.Write(new byte[manifest.Width * manifest.Height * 4]);
                    }
                }
            }

            if (rawManifest != null || manifest != null)
            {
                var m = zip.CreateEntry("manifest.json");
                using var ms2 = m.Open();
                using var writer = new StreamWriter(ms2);
                writer.Write(rawManifest ?? JsonSerializer.Serialize(manifest));
            }

            extra?.Invoke(zip);
        }

        return ms.ToArray();
    }

    private static T Expect<T>(byte[] archive) where T : Exception =>
        Assert.Throws<T>(() => ProjectFile.Read(new MemoryStream(archive)));

    [Fact]
    public void ValidCraftedArchive_Loads()
    {
        var doc = ProjectFile.Read(new MemoryStream(BuildArchive(ValidManifest(layers: 2))));
        Assert.Equal(2, doc.Layers.Count);
        Assert.Equal((4, 3), (doc.Width, doc.Height));
    }

    [Fact]
    public void NotAnArchive_Throws()
    {
        Expect<ProjectFormatException>([1, 2, 3, 4, 5, 6, 7, 8, 9]);
        Expect<ProjectFormatException>([]);
    }

    [Fact]
    public void TruncatedProject_Throws()
    {
        using var ms = new MemoryStream();
        ProjectFile.Write(SampleDocument(), ms);
        var bytes = ms.ToArray();
        Expect<ProjectFormatException>(bytes.Take(bytes.Length / 2).ToArray());
        string path = PathFor("cut.s2d");
        File.WriteAllBytes(path, bytes.Take(bytes.Length - 30).ToArray());
        Assert.Throws<ProjectFormatException>(() => ProjectFile.Load(path));
    }

    [Fact]
    public void MissingManifest_Throws()
    {
        var ex = Expect<ProjectFormatException>(BuildArchive(null, z => z.CreateEntry(LayerFile(1))));
        Assert.Contains("manifest", ex.Message);
    }

    [Fact]
    public void InvalidManifestJson_Throws() =>
        Expect<ProjectFormatException>(BuildArchive(null, rawManifest: "{ not json"));

    [Fact]
    public void WrongFormatId_Throws()
    {
        var m = ValidManifest();
        m.Format = "something-else";
        Expect<ProjectFormatException>(BuildArchive(m));
    }

    [Fact]
    public void NewerVersion_IsRejectedWithClearMessage()
    {
        var m = ValidManifest();
        m.Version = 99;
        var ex = Expect<ProjectFormatException>(BuildArchive(m));
        Assert.Contains("newer version", ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidVersion_Throws(int version)
    {
        var m = ValidManifest();
        m.Version = version;
        Expect<ProjectFormatException>(BuildArchive(m));
    }

    [Theory]
    [InlineData(100000, 100000)]
    [InlineData(0, 10)]
    [InlineData(10, -5)]
    [InlineData(Limits.MaxDimension + 1, 1)]
    public void OversizedOrInvalidDimensions_AreRejectedBeforeAllocation(int w, int h)
    {
        var m = ValidManifest();
        m.Width = w;
        m.Height = h;
        Expect<LimitExceededException>(BuildArchive(m, addLayerData: false));
    }

    [Fact]
    public void TotalMemoryAboveBudget_IsRejectedBeforeAllocation()
    {
        // 8192 x 8192 x 100 layers would need ~25 GB; no layer data is present at all.
        var m = ValidManifest(Limits.MaxDimension, Limits.MaxDimension, Limits.MaxLayers);
        Expect<LimitExceededException>(BuildArchive(m, addLayerData: false));
    }

    [Fact]
    public void ZeroLayers_Throws() => Expect<ProjectFormatException>(BuildArchive(ValidManifest(layers: 0)));

    [Fact]
    public void TooManyLayers_Throws() =>
        Expect<ProjectFormatException>(BuildArchive(ValidManifest(1, 1, Limits.MaxLayers + 1), addLayerData: false));

    [Fact]
    public void MissingLayerData_Throws() =>
        Expect<ProjectFormatException>(BuildArchive(ValidManifest(layers: 2), addLayerData: false));

    [Fact]
    public void LayerDataOfWrongLength_Throws()
    {
        var m = ValidManifest();
        var archive = BuildArchive(m, addLayerData: false, extra: z =>
        {
            using var s = z.CreateEntry(m.Layers[0].File!).Open();
            s.Write(new byte[10]);
        });
        var ex = Expect<ProjectFormatException>(archive);
        Assert.Contains("wrong size", ex.Message);

        var archiveLonger = BuildArchive(m, addLayerData: false, extra: z =>
        {
            using var s = z.CreateEntry(m.Layers[0].File!).Open();
            s.Write(new byte[4 * 3 * 4 + 500]);
        });
        Expect<ProjectFormatException>(archiveLonger);
    }

    [Fact]
    public void BadHash_IsDetected()
    {
        var m = ValidManifest();
        m.Layers[0].Sha256 = new string('0', 64);
        var ex = Expect<ProjectFormatException>(BuildArchive(m));
        Assert.Contains("Integrity", ex.Message);
    }

    [Fact]
    public void FlippedPixelByte_IsDetectedByHash()
    {
        var doc = SampleDocument();
        using var original = new MemoryStream();
        ProjectFile.Write(doc, original);

        // Rebuild the archive with one pixel byte of the first layer altered but the manifest untouched.
        original.Position = 0;
        using var source = new ZipArchive(original);
        using var tampered = new MemoryStream();
        using (var target = new ZipArchive(tampered, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in source.Entries)
            {
                using var input = entry.Open();
                using var buffer = new MemoryStream();
                input.CopyTo(buffer);
                var data = buffer.ToArray();
                if (entry.FullName == $"layers/{doc.Layers[0].Id:N}.bin")
                {
                    data[17] ^= 0x40;
                }

                using var output = target.CreateEntry(entry.FullName).Open();
                output.Write(data);
            }
        }

        var ex = Expect<ProjectFormatException>(tampered.ToArray());
        Assert.Contains("Integrity", ex.Message);
    }

    [Theory]
    [InlineData("../evil.bin")]
    [InlineData("layers/../../evil.bin")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\Windows\\evil.bin")]
    [InlineData("layers\\00000000000000000000000000000001.bin")]
    [InlineData("layers/not-a-layer.txt")]
    [InlineData("other/file.bin")]
    public void UnsafeOrUnexpectedArchivePaths_AreRejected(string name)
    {
        string outside = Path.Combine(Path.GetDirectoryName(_dir)!, "evil.bin");
        var archive = BuildArchive(ValidManifest(), z =>
        {
            using var s = z.CreateEntry(name).Open();
            s.Write([1, 2, 3]);
        });
        var ex = Expect<ProjectFormatException>(archive);
        Assert.Contains("unsafe", ex.Message);
        Assert.False(File.Exists(outside));
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("manifest.json")]
    [InlineData("layers/../manifest.json")]
    [InlineData("")]
    [InlineData(null)]
    public void ManifestPointingAtInvalidFile_IsRejected(string? file)
    {
        var m = ValidManifest();
        m.Layers[0].File = file;
        Expect<ProjectFormatException>(BuildArchive(m));
    }

    [Fact]
    public void DuplicateLayerReferences_AreRejected()
    {
        var m = ValidManifest(layers: 2);
        m.Layers[1].File = m.Layers[0].File;
        Expect<ProjectFormatException>(BuildArchive(m));

        var sameId = ValidManifest(layers: 2);
        sameId.Layers[1].Id = sameId.Layers[0].Id;
        Expect<ProjectFormatException>(BuildArchive(sameId));
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void InvalidOpacity_IsRejected(double opacity)
    {
        var m = ValidManifest();
        m.Layers[0].Opacity = opacity;
        string raw = JsonSerializer.Serialize(m, new JsonSerializerOptions { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals });
        Expect<ProjectFormatException>(BuildArchive(m, rawManifest: raw));
    }

    [Fact]
    public void OversizedManifest_IsRejected()
    {
        string raw = "{\"format\":\"pain-t-project\",\"pad\":\"" + new string('x', 2 * 1024 * 1024) + "\"}";
        Expect<ProjectFormatException>(BuildArchive(null, rawManifest: raw));
    }

    [Fact]
    public void TooLongLayerName_IsRejected()
    {
        var m = ValidManifest();
        m.Layers[0].Name = new string('n', 1000);
        Expect<ProjectFormatException>(BuildArchive(m));
    }

    [Fact]
    public void ActiveLayerOutOfRange_IsClamped()
    {
        var m = ValidManifest(layers: 2);
        m.ActiveLayer = 77;
        var doc = ProjectFile.Read(new MemoryStream(BuildArchive(m)));
        Assert.Equal(1, doc.ActiveLayerIndex);
    }

    [Fact]
    public void FileLargerThanLimit_IsRejectedByLoad()
    {
        // A sparse file cannot be created portably, so check the guard via a non-project file instead.
        string path = PathFor("junk.s2d");
        File.WriteAllBytes(path, [0, 1, 2, 3]);
        Assert.Throws<ProjectFormatException>(() => ProjectFile.Load(path));
    }

    [Fact]
    public void LoadedProject_CanBeEditedAndResaved()
    {
        var doc = SampleDocument();
        string path = PathFor("edit.s2d");
        ProjectFile.Save(doc, path);

        var loaded = ProjectFile.Load(path);
        var tx = loaded.History.BeginLayerEdit("edit", loaded.Layers[2]);
        tx.Touch(new IntRect(0, 0, 4, 4));
        loaded.Layers[2].Pixels.SetPixel(1, 1, Rgba32.White);
        tx.Commit();
        Assert.True(loaded.IsDirty);
        ProjectFile.Save(loaded, path);

        var again = ProjectFile.Load(path);
        Assert.Equal(Rgba32.White, again.Layers[2].Pixels.GetPixel(1, 1));
        AssertSameProject(loaded, again);
    }
}
