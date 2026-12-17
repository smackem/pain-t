using PainT.Core.Persistence;

namespace PainT.Core.Tests;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("paint-atomic").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Write_CreatesAndReplacesFile()
    {
        string path = Path.Combine(_dir, "a.bin");
        AtomicFile.WriteAllBytes(path, [1, 2, 3]);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(path));
        AtomicFile.WriteAllBytes(path, [9]);
        Assert.Equal([9], File.ReadAllBytes(path));
        Assert.Single(Directory.GetFileSystemEntries(_dir));
    }

    [Fact]
    public void FailedWrite_LeavesOriginalIntactAndNoTempFiles()
    {
        string path = Path.Combine(_dir, "keep.bin");
        File.WriteAllBytes(path, [7, 7, 7]);
        Assert.Throws<InvalidOperationException>(() => AtomicFile.Write(path, stream =>
        {
            stream.WriteByte(1);
            throw new InvalidOperationException("boom");
        }));
        Assert.Equal([7, 7, 7], File.ReadAllBytes(path));
        Assert.Single(Directory.GetFileSystemEntries(_dir));
    }
}
