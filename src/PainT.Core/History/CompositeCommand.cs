namespace PainT.Core.History;

/// <summary>Several commands that undo and redo together as one history step.</summary>
public sealed class CompositeCommand : IUndoableCommand
{
    private readonly IReadOnlyList<IUndoableCommand> _commands;

    public CompositeCommand(string name, IReadOnlyList<IUndoableCommand> commands)
    {
        Name = name;
        _commands = commands;
        ByteSize = commands.Sum(c => c.ByteSize);
    }

    public string Name { get; }

    public long ByteSize { get; }

    public void Undo()
    {
        for (int i = _commands.Count - 1; i >= 0; i--)
        {
            _commands[i].Undo();
        }
    }

    public void Redo()
    {
        foreach (var command in _commands)
        {
            command.Redo();
        }
    }
}
