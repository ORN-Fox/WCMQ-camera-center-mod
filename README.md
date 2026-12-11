# Winx Camera Center

Winx Camera Center is a BepInEx plugin for the IL2CPP PC version of *Winx Club: Moonlight Quest*. It adjusts the gameplay camera horizontally to place the player nearer the selected screen position.

### Preview

![Before camera per default](./camera-per-default.png)
![After camera centered](./camera-centered.png)

## Part 1: Install and use the mod

### Requirements

- *Winx Club: Moonlight Quest* for PC.
- BepInEx 6 IL2CPP installed in the game folder. The mod has been tested with BepInEx `6.0.0-be.793` and Unity `6000.3.18f1`.
- WinxSwap is **not a plugin dependency**. The default target name, `[Swapper]`, has been tested with WinxSwap installed; without WinxSwap, centering works only if the game still exposes an active player transform with that name. If it does not, set `TargetTransformName` to the actual player transform name.

### Install

1. Close the game.
2. Copy `CameraCenter.dll` to `<GameDir>\BepInEx\plugins\CameraCenter\CameraCenter.dll`. Create the `CameraCenter` folder if it does not exist.
3. Start the game. BepInEx creates the mod configuration on first launch.

`<GameDir>` means the game root folder containing `WCMQ.exe` and the `BepInEx` folder. Do not copy the plugin DLL to the game root or to `BepInEx\core`.

To upgrade an earlier test build, close the game and remove its old `CameraCenter.dll` from `BepInEx\plugins\CameraCenter` before installing `CameraCenter.dll`. Do not leave both plugin DLLs in the plugins folder.

### Configure

The configuration file is:

```text
<GameDir>\BepInEx\config\winx.camera-center.cfg
```

Edit its `[Centering]` section while the game is closed:

| Setting | Default | Description |
| --- | --- | --- |
| `Enabled` | `true` | Enable or disable centering. |
| `CameraObjectName` | empty | Exact gameplay camera name. Empty uses `Camera.main`. |
| `TargetTransformName` | `[Swapper]` | Exact name of the active player transform. `[Swapper]` is the tested default; without WinxSwap, use the name exposed by the game. |
| `TargetScreenX` | `0.5` | Horizontal position in the camera viewport: `0` is left, `0.5` is center, and `1` is right. |
| `TargetHeightOffset` | `1` | World-space height above the player transform used for centering. |
| `MaxShiftPerRender` | `2` | Maximum camera movement in world units per render. |
| `Smoothing` | `0` | Correction response speed. `0` applies the correction immediately. |

If the character is slightly off-center, adjust `TargetScreenX`. The mod logs a warning if it cannot find the configured gameplay camera or player target.

### Uninstall

Close the game and remove:

```text
<GameDir>\BepInEx\plugins\CameraCenter\CameraCenter.dll
```

You can also remove `winx.camera-center.cfg` from `BepInEx\config` to delete the mod settings. The mod does not modify game files or save data.

## Part 2: Develop and build from source

### Build requirements

- Windows and the **.NET 6 SDK**. The .NET runtime alone is not sufficient. Run `dotnet --list-sdks` in PowerShell and check that it lists a `6.0.xxx` SDK.
- A BepInEx 6 IL2CPP-patched game folder to provide the BepInEx libraries and generated Unity/IL2CPP interop assemblies.

The project targets `net6.0`. It builds the plugin DLL; it does not rebuild the game.

### Prepare the game reference

1. Install BepInEx 6 IL2CPP in the game folder you will build against.
2. Start the patched game once, wait for it to finish loading, then close it. BepInEx generates the Unity/IL2CPP interop assemblies needed by the compiler under `<GameDir>\BepInEx\interop`.
3. Confirm that these files exist:

   ```text
   <GameDir>\BepInEx\core\BepInEx.Core.dll
   <GameDir>\BepInEx\core\BepInEx.Unity.IL2CPP.dll
   <GameDir>\BepInEx\core\Il2CppInterop.Runtime.dll
   <GameDir>\BepInEx\interop\Il2Cppmscorlib.dll
   <GameDir>\BepInEx\interop\UnityEngine.CoreModule.dll
   ```

### Compile and test

Open PowerShell in the folder containing `CameraCenter.csproj`, set `$GameDir` to the **game root** (the folder containing `WCMQ.exe`), then build:

```powershell
$GameDir = "C:\Path\To\Winx Club Moonlight Quest"
dotnet --list-sdks
dotnet build .\CameraCenter.csproj -c Release "-p:GameDir=$GameDir"
```

Replace the example path with the folder containing the BepInEx installation and generated interop assemblies. Do not point `GameDir` at `BepInEx`, `BepInEx\plugins`, or the project folder. If BepInEx core assemblies and interop assemblies are stored separately, the project also accepts `BepInExPackDir` and `InteropDir` MSBuild properties.

The compiled plugin is written to:

```text
bin\Release\net6.0\CameraCenter.dll
```

To test the build, close the game and copy this DLL to `<GameDir>\BepInEx\plugins\CameraCenter\CameraCenter.dll`, replacing the previous build. Then launch the game and check `<GameDir>\BepInEx\LogOutput.log` for the `Winx Camera Center` load message.

### License

The plugin source code is available under the MIT License. See [LICENSE](./LICENSE).
