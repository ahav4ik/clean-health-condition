# Clean Health Condition 2.0.0

Customize the health silhouette during a raid in SPT 5.0.1 (client 48982).
Clean Health Condition Extras is now built in. All 15 options live under **F12 → Clean Health Condition**.

## Installation and upgrade

1. Close the game.
2. If you used the standalone Extras addon, remove `BepInEx/plugins/Codex.HealthRefinements.dll`. Keep its configuration file if you want to import your settings.
3. Extract `CleanHealthCondition-2.0.0.zip` into the SPT directory containing `EscapeFromTarkov.exe`. Replace the previous `BepInEx/plugins/Codex.CleanHealthCondition.dll`.
4. Check for duplicate copies of the two old plugins in subfolders. Only one copy of `Codex.CleanHealthCondition.dll` should remain.
5. Start a raid and open **F12 → Clean Health Condition**.

The main settings file is `BepInEx/config/local.codex.spt.cleanhealthcondition.cfg`. If present alongside it, `local.codex.spt.healthrefinements.cfg` supplies missing Extras values. Existing values in the main file win. The old file is left untouched.

## Settings

| Setting | Default | Effect |
| --- | --- | --- |
| Enabled | On | Switch the whole appearance on or off. |
| Reference | Clean | StockEFT, Photo1, Photo2, Photo3 or Clean. |
| Fill Opacity | 100 | Healthy fill from 0 to 100%. |
| Left Arm Fill | 80 | Screen-left arm fill as a percentage of Fill Opacity. |
| Shadow Opacity | 0 | Set above 0 to see shadows. |
| Shadow Spread | 100 | Shadow extent from 25 to 200%. |
| Round Left Shoulder | On | Smooth the screen-left shoulder. |
| Smooth Right Arm | On | Soften the seam on the screen-right arm. |
| Even Shadow | On | Use the smoother shadow profile. |
| Damage Edges | Original | Strict separates limb tint regions. |
| Glow Brightness | 48 | Outline light from 0 to 100%. |
| Color Palette | Original | Select Custom to activate the RGB controls. |
| Contour Color | 0.82, 0.91, 1.00 | Outline and glow. |
| Fill Color | 0.66, 0.82, 0.91 | Interior color. |
| Shadow Color | 0, 0, 0 | Shadow tint. |

StockEFT is a preset that still accepts adjustments. Turn off Enabled to restore the unmodified game sprites. Injury tint remains under game control.

## Compatibility and removal

Client-side IL2CPP plugin for SPT 5.0.1. Fika compatibility is unverified. For SPT 4.1.6, use the legacy 1.10.0 release with optional Extras 1.1.0.

To uninstall, close the game and remove `BepInEx/plugins/Codex.CleanHealthCondition.dll`. The documentation folder and configuration can be kept or removed.

## Building and testing

Use the .NET 10 SDK and an SPT 5.0.1 installation with generated interop assemblies. Run these commands from the source directory in PowerShell.

```powershell
.\build.ps1 -GamePath 'C:\path\to\SPT'
.\package.ps1
dotnet build tests/Managed.csproj -c Release "-p:GameDir=C:\path\to\SPT"
dotnet tests/bin/Release/net10.0/Managed.dll
```

The package is created under `artifacts/release`. The test program uses BepInEx.Core with simulated Unity objects and patch dispatch. It checks UI behavior outside the game. Verify actual hooks and rendering in a raid before release.

## Credits

Created by ahav4ik with OpenAI Codex assistance. Original code is MIT licensed. See ASSETS.md for third-party artwork attribution.
