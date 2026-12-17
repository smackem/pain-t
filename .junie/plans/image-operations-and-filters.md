---
sessionId: session-261216-204153-4mpx
---

# Requirements

### Overview & Goals
Add Shift-constrained straight-line drawing with 5° angle snapping to the Pen and Brush tools while preserving their existing freehand behavior and undo semantics.

### Functional Requirements
- Holding Shift while beginning and performing a Pen or Brush drag constrains the gesture to one straight line from the initial pointer-down location to the current pointer location.
- Snap the line direction to the nearest 5° increment relative to the horizontal axis, preserving the pointer's distance from the drag origin.
- Show a live line preview as the pointer moves; replace the prior preview rather than accumulating marks, then commit the final snapped line on pointer-up as one undoable stroke.
- Without Shift, drawing remains the existing interpolated freehand stroke.
- Straight lines retain the selected tool's color (including right-button background color), width/size, opacity, brush tip, selection clipping, and existing locked/hidden-layer protections.

### Scope
- Keep the existing Core/App project split and shared `StrokeTool` implementation for Pen and Brush.
- Apply fixed 5° snapping only to Shift-constrained Pen/Brush lines; do not add a separate line tool, configurable increments, or changes to Shift behavior in other tools.

# Technical Design

### Current Implementation
- `CanvasView` passes `e.KeyModifiers` with pointer-down, move, and up events in `ToolPointer`; no input-routing change is required to detect Shift.
- `PenTool` and `BrushTool` share `StrokeTool`, which opens one `LayerTransaction` at pointer-down and uses Core `Stroker.LineTo` for the current incremental stroke.
- `Stroker` interpolates between points and applies the configured hard/soft or brush-tip behavior. `LayerTransaction` lazily records pre-edit 64×64 tiles and commits the final tile differences to document history.
- `tests/PainT.App.Tests/ToolTests.cs` exercises mouse-driven strokes and undo; `tests/PainT.Core.Tests/StrokerTests.cs` covers rasterized stroke behavior.

### Key Decisions
- Treat Shift-drag as one line anchored at the initial pointer-down; its moving endpoint is the latest pointer position, and the final line is committed on pointer-up.
- Compute the endpoint from the anchor-to-pointer vector by rounding its direction to the nearest 5° increment from the horizontal axis while retaining its length; apply this to both the live preview and final line.
- Make the live preview replaceable by restoring the previous preview region to the transaction's original pixels before rasterizing the updated line. Reuse the existing stroke options, selection mask, and transaction so the preview and final mark share normal tool behavior and create one undo entry.
- Leave the non-Shift freehand path and all other tool modifier behavior unchanged.

### Proposed Changes
- Extend Core stroke/history support so a constrained line can be redrawn from the same anchor without leaving pixels from earlier endpoint previews; invalidate the restored and redrawn area for canvas refresh.
- Update `StrokeTool` to capture Shift mode and the anchor at pointer-down, snap each current endpoint to the nearest 5° increment without changing its distance from the anchor, refresh the snapped line preview, and commit once on pointer-up. Keep the existing `LineTo` path for unmodified freehand strokes.
- Add Core regression coverage for replaceable raster previews and history, plus Avalonia headless App coverage for 5° endpoint snapping, both tools, preserved brush options, selection clipping, and undo/redo.

### Architecture Diagram
```mermaid
graph LR
 Canvas[CanvasView pointer events] --> ToolPointer[ToolPointer modifiers]
 ToolPointer --> StrokeTool[Shared Pen and Brush StrokeTool]
 StrokeTool --> Stroker[Core Stroker]
 Stroker --> Transaction[LayerTransaction]
 Transaction --> History[Document history]
```
`CanvasView` already supplies modifier state. The App tool selects the gesture mode; Core raster/history code redraws the temporary line against the transaction baseline and records only the final stroke.

### File Structure
- Update `src/PainT.App/Tools/StrokeTool.cs` to manage the Shift-constrained drag and endpoint.
- Update `src/PainT.Core/Raster/Stroker.cs` and `src/PainT.Core/History/LayerTransaction.cs` for replaceable line previews using the transaction's original pixels.
- Extend `tests/PainT.Core.Tests/StrokerTests.cs` and `tests/PainT.App.Tests/ToolTests.cs` for raster and pointer-input behavior.

# Testing

### Validation Approach
Run focused Core stroke and App tool tests, then `dotnet test PainT.sln`. Verify final pixels and that the in-progress preview does not leave stale endpoints or create multiple history entries.

### Key Scenarios
- Shift-drag with Pen and Brush produces a straight line whose endpoint direction is snapped to the nearest 5° increment from horizontal while retaining pointer distance, with one undo/redo operation.
- Angle snapping works across horizontal, vertical, diagonal, negative-slope, and near-increment boundary directions.
- Moving the endpoint repeatedly leaves only the latest snapped line preview, while selection clipping and the active layer's lock/visibility safeguards remain effective.
- Brush size, opacity, tip preset, foreground/background color selection, and existing no-Shift freehand strokes behave as before.

### Test Changes
- Add Core coverage for restoring a previously previewed line region and rasterizing a replacement line without losing original layer pixels.
- Add headless App tests for Shift-drag with both tools, snapped endpoint geometry at 5° increments and angle boundaries, one-step undo/redo, and unchanged freehand behavior.

# Delivery Steps

### ✓ Step 1: Add replaceable straight-line preview support to Core
Core can redraw a constrained stroke from a fixed anchor without leaving pixels from earlier pointer endpoints.

- Extend `LayerTransaction` with a bounded way to restore previously touched preview pixels to the transaction's original values while keeping the transaction open.
- Reuse `Stroker` interpolation and the caller's stroke options to rasterize each updated anchor-to-endpoint line.
- Invalidate restored and newly drawn regions so the canvas reflects each preview update.
- Add Core tests for repeated endpoint changes, original non-transparent pixels, selection clipping, and final transaction history.

### ✓ Step 2: Integrate 5° Shift-drag snapping for Pen and Brush
Pen and Brush provide a live Shift-constrained line snapped to 5° increments from pointer-down to pointer-up and commit it as one undoable stroke.

- Update shared `StrokeTool` to select constrained mode when Shift is held for the gesture, retain the anchor, snap the current pointer direction to the nearest 5° while preserving distance, and replace the preview on pointer movement.
- Preserve the existing incremental freehand path when Shift is not held, along with pen hardness, brush presets, size, opacity, right-button color, and layer safeguards.
- Add Avalonia headless tests for both tools, snapped endpoint geometry and angle boundaries, repeated preview updates, no-Shift regression, and one-step undo/redo.