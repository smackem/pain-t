---
sessionId: session-261216-204153-4mpx
---

# Requirements

### Overview & Goals
Add the requested image operations to PainT: fill the active selection with foreground or background color (bare comma for foreground fill and bare period for background fill), resize image pixels, resize the canvas, and provide the specified Filters menu.

### Functional Requirements
- Fill the current selection on the active unlocked layer with the chosen color, respecting partial mask coverage and color alpha; when no selection exists, operate over the whole layer/canvas, consistent with `PixelOps.ClearSelected`. Bare comma invokes foreground fill; bare period invokes background fill.
- `Resize Image` scales every layer while preserving layer order, names, visibility, opacity, and selection; offer nearest-neighbour, bilinear, and bicubic interpolation.
- `Resize Canvas` crops or extends the canvas while preserving existing pixel coordinates at the top-left; newly exposed pixels are transparent and layers/selection remain aligned.
- Add `Invert Colors`, `Black and White`, `Brighten`, `Darken`, `Gaussian Blur`, and `Median Blur` under a Filters menu. Filters target the editable active layer and respect the selection.
- Brighten, Darken, Gaussian Blur, and Median Blur expose adjustable amount/radius controls in dialogs; Invert and Black and White apply directly.
- Resize and filter edits participate in undo/redo and honor existing dimension, memory, and locked/hidden-layer safeguards.

### Scope
- Keep the existing Core/App project split and normal-alpha compositing model.
- Preserve alpha for color-only filters; image resampling must avoid transparent-edge color halos.
- No new filter families, layer-wide batch filter interface, or alternate canvas anchor modes.

# Technical Design

### Current Implementation
- `MainWindow.axaml` provides File/Edit/View menus; `MainWindow.axaml.cs` binds menu gestures through `ShortcutMap`.
- `MainViewModel` owns app commands and document actions. `DeleteSelection` is the established pattern: finish the active tool interaction, locate the editable layer, open a `LayerTransaction`, apply a `PixelOps` operation, and commit.
- `PixelOps.Fill` applies region fills with selection coverage and alpha; `SelectionMask` and `Compositor` are dimension-fixed. `DocumentViewModel` creates its compositor, while `CanvasView.SyncBitmap` recreates the UI bitmap when dimensions differ.
- `IDialogService`/`DialogService` contain modal UI, and `FakeDialogs` plus `PainT.App.Tests` provide the dialog and command test seam. Core raster tests live in `PainT.Core.Tests`.

### Key Decisions
- Keep raster algorithms and document state/history in `PainT.Core`; `MainViewModel` coordinates UI commands and `IDialogService` collects parameters.
- Use Core document-state history commands for dimension-changing operations so resize remains undoable without swapping the document or adding a second history owner. Layer filters/fills use existing `LayerTransaction` history.
- Image resize resamples each layer independently; selection coverage is resampled with nearest-neighbour to keep mask boundaries discrete. Canvas resize copies/crops at the top-left and updates the selection mask in the same coordinate system.

### Proposed Changes
- Extend `PixelOps` with selection-fill and active-layer filter operations; add a resampling/resize implementation in Core supporting all three requested kernels. Validate output dimensions and aggregate memory through `Limits` before allocating.
- Add undoable document-state changes for image and canvas dimensions, layer buffers, and selection. Notify `DocumentViewModel` when dimensions change so it rebuilds its `Compositor`; `CanvasView` then refreshes its `WriteableBitmap`, and selection overlays redraw.
- Extend the Edit menu with foreground/background selection-fill commands and bind bare comma to foreground fill and bare period to background fill in `ShortcutMap`/`MainWindow.axaml.cs`.
- Add Image and Filters menu commands in `MainWindow.axaml`; route actions through `MainViewModel`. Extend `IDialogService`/`DialogService` with resize and adjustable filter dialogs.
- Implement color-only filters with alpha preservation and selection coverage; implement Gaussian and median kernels over the active layer and commit each chosen filter as one undoable edit.

### Architecture Diagram
```mermaid
graph LR
 UI[MainWindow menus] --> VM[MainViewModel]
 VM --> Dialogs[IDialogService dialogs]
 VM --> Ops[Core raster and resize operations]
 Ops --> Doc[Document and layers]
 Doc --> Hist[Document history]
 Doc --> Comp[Compositor]
 Comp --> Canvas[CanvasView and overlay]
```
The App layer owns menus, gestures, dialogs, and command orchestration. Core owns pixel transformations and undoable document state; the compositor and canvas are refreshed from the updated document dimensions and pixels.

### File Structure
- Modify `src/PainT.Core/Raster/PixelOps.cs` and add Core raster/resampling operations under `src/PainT.Core/Raster/`.
- Modify `src/PainT.Core/Document/Document.cs`, `SelectionMask.cs`, and document history implementation under `src/PainT.Core/History/` for dimension-aware undo/redo.
- Modify `src/PainT.App/ViewModels/MainViewModel.cs`, `DocumentViewModel.cs`, `Services/ShortcutMap.cs`, `Services/IDialogService.cs`, `Services/DialogService.cs`, `Views/MainWindow.axaml`, and `Views/MainWindow.axaml.cs`; add resize/filter dialog views and option models under `src/PainT.App/`.
- Extend `tests/PainT.Core.Tests/` and `tests/PainT.App.Tests/` for raster results, history, dialogs, and shortcuts.

# Testing

### Validation Approach
Run targeted Core and App tests, then `dotnet test PainT.sln`. Validate pixel outcomes, selection clipping, history restoration, dialog cancellation, and command/gesture wiring.

### Key Scenarios
- Foreground and background fills use the correct colors, preserve alpha/partial selection coverage, affect only the editable active layer, and undo/redo exactly; bare comma invokes foreground fill and bare period invokes background fill.
- Image resize scales all layer pixels using each interpolation mode, preserves layer metadata, updates the mask and dimensions, and survives undo/redo.
- Canvas resize retains pixels at their original coordinates, crops on shrink, adds transparent space on expansion, and restores dimensions and content through undo/redo.
- Each filter produces expected pixels, honors the active selection and alpha rules, commits as one undoable operation, and adjustable dialogs return validated parameters or cancel without edits.
- Over-limit dimensions/memory are rejected before allocation; locked or hidden active layers are not edited.

### Test Changes
- Add Core tests for fills, resampling kernels, selection-mask resizing, canvas crop/expand, each filter, and document-state undo/redo.
- Add App tests for menu commands, bare punctuation shortcuts, dialog parameter/cancel flows, and dimension-driven canvas/compositor refresh.

# Delivery Steps

### ✓ Step 1: Add selection fills and punctuation shortcuts
Users can fill the active selection with foreground color using bare comma or background color using bare period, as well as from Edit menu commands.

- Extend `PixelOps` with a selection-fill operation using the active `LayerTransaction`, selection coverage, and color alpha.
- Add foreground/background fill commands to `MainViewModel`, finishing any active tool interaction before editing.
- Add Edit menu items in `MainWindow.axaml` and bind bare comma to foreground fill and bare period to background fill through `ShortcutMap` and `MainWindow.axaml.cs`.
- Add Core and App tests for correct color, partial mask coverage, no-selection behavior, locked/hidden layers, shortcuts, and undo/redo.

### ✓ Step 2: Implement image resize with interpolation and undo
Resize Image scales the full layered document using the selected interpolation mode and is reversible through document history.

- Add image-resampling operations in `src/PainT.Core/Raster/`, supporting nearest-neighbour, bilinear, and bicubic interpolation with alpha-aware sampling.
- Scale each layer independently while preserving its metadata; resize selection coverage with nearest-neighbour.
- Add a resize dialog and service contract for target dimensions and interpolation, and route the Image menu command through `MainViewModel`.
- Add a Core document-state history command and validate dimensions/memory with `Limits` before allocating.
- Test interpolation outputs, alpha edges, layer preservation, selection sizing, invalid dimensions, dialog cancellation, and undo/redo.

### ✓ Step 3: Implement top-left canvas resize and view refresh
Resize Canvas crops or extends all document planes at the top-left while keeping the UI, selection, and undo history synchronized.

- Add a Core canvas-resize operation that copies overlapping pixels at unchanged coordinates and leaves expanded areas transparent/unselected.
- Extend document-state history to restore dimensions, layer pixels, and selection for canvas changes.
- Notify `DocumentViewModel` of dimension changes, rebuild its `Compositor`, and ensure `CanvasView` and `SelectionOverlay` refresh using the new bounds.
- Add the Resize Canvas dialog and Image menu command; validate dimensions and total memory before mutation.
- Test shrink/expand behavior, selection alignment, view/compositor refresh, and undo/redo.

### ✓ Step 4: Add selection-aware Filters menu operations
The Filters menu provides the six requested operations on the editable active layer, with adjustable controls for parameterized filters.

- Implement Invert Colors, Black and White, Brighten, Darken, Gaussian Blur, and Median Blur in Core raster operations.
- Preserve alpha for color filters and apply all filters through selection coverage and one layer-history transaction.
- Add direct menu commands for Invert/Black and White and parameter dialogs for Brighten/Darken intensity and Gaussian/Median radius via `IDialogService`.
- Add Core output/selection/alpha/history tests and App menu/dialog/cancellation tests for every filter path.