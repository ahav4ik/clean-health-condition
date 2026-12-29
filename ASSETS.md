# Embedded artwork resources

`assets/resources.json` maps each embedded .NET resource name to its file. The 14 base resources match Clean Health Condition 1.10.0. The two additional mask resources match Clean Health Condition Extras 1.1.0. All 16 are embedded in the same DLL through Resources.props.

- Five `*.atlas.gz` files contain 444 × 792 foreground RGBA pairs (full fill and cleared fill), eight bytes per pixel after gzip decompression.
- Seven `battle_*.bin` files contain body-part RGBA pixels followed by one fill weight byte per pixel at three times the native width and height.
- `StockShadow.bin` stores the native 148 × 264 shadow weights.
- `LeftArmFill.bin` stores the 444 × 792 screen-left arm fill weights.
- `Footprint.bin` stores coverage weights at 444 × 792.
- `LimbMasks.gz` contains compressed masks for the seven body regions.

The files contain artwork and masks derived from the game's health HUD and supplied visual references. They are included as build inputs, so the plugin can be rebuilt without distributing game assemblies. Game artwork belongs to its respective rights holders. The MIT license for the original plugin source does not grant rights to third-party artwork.
