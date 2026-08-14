# Facial Expressions Mod

Facial Expressions Mod is a MelonLoader mod for **A Township Tale** that adds an in-game editor for facial bones and blendshapes.

## Features

- In-game IMGUI editor.
- Runtime scan for facial bones and blendshapes and stuff.
- Sliders for bone rotation, bone movement, and blendshape weights.
- Manual hold-blink and basic auto-blink controls.
- Named expression presets.
- Save, load, refresh, and delete expressions in-game.

## Install

1. Install MelonLoader for A Township Tale.
2. Download `FacialExpressionsMod.dll` from a GitHub release.
3. Put the DLL in:

```text
A Township Tale\Mods\FacialExpressionsMod.dll
```

For your local install, that is currently:

```text
C:\Games\Alta\A Township Tale\Mods\FacialExpressionsMod.dll
```

## Usage

- Press `F8` to show or hide the face editor.
- Press `F5` while the editor is open to rescan.
- Move sliders to edit matching face targets.
- Type a name and click `Save` to save the current expression.
- Click `Load` beside a saved expression to apply it.

Saved expressions are stored here:

```text
A Township Tale\UserData\FacialExpressionsMod\Expressions
```

## Build

Run the helper script:

```powershell
.\BuildDll.ps1 -GameDir "C:\Games\Alta\A Township Tale" -ModsPath "C:\Games\Alta\A Township Tale\Mods"
```

If your install is somewhere else:

```powershell
.\BuildDll.ps1 -GameDir "C:\Path\To\A Township Tale" -ModsPath "C:\Path\To\A Township Tale\Mods"
```

The built DLL is produced at:

```text
src\FacialExpressionsMod\bin\Release\net472\FacialExpressionsMod.dll
```

To create a GitHub release zip:

```powershell
.\CreateReleaseZip.ps1 -GameDir "C:\Games\Alta\A Township Tale"
```

The zip is created in `release\FacialExpressionsMod-v0.1.0.zip`.

## Project Files

- `src\FacialExpressionsMod\FacialExpressionsMod.cs` - mod source code.
- `src\FacialExpressionsMod\FacialExpressionsMod.csproj` - C# project file.
- `BuildDll.ps1` - local build/copy helper.
- `CreateReleaseZip.ps1` - release zip helper.
- `LICENSE` - MIT license.

## Status

This is experimental. The current scanner uses Unity object names to find likely face targets, so some unrelated bones may appear and exact behavior can vary by avatar/game state.
