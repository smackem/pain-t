namespace PainT.Core.History;

/// <summary>
/// A live, previewable change of the selection mask (dragging the outline, floating transforms).
/// Nothing is recorded in history until it is committed.
/// </summary>
public sealed class SelectionEdit
{
    private readonly Document _document;
    private readonly byte[]? _before;

    internal SelectionEdit(Document document)
    {
        _document = document;
        _before = (byte[]?)document.Selection.RawData?.Clone();
    }

    public bool HadSelection => _before != null;

    /// <summary>Resets the mask to its original state, applies <paramref name="edit"/> and notifies listeners.</summary>
    public void Preview(Action<SelectionMask> edit)
    {
        _document.Selection.Restore(_before);
        edit(_document.Selection);
        _document.NotifySelectionChanged();
    }

    /// <summary>Builds the undo command for the current mask, or null when it equals the original.</summary>
    public IUndoableCommand? CreateCommand(string name)
    {
        var after = _document.Selection.RawData;
        bool same = _before == null || after == null
            ? _before == null && after == null
            : _before.AsSpan().SequenceEqual(after);
        return same ? null : new SelectionCommand(_document, name, _before, (byte[]?)after?.Clone());
    }

    public bool Commit(string name)
    {
        var command = CreateCommand(name);
        if (command == null)
        {
            return false;
        }

        _document.History.Push(command);
        return true;
    }

    public void Cancel()
    {
        _document.Selection.Restore(_before);
        _document.NotifySelectionChanged();
    }
}
