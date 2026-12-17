# PainT

A simple, offline, standalone 2D raster image editor inspired by early Paint.NET. Written in C# on .NET 10 with
[Avalonia](https://avaloniaui.net/). macOS is the primary platform; Windows x64 and desktop Linux x64 are supported too.
The full specification is in [`PLAN.md`](PLAN.md).

## Features

- New 1024×1024 documents with transparent or solid backgrounds, checkerboard canvas, zoom (Ctrl/Cmd + wheel, fit to window) and space-drag pan
- Pen (1–100 px, hard edged), Brush (size and opacity, interpolated so fast strokes leave no gaps), and a foreground-to-background linear Gradient tool; Brush tips include Round, Pencil (16×32), Chalk (16×32) and Cell (164×164)
- Flood fill with tolerance, rectangle selection and magic wand (replace / add / subtract), plus invert selection; pixel edits respect the active selection
- Fill a selection with the foreground or background colour
- Move the selection outline (arrow keys nudge), move and resize selected pixels with handles (nearest neighbour)
- Layers: add, rename, reorder, duplicate, delete, hide, opacity, Normal/Multiply/Divide/Add/Subtract/Xor blend modes, merge down and flatten image
- Resize the full image with nearest-neighbour, bilinear or bicubic interpolation, or resize the canvas while keeping existing pixels anchored at the top-left
- Selection-aware Filters menu: Invert Colors, Black and White, Brighten, Darken, Gaussian Blur and Median Blur. Filters affect the editable active layer; parameterized filters have adjustable settings.
- Clipboard: copy, cut, paste as floating selection or as a new layer (alpha preserved where the OS allows)
- Undo / redo with a configurable memory budget (at least 20 steps)
- Open PNG, JPEG and layered `.s2d` projects; export PNG (alpha kept) and JPEG (flatten warning, background colour)
- Atomic saves: a failed save never damages the existing file

## Keyboard shortcuts

Cmd on macOS, Ctrl on Windows and Linux.

| Action | Shortcut |
| --- | --- |
| New / Open / Save / Save As | N / O / S / Shift+S |
| Undo / Redo | Z / Y (Shift+Z on macOS) |
| Copy / Cut / Paste | C / X / V |
| Select all / Deselect | A / D |
| Invert selection | No shortcut |
| Delete selection pixels | Delete |
| Fill selection with foreground / background colour | `,` / `.` |
| Swap foreground and background colours | `/` |
| Apply / cancel floating pixels | Enter / Escape |
| Tools | P pen, B brush, G gradient, F fill, S select, W wand, M move selection, T transform |

## The `.s2d` project format

A ZIP archive containing `manifest.json` (format id, version, canvas size, ordered layers with name, visibility,
opacity, blend mode and SHA-256) and one raw straight-alpha RGBA file per layer under `layers/`. Opening validates
dimensions, memory use, archive paths and hashes before allocating pixel data. Saving never flattens the project.

## Build and test

Requires the .NET 10 SDK (see `global.json`).

```
dotnet build PainT.sln
dotnet test PainT.sln
dotnet run --project src/PainT.App
```

Layout: `src/PainT.Core` (document model, raster engine, history, persistence; no UI dependency),
`src/PainT.App` (Avalonia views, view models, tools), `tests/` (xUnit, Avalonia.Headless).

## Packaging

Self-contained builds that need no installed .NET:

- macOS: `packaging/macos/build-dmg.sh [osx-arm64|osx-x64] [version]` creates `PainT.app` and a `.dmg`.
  Set `MACOS_SIGN_IDENTITY` to sign and `NOTARY_PROFILE` to notarise (credentials stay outside the repo).
- Windows: `packaging/windows/build-installer.ps1` publishes win-x64 and builds an Inno Setup installer
  (or a zip when Inno Setup is missing).
- Linux: `packaging/linux/build-package.sh` creates a tarball with a user-level installer and desktop entry.

CI (`.github/workflows/ci.yml`) builds, tests and packages on macOS arm64/x64, Windows and Linux.

## Assumptions

Minimum macOS 12 (Monterey); Linux x64 on current Ubuntu LTS and Fedora. Image resizing offers nearest-neighbour, bilinear and bicubic interpolation; transform-tool resizing uses nearest-neighbour.
Clipboard transparency depends on the operating system; where it is unsupported the image is pasted opaque.
Installer checks on clean machines and Retina/trackpad behaviour need manual verification.

## License

See [`LICENSE`](LICENSE).
