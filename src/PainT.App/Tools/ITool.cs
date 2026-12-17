using Avalonia.Input;
using PainT.App.ViewModels;

namespace PainT.App.Tools;

/// <param name="X">Image-space X (fractional; pixel i covers [i, i+1)).</param>
/// <param name="Y">Image-space Y.</param>
/// <param name="Modifiers">Keyboard modifiers held during the event.</param>
/// <param name="Secondary">True for the right mouse button (tools use the background colour).</param>
/// <param name="ViewScale">View DIPs per image pixel, so tools can hit-test handles at a constant screen size.</param>
public readonly record struct ToolPointer(double X, double Y, KeyModifiers Modifiers, bool Secondary, double ViewScale = 1.0);

/// <summary>A canvas tool. Tools are thin: they translate pointer input into Core operations.</summary>
public interface ITool
{
    ToolKind Kind { get; }

    /// <summary>Returns true when the tool starts an interaction and wants to receive move/up events.</summary>
    bool PointerDown(DocumentViewModel document, ToolPointer pointer);

    void PointerMove(DocumentViewModel document, ToolPointer pointer);

    void PointerUp(DocumentViewModel document, ToolPointer pointer);

    /// <summary>
    /// Finishes or commits any in-progress interaction (tool switch, document change, undo, layer edits).
    /// The tool stays selected.
    /// </summary>
    void FinishInteraction(DocumentViewModel? document);

    /// <summary>The tool became the active tool for <paramref name="document"/>.</summary>
    void Activated(DocumentViewModel? document)
    {
    }

    /// <summary>Another tool was selected (or the document went away).</summary>
    void Deactivated(DocumentViewModel? document)
    {
    }

    /// <summary>The mouse cursor shown over the canvas while this tool is active.</summary>
    StandardCursorType Cursor => StandardCursorType.Cross;

    /// <summary>The cursor for a hover position (for example resize arrows over a handle).</summary>
    StandardCursorType GetCursor(DocumentViewModel document, ToolPointer pointer) => Cursor;

    /// <summary>Handles a key press; returns true when the key was consumed.</summary>
    bool KeyDown(DocumentViewModel document, Key key, KeyModifiers modifiers) => false;
}
