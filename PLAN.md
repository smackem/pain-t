# 2D Image Editor

Software Requirements Specification | Version 1.0 | 16 December 2026

## 1. Purpose and scope

Build a simple, offline-first, standalone raster image editor with a feature set inspired by early Paint.NET. The application targets everyday pixel-level drawing and image manipulation, not professional photo retouching. Primary target: macOS (Apple Silicon and Intel). Windows and desktop Linux are required secondary platforms for version 1.

## 2. Technology decision

Recommended: C# on .NET 10 (LTS) with Avalonia UI for a cross-platform desktop interface, a dedicated RGBA pixel-buffer editing core, and cross-platform PNG/JPEG codecs. Use MVVM for UI state and a command-based undo/redo architecture. Avoid binding image processing directly to UI controls.

Alternative: TypeScript + Electron with HTML Canvas or a pixel-buffer engine. Electron supports macOS, Windows and Linux, but bundles Chromium and Node.js. Prefer Avalonia for a .NET-based raster editor with macOS as the primary target.

Dependency note: ImageSharp is an optional image-processing library, but its current licensing requirements must be evaluated before adoption. The MVP should not require it.

## 3. Functional requirements

**FR-01  Document lifecycle. **Create blank image with configurable width, height and transparent or solid background; open one document at a time; display dirty state; confirm before discarding unsaved changes.

**FR-02  Viewport. **Display canvas with checkerboard transparency, zoom in/out, fit-to-window, pan and pixel-coordinate mapping; cursor coordinates and zoom shown in status bar.

**FR-03  Pen. **Draw hard-edged, continuous strokes in foreground colour; configurable integer width 1–100 px; mouse-down to mouse-up is one undoable operation.

**FR-04  Brush. **Draw continuous circular brush strokes with adjustable size and opacity; interpolate between pointer samples to avoid gaps.

**FR-05  Fill. **Flood-fill contiguous pixels on active layer using adjustable colour tolerance; respect active selection mask and layer alpha.

**FR-06  Rectangle selection. **Create rectangular selection by dragging; show animated outline; support replace, add and subtract modes; deselect.

**FR-07  Magic wand. **Select connected pixels similar in RGBA colour to clicked pixel on active layer; configurable tolerance; support replace/add/subtract and selection mask.

**FR-08  Selection movement. **Move selection boundary/mask without changing image pixels; drag with pointer; keyboard arrow nudging; undoable.

**FR-09  Selected pixel transform. **Move and resize selected pixel content on active layer via draggable handles; nearest-neighbour resampling by default; confirm/cancel transform; preserve transparency; commit as one undo step.

**FR-10  Layers. **Create, rename, reorder, duplicate, delete and select raster layers; toggle visibility; adjust opacity; composite top-to-bottom using normal alpha blending.

**FR-11  Clipboard. **Copy selected pixels to system clipboard as bitmap; paste bitmap into a new layer or floating selection; cut clears selected pixels on active layer; no selection means whole active layer for copy.

**FR-12  File formats. **Open PNG and JPEG as single flattened layer; export composite as PNG (alpha preserved) or JPEG (flatten onto configurable background); prompt about flattening and JPEG transparency loss.

**FR-13  Native project format. **Save/load an editable layered project file (proposed .s2d) containing canvas dimensions, ordered layer metadata and lossless layer pixel data; ensure versioned format and integrity checks.

**FR-14  History. **Undo/redo at least 20 editing operations within configurable memory budget; clear redo after a new edit; preserve consistent layer and selection states.

**FR-15  Basic controls. **Foreground/background colour picker, active tool indicator, tool settings, keyboard shortcuts, menus and visible layer panel.

## 4. Interaction and behaviour rules

- Only the active unlocked layer receives paint, fill, cut and pixel transformations. Hidden layers remain in the document but do not render.

- Selection is a canvas-sized 8-bit mask. All editing operations are clipped by that mask; no selection means unrestricted editing.

- When moving selected pixels, remove the source pixels from the active layer only when a pixel move begins; retain original pixels until commit so cancel restores them exactly.

- Floating pasted or transformed pixels remain uncommitted until Enter, clicking outside, or switching tools; Escape cancels.

- Resizing selection content changes pixels, not the document dimensions. Moving the selection outline changes only the mask.

- PNG/JPEG are interchange formats, not layered working formats. Saving an editable project must not silently flatten it.

## 5. User interface

Single-window layout: menu and quick-access toolbar at top; vertical tool palette at left; central scrollable canvas; layer list and tool properties at right; status bar at bottom. Use native platform file dialogs. Keyboard shortcuts: Ctrl+N/O/S/Shift+S, Ctrl+Z/Y, Ctrl+C/X/V, Ctrl+A, Ctrl+D, Delete, Enter and Escape. Support mouse wheel zoom with Ctrl and space-drag pan.

## 6. Architecture and data model

- Presentation: Avalonia views and view models, command bindings, pointer/keyboard interaction and non-destructive overlays for selection and transform handles.

- Document model: Canvas(width,height), ordered Layer(id,name,visible,opacity,RGBA buffer), SelectionMask, active layer id and dirty flag.

- Raster engine: pure C# operations for strokes, fill, magic wand, alpha compositing, selection clipping and transforms. No UI-framework dependencies in core.

- Command/history service: reversible operations with changed-region snapshots or bounded state deltas; transaction boundary per stroke/transform.

- Persistence service: PNG/JPEG decode/encode, native project serialisation, clipboard adapter and atomic file replacement on save.

- Rendering: composite visible layers to a cached bitmap; invalidate only changed regions where practical; keep selection handles in a separate UI overlay.

## 7. Non-functional requirements

- NFR-01 Platform: installable macOS universal or separate arm64/x64 .app packaged in a signed, notarised .dmg; Windows x64 installer and Linux desktop package; no server, account, browser or network connection required.

- NFR-02 Performance targets: interactive brush preview at 30 fps on a 1920×1080 document with five layers on reference hardware; typical edits complete within 200 ms except large fills/exports.

- NFR-03 Capacity: support at least 4096×4096 pixels and ten layers subject to available RAM; enforce safe image-size and memory limits with clear errors.

- NFR-04 Reliability: do not corrupt existing files if save fails; use temporary file then atomic replacement where supported; warn on unsaved changes.

- NFR-05 Usability: tool cursors, clear selected-layer indication, keyboard access to primary commands and sensible disabled states.

- NFR-06 Security: validate file dimensions, lengths, archive paths and metadata before allocating; never execute embedded file content.

- NFR-07 Testing: unit tests for masks, flood fill, blending, transforms and project round-trips; integration tests for codecs, clipboard and history.

## 8. Acceptance criteria

- AC-01 Draw overlapping pen and brush strokes, undo and redo them; no gaps appear on fast pointer movement.

- AC-02 Fill a bounded region without leaking through differently coloured boundaries at tolerance zero.

- AC-03 Select an irregular connected region using magic wand; paint affects selected pixels only.

- AC-04 Move a rectangle selection outline independently of underlying image pixels.

- AC-05 Move and resize selected pixels, then commit, cancel, undo and redo with expected results.

- AC-06 Add three layers, reorder them, hide one and change opacity; composite result updates correctly.

- AC-07 Copy selected pixels, paste into another layer and retain transparency where clipboard format supports it.

- AC-08 Save and reopen an editable project; layer order, names, visibility, opacity and pixels are unchanged.

- AC-09 Export PNG with alpha preserved; export JPEG with a visible flattening warning; reopen both successfully.

- AC-10 Install and run the application offline on a clean supported macOS, Windows and Linux systems without a separately installed development SDK.

## 9. Delivery plan

**Phase 1: Foundation: **Application shell, document model, canvas renderer, PNG/JPEG open and export, pen and brush.

**Phase 2: Editing: **Flood fill, rectangular and magic wand selection, selection masks and undo/redo.

**Phase 3: Layers and transforms: **Layer operations, selection movement, floating pixels, resize handles and clipboard.

**Phase 4: Productisation: **Layered project format, shortcuts, error handling, performance optimisation, packaging and regression tests.

## 10. Explicit exclusions for v1

No vector objects, text tool, filters/effects, colour-management workflow, blend modes beyond Normal, non-rectangular manual lasso, plugins, animation, cloud sync, multi-document tabs or macOS/Linux release.

## 11. Open decisions

Confirm minimum supported macOS version and Linux distributions; whether the layered native project format is mandatory in v1 (strongly recommended); and whether image resizing should offer bilinear interpolation in addition to nearest-neighbour.

## 12. Technical references

Avalonia documentation: https://docs.avaloniaui.net/

Avalonia cross-platform architecture: https://docs.avaloniaui.net/docs/fundamentals/cross-platform-architecture/

Electron introduction: https://www.electronjs.org/docs/latest

ImageSharp documentation and licence: https://docs.sixlabors.com/articles/imagesharp/index.html

## 13. Cross-platform acceptance and deployment

- Build and test on macOS Apple Silicon and Intel, Windows x64 and a supported desktop Linux distribution.

- macOS is the reference platform for interaction design, shortcuts, file dialogs, Retina scaling and trackpad input. Use Command shortcuts on macOS and Control on Windows/Linux.

- Publish self-contained builds without requiring users to install the .NET SDK; sign and notarise macOS distribution before public release.

- Validate clipboard bitmap interoperability, PNG/JPEG codec behaviour, file paths, colour profiles and high-DPI display rendering on each platform.

- Automated CI shall build all targets; smoke tests shall open, edit, save and reopen images on each operating system.
