using PainT.Core;
using PainT.Core.History;

namespace PainT.Core.Tests;

public class HistoryTests
{
    private sealed class CountingCommand(string name, long size) : IUndoableCommand
    {
        public string Name { get; } = name;

        public long ByteSize { get; } = size;

        public int Undos { get; private set; }

        public int Redos { get; private set; }

        public void Undo() => Undos++;

        public void Redo() => Redos++;
    }

    [Fact]
    public void NewEdit_ClearsRedoStack()
    {
        var doc = Document.Create(4, 4, Rgba32.Transparent);
        var h = doc.History;
        var a = new CountingCommand("a", 10);
        h.Push(a);
        h.Push(new CountingCommand("b", 10));
        h.Undo();
        Assert.True(h.CanRedo);
        Assert.Equal("b", h.RedoName);

        h.Push(new CountingCommand("c", 10));
        Assert.False(h.CanRedo);
        Assert.Equal(2, h.UndoCount);
        Assert.Equal("c", h.UndoName);
        Assert.Equal(20, h.UsedBytes);
    }

    [Fact]
    public void UndoRedo_CallCommandsAndRaiseChanged()
    {
        var doc = Document.Create(4, 4, Rgba32.Transparent);
        var h = doc.History;
        int changes = 0;
        h.Changed += (_, _) => changes++;
        var cmd = new CountingCommand("x", 1);
        h.Push(cmd);
        h.Undo();
        h.Redo();
        Assert.Equal((1, 1), (cmd.Undos, cmd.Redos));
        Assert.Equal(3, changes);
        h.Undo();
        h.Undo();
        Assert.False(h.CanUndo);
    }

    [Fact]
    public void Budget_EvictsOldestButKeepsMinimumEntries()
    {
        var doc = Document.Create(4, 4, Rgba32.Transparent);
        var h = doc.History;
        h.MemoryBudgetBytes = 100;
        for (int i = 0; i < 40; i++)
        {
            h.Push(new CountingCommand($"c{i}", 50));
        }

        Assert.Equal(HistoryService.MinEntries, h.UndoCount);
        Assert.Equal("c39", h.UndoName);
    }

    [Fact]
    public void Budget_AllowsManyEntriesWhenSmall()
    {
        var doc = Document.Create(4, 4, Rgba32.Transparent);
        var h = doc.History;
        h.MemoryBudgetBytes = 1000;
        for (int i = 0; i < 100; i++)
        {
            h.Push(new CountingCommand($"c{i}", 1));
        }

        Assert.Equal(100, h.UndoCount);
    }

    [Fact]
    public void Commit_WithoutChange_RecordsNothing()
    {
        var doc = Document.Create(10, 10, Rgba32.White);
        var tx = doc.History.BeginLayerEdit("noop", doc.ActiveLayer!);
        tx.Touch(new IntRect(0, 0, 10, 10));
        Assert.False(tx.Commit());
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public void LayerTransaction_StoresOnlyChangedTiles()
    {
        var doc = Document.Create(512, 512, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        var tx = doc.History.BeginLayerEdit("edit", layer);
        tx.Touch(new IntRect(0, 0, 512, 512));
        layer.Pixels.SetPixel(5, 5, Rgba32.Black);
        Assert.True(tx.Commit());
        // One 64x64 tile changed, saved twice (before+after).
        Assert.Equal(64L * 64 * 4 * 2, doc.History.UsedBytes);
    }

    [Fact]
    public void Undo_MarksDocumentDirty()
    {
        var doc = Document.Create(4, 4, Rgba32.Transparent);
        doc.History.Push(new CountingCommand("x", 1));
        doc.MarkClean();
        doc.History.Undo();
        Assert.True(doc.IsDirty);
    }
}
