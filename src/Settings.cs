using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace Codex.Spt.CleanHealthCondition
{
    public sealed partial class Plugin
    {
        private static Artwork artwork;
        private static bool roundShoulder;
        private static bool evenShadow;
        private static bool smoothRightArm;
        private static bool strictDamage;
        private static bool customPalette;
        private static int glowBrightness;
        private static Color contourColor, fillColor, shadowColor;
        private ConfigEntry<bool> shoulderOption;
        private ConfigEntry<bool> shadowOption;
        private ConfigEntry<bool> rightArmOption;
        private ConfigEntry<DamageEdges> damageOption;
        private ConfigEntry<Palette> paletteOption;
        private ConfigEntry<int> glowOption;
        private ConfigEntry<Color> contourColorOption, fillColorOption, shadowColorOption;

        private enum DamageEdges { Original, Strict }
        private enum Palette { Original, Custom }

        private void Configure()
        {
            var existing = ReadSettings(Config.ConfigFilePath);
            var old = ReadSettings(Path.Combine(Path.GetDirectoryName(Config.ConfigFilePath),
                "local.codex.spt.healthrefinements.cfg"));
            bool autoSave = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            try { BindSettings(existing, old); }
            finally { Config.SaveOnConfigSet = autoSave; }
            if (autoSave) Config.Save();
        }

        private Dictionary<(string, string), string> ReadSettings(string file)
        {
            var values = new Dictionary<(string, string), string>();
            try
            {
                if (!File.Exists(file)) return values;
                string section = "";
                foreach (string raw in File.ReadLines(file))
                {
                    string line = raw.Trim();
                    int i = line.IndexOf('=');
                    if (line.StartsWith('[') && line.EndsWith(']')) section = line[1..^1].Trim();
                    else if (line.Length > 0 && line[0] != '#' && i > 0)
                        values[(section, line[..i].Trim())] = line[(i + 1)..].Trim();
                }
            }
            catch (Exception error) { Log.LogWarning("Could not read existing settings. " + error.Message); }
            return values;
        }

        private void BindSettings(Dictionary<(string, string), string> existing, Dictionary<(string, string), string> old)
        {
            enabledOption = Config.Bind("Health Condition", "Enabled", true,
                "Use the selected reference silhouette in the raid HUD. Toggle at any time.");
            contourOption = Config.Bind("Health Condition", "Reference", Contour.Clean,
                "StockEFT is the original. Photo1, Photo2, Photo3 and Clean use the original outline and their own fill.");
            fillOption = Config.Bind("Health Condition", "Fill Opacity", 100,
                new ConfigDescription("100% matches the stock fill transparency. The outline and injury colors stay visible at lower values.",
                    new AcceptableValueRange<int>(0, 100)));
            leftArmFillOption = Config.Bind("Health Condition", "Left Arm Fill", 80,
                new ConfigDescription("Fill inside the arm on the left side of the screen, as a percentage of Fill Opacity. Changes live.",
                    new AcceptableValueRange<int>(0, 100)));
            shadowOpacityOption = Config.Bind("Health Condition", "Shadow Opacity", 0,
                new ConfigDescription("Strength of the separate soft shadow. 0% leaves the area outside the outline transparent.",
                    new AcceptableValueRange<int>(0, 100)));
            shadowSpreadOption = Config.Bind("Health Condition", "Shadow Spread", 100,
                new ConfigDescription("How far the shadow extends outward. 100% is the stock reach.",
                    new AcceptableValueRange<int>(25, 200)));

            shoulderOption = Config.Bind("Refinements", "Round Left Shoulder", true,
                "Round the shoulder on the left of the screen and smooth its interior. Changes live.");
            shadowOption = Config.Bind("Refinements", "Even Shadow", true,
                "Use a smooth, even shadow around the silhouette. Uses the original Shadow Opacity and Shadow Spread controls. Changes live.");
            rightArmOption = Config.Bind("Refinements", "Smooth Right Arm", true,
                "Soften the seam between the chest and the arm on the right of the screen.");
            damageOption = Config.Bind("Refinements", "Damage Edges", DamageEdges.Original,
                "Original keeps the existing blend. Strict reserves a separate color region for every limb.");
            glowOption = Config.Bind("Lighting and Colors", "Glow Brightness", 48,
                new ConfigDescription("Brightness of the soft light around the outline. 0% turns the glow off.", new AcceptableValueRange<int>(0, 100)));
            paletteOption = Config.Bind("Lighting and Colors", "Color Palette", Palette.Original,
                "Original uses the selected reference colors. Custom uses the three color settings below.");
            contourColorOption = Config.Bind("Lighting and Colors", "Contour Color", new Color(.82f, .91f, 1f, 1f),
                "RGB tint for the outline and its glow in the Custom palette.");
            fillColorOption = Config.Bind("Lighting and Colors", "Fill Color", new Color(.66f, .82f, .91f, 1f),
                "RGB tint for the fill in the Custom palette. Fill Opacity still controls its transparency.");
            shadowColorOption = Config.Bind("Lighting and Colors", "Shadow Color", new Color(0, 0, 0, 1f),
                "RGB color of the shadow in the Custom palette. Shadow Opacity and Shadow Spread still control it.");
            int imported = 0;
            foreach (ConfigEntryBase entry in new ConfigEntryBase[] { shoulderOption, shadowOption, rightArmOption,
                damageOption, glowOption, paletteOption, contourColorOption, fillColorOption, shadowColorOption })
            {
                var key = (entry.Definition.Section, entry.Definition.Key);
                if (existing.ContainsKey(key) || !old.TryGetValue(key, out var value)) continue;
                try { entry.SetSerializedValue(value); imported++; }
                catch (Exception ex) { Log.LogWarning("Skipped " + key + ". " + ex.Message); }
            }
            if (imported > 0) Log.LogInfo($"Read {imported} legacy Extras entries. Original file left in place.");
        }

        private void ReadOptions()
        {
            roundShoulder = shoulderOption.Value;
            evenShadow = shadowOption.Value;
            smoothRightArm = rightArmOption.Value;
            strictDamage = damageOption.Value == DamageEdges.Strict;
            customPalette = paletteOption.Value == Palette.Custom;
            glowBrightness = glowOption.Value;
            contourColor = contourColorOption.Value;
            fillColor = fillColorOption.Value;
            shadowColor = shadowColorOption.Value;
            styleRevision++;
        }

        private static bool HasRefinements => roundShoulder || smoothRightArm || strictDamage ||
            evenShadow || customPalette || glowBrightness > 0;

        private static byte[] ReadFootprint()
        {
            int size = ShoulderShape.Width * ShoulderShape.Height;
            using (var resource = typeof(Plugin).Assembly.GetManifestResourceStream("HealthRefinements.Footprint"))
            {
                if (resource == null || resource.Length != size) throw new InvalidDataException("Missing base silhouette footprint.");
                using (var reader = new BinaryReader(resource)) return reader.ReadBytes(size);
            }
        }

        private sealed class Artwork
        {
            internal readonly ShoulderShape Shoulder;
            internal readonly LimbGeometry Limbs;
            private readonly byte[] footprint;
            private EvenShadow baseShadow, roundedShadow;

            internal Artwork(byte[] footprint)
            {
                this.footprint = footprint;
                Shoulder = new ShoulderShape(footprint);
                Limbs = new LimbGeometry(footprint, Shoulder);
            }

            internal EvenShadow GetShadow(bool rounded)
            {
                if (rounded)
                {
                    if (roundedShadow == null) roundedShadow = new EvenShadow(Shoulder.RoundedFootprint());
                    return roundedShadow;
                }

                if (baseShadow == null) baseShadow = new EvenShadow(footprint);
                return baseShadow;
            }

            internal Color32[] StyleNative(Color32[] source, int part, bool left, bool right, bool strict)
            {
                Color32[] result = source;
                if (left && part == LimbGeometry.ScreenLeft)
                {
                    result = new Color32[source.Length];
                    Shoulder.ApplyNativeArm(source, result);
                }
                if (right && part == LimbGeometry.ScreenRight) Limbs.ApplyRightTintShape(result);
                if (strict) Limbs.For(left, right).ClipNative(part, result);
                return result;
            }

        }
    }
}
