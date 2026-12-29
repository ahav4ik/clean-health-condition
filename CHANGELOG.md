# Changelog

## 2.0.0

- Ported the client plugin to SPT 5.0.1, EFT 48982 and IL2CPP.
- Integrated Clean Health Condition Extras 1.1.0 into the main DLL and F12 menu.
- Added migration of missing values from the legacy Extras configuration.
- Adapted the silhouette to the shared battlescreen sprite atlas and the current injury color event.
- Kept the base GUID, five presets, healthy fill controls, shadow controls and the original injury tint.

Remove the old Codex.HealthRefinements.dll when upgrading. Standalone Extras is only for the previous 1.10.0 release.

## 1.10.0

Initial Forge release of the existing health silhouette plugin.

- Five silhouette presets, including the stock appearance and Clean.
- Adjustable healthy fill and independent screen-left arm fill.
- Separate shadow opacity and spread.
- Higher-resolution silhouette layers with original damage colors.
- Settings apply during the current raid.

Targets SPT 4.1.6 / game build 40743. Other versions and Fika have not been verified.
