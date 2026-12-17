namespace PainT.Core.History;

internal sealed record DocumentDimensionsState(int Width, int Height, PixelBuffer[] Layers, SelectionMask Selection)
{
    public long ByteSize => Layers.Sum(layer => (long)layer.Data.Length) + (Selection.RawData?.LongLength ?? 0);
}

internal sealed class DocumentStateCommand(
    Document document,
    DocumentDimensionsState before,
    DocumentDimensionsState after,
    string name) : IUndoableCommand
{
    public string Name { get; } = name;

    public long ByteSize { get; } = before.ByteSize + after.ByteSize;

    public void Undo() => document.RestoreDimensions(before);

    public void Redo() => document.RestoreDimensions(after);
}