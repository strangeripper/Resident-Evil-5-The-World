# Resident Evil 5 The World

A map and encounter editor for **Resident Evil 5 PC** (Steam / Gold Edition). Open a Mercenaries or story map in 3D, place and move enemies, items and props, change waves, bosses, health, fog and light, then build and install the result with one click. Players download it from Nexus Mods; this repository holds the full source code.

Unofficial fan tool. Not affiliated with or endorsed by Capcom. No game files are included: the editor reads models, textures and pictures from your own installed copy at run time.

## Build it yourself

Requirements: Windows 10/11 x64, the [.NET 10 SDK](https://dotnet.microsoft.com/download), Git.

```powershell
git clone <this repository>
cd <repository folder>
dotnet build RE5StageEditor.slnx -c Release
dotnet test tests/RE5Editor.Tests
```

Run the editor: `src\RE5Editor.App\bin\Release\net10.0-windows\RE5TheWorld.exe`.

### Build the player download (the zip on Nexus)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-release.ps1
```

This runs `dotnet publish` (self-contained, single file, win-x64) and zips `RE5TheWorld.exe` with `release\README.txt`, `LICENSE` and `release\THIRD-PARTY-NOTICES.txt` into `out\release\Resident Evil 5 The World <version>.zip`. The version comes from `Directory.Build.props`.

## Layout

| Folder | What it is |
|---|---|
| `src/RE5Editor.Core` | File formats (ARC, XFS, MOD156, textures), the map model, undo/redo commands, checks and mod building. No UI. |
| `src/RE5Editor.App` | The WinForms editor (`RE5TheWorld.exe`) with the OpenGL 3D view (OpenTK). |
| `src/RE5Editor.Cli` | Command-line diagnostics used during research and testing. |
| `tests/RE5Editor.Tests` | xUnit tests on synthetic data. Tests that need the game read your install if found (`RE5_GAME_DIR` overrides) and pass otherwise. |
| `release/` | The player README and third-party notices that go into the zip. |
| `docs/` | Research notes, file formats, in-game test log and progress. |

## How it treats your game

- The game folder is only read while you edit. Builds go to `Documents\Resident Evil 5 The World\Builds`.
- *Install into Game* asks first, backs up every original file it replaces, and *Restore Original Game* puts them back.
- It does not use or ship ARCTool; ARC archives are handled by its own code.

## Licence

MIT (see `LICENSE`). Third-party components: `release/THIRD-PARTY-NOTICES.txt`. Resident Evil is a trademark of Capcom.
