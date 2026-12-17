namespace PainT.Core.History;

/// <summary>Undoable selection change; stores the full mask before and after (null means "no selection").</summary>
internal sealed class SelectionCommand : IUndoableCommand
{
    private readonly Document _document;
    private readonly byte[]? _before;
    private readonly byte[]? _after;

    public SelectionCommand(Document document, string name, byte[]? before, byte[]? after)
    {
        _document = document;
        Name = name;
        _before = before;
        _after = after;
        ByteSize = (before?.Length ?? 0) + (after?.Length ?? 0);
    }

    public string Name { get; }

    public long ByteSize { get; }

    public void Undo() => _document.RestoreSelection(_before);

    public void Redo() => _document.RestoreSelection(_after);
}
