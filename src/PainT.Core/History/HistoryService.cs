namespace PainT.Core.History;

/// <summary>Bounded undo/redo stacks (FR-14). Keeps at least <see cref="MinEntries"/> entries regardless of budget.</summary>
public sealed class HistoryService
{
    public const int MinEntries = 20;

    private readonly Document _document;
    private readonly List<IUndoableCommand> _undo = [];
    private readonly List<IUndoableCommand> _redo = [];
    private long _bytes;

    public HistoryService(Document document) => _document = document;

    public Document Document => _document;

    /// <summary>Soft memory budget. Oldest entries are dropped when exceeded, but never below the minimum count.</summary>
    public long MemoryBudgetBytes { get; set; } = 512L * 1024 * 1024;

    public long UsedBytes => _bytes;

    public int UndoCount => _undo.Count;

    public int RedoCount => _redo.Count;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public string? UndoName => _undo.Count > 0 ? _undo[^1].Name : null;

    public string? RedoName => _redo.Count > 0 ? _redo[^1].Name : null;

    public event EventHandler? Changed;

    public void Push(IUndoableCommand command)
    {
        foreach (var dropped in _redo)
        {
            _bytes -= dropped.ByteSize;
        }

        _redo.Clear();
        _undo.Add(command);
        _bytes += command.ByteSize;
        Trim();
        _document.MarkDirty();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        if (_undo.Count == 0)
        {
            return;
        }

        var command = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        command.Undo();
        _redo.Add(command);
        _document.MarkDirty();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        if (_redo.Count == 0)
        {
            return;
        }

        var command = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        command.Redo();
        _undo.Add(command);
        _document.MarkDirty();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        _bytes = 0;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Starts a changed-region transaction on a layer; commit it to record one undo step.</summary>
    public LayerTransaction BeginLayerEdit(string name, Layer layer) => new(this, _document, name, layer);

    private void Trim()
    {
        while (_bytes > MemoryBudgetBytes && _undo.Count > MinEntries)
        {
            _bytes -= _undo[0].ByteSize;
            _undo.RemoveAt(0);
        }
    }
}
