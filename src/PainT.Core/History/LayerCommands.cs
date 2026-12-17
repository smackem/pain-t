namespace PainT.Core.History;

/// <summary>Undoable change of the layer list (add, delete, duplicate, reorder) and the active layer.</summary>
internal sealed class LayerStructureCommand : IUndoableCommand
{
    private readonly Document _document;
    private readonly Layer[] _before;
    private readonly int _beforeActive;
    private readonly Layer[] _after;
    private readonly int _afterActive;

    public LayerStructureCommand(
        Document document, string name, Layer[] before, int beforeActive, Layer[] after, int afterActive)
    {
        _document = document;
        Name = name;
        _before = before;
        _beforeActive = beforeActive;
        _after = after;
        _afterActive = afterActive;

        // Layers present in only one of the two states are kept alive by this command alone.
        var onlyBefore = before.Except(after);
        var onlyAfter = after.Except(before);
        ByteSize = onlyBefore.Concat(onlyAfter).Sum(l => (long)l.Pixels.Data.Length);
    }

    public string Name { get; }

    public long ByteSize { get; }

    public void Undo() => _document.RestoreLayers(_before, _beforeActive);

    public void Redo() => _document.RestoreLayers(_after, _afterActive);
}

internal sealed class LayerPropertyCommand(Document document, string name, Action undo, Action redo) : IUndoableCommand
{
    public string Name { get; } = name;

    public long ByteSize => 64;

    public void Undo()
    {
        undo();
        document.NotifyLayerPropertiesChanged();
    }

    public void Redo()
    {
        redo();
        document.NotifyLayerPropertiesChanged();
    }
}
