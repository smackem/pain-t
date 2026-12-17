namespace PainT.Core.History;

public interface IUndoableCommand
{
    string Name { get; }

    /// <summary>Approximate memory held by this command, used for the history budget.</summary>
    long ByteSize { get; }

    void Undo();

    void Redo();
}
