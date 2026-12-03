# Clean Health Condition

Customize the raid health silhouette with five appearance presets, adjustable fill, a separate screen-left arm fill control, and adjustable shadows. Settings apply during the current raid.

## Features

- Five silhouette presets: `StockEFT`, `Photo1`, `Photo2`, `Photo3`, and `Clean`.
- Fill opacity from 0% to 100%, with a separate screen-left arm fill multiplier.
- Independent shadow opacity and spread controls.
- Higher-resolution artwork with contours preserved when healthy fill is reduced.
- Original injury colors remain visible.
- Enable or disable the appearance changes from F12.

## Compatibility

Targets **SPT 4.1.6 / game build 40743**. The plugin checks the supported client assembly before applying its patches. Other versions and Fika compatibility have not been verified.

This is a client-side plugin. It does not require Clean Health Condition Extras. Extras is a separate optional addon.

## Installation

1. Close the game.
2. Download `CleanHealthCondition-1.10.0.zip` from Releases.
3. Extract the ZIP into your SPT game directory. The DLL must be at `BepInEx/plugins/Codex.CleanHealthCondition.dll`.
4. Start the game and open **F12 → Clean Health Condition**.

Do not use GitHub's automatically generated Source code ZIP as the install package.

## Settings

| Setting | Default | Effect |
| --- | --- | --- |
| Enabled | On | Apply the selected appearance in the raid HUD. |
| Reference | Clean | Choose one of the five presets. |
| Fill Opacity | 100 | Healthy interior fill; 100% retains the preset's full fill. |
| Left Arm Fill | 80 | Percentage of Fill Opacity for the arm on the left side of the screen. |
| Shadow Opacity | 0 | Separate shadow strength; 0 leaves the exterior transparent. |
| Shadow Spread | 100 | Shadow reach; range 25–200, with 100 as the stock reach. |

Configuration is saved in `BepInEx/config/local.codex.spt.cleanhealthcondition.cfg`. Existing user settings are retained when updating.

## Removal

Close the game and remove `BepInEx/plugins/Codex.CleanHealthCondition.dll`. If installed, remove the dependent Extras plugin too. The configuration file and `BepInEx/plugins/CleanHealthCondition` documentation directory may also be removed.

## Build from source

On Windows with .NET Framework 4.8 and a local SPT 4.1.6 installation:

```powershell
.\build.ps1 -GamePath 'C:\path\to\SPT'
.\package.ps1
```

The compiled DLL is written to `artifacts/bin`; the install ZIP is written to `artifacts/release`. Building does not change the game installation. Game assemblies are referenced from your own installation and are not included in this repository.

The four C# files in `src` and the embedded resources in `assets` form the current 1.10.0 build. See `ASSETS.md` for the resource layout and artwork attribution.

## Credits and license

Created by **ahav4ik** with OpenAI Codex assistance. Original plugin source is licensed under MIT. Third-party game artwork remains subject to its respective rights; see `ASSETS.md`.
