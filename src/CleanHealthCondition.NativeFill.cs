using System;
using System.IO;
using UnityEngine;

namespace Codex.Spt.CleanHealthCondition
{
    public sealed partial class Plugin
    {
        private sealed class NativeBodyFill
        {
            internal const int Scale = ReferenceArt.Scale;
            private readonly Sprite source;
            private readonly byte[] original;
            private readonly Color32[] pixels;
            private readonly int part;
            private readonly Variant full = new(), adjusted = new();
            private sealed class Variant
            {
                internal Sprite Sprite;
                internal int Fill, Geometry;
            }

            internal NativeBodyFill(Sprite source, int index)
            {
                this.source = source;
                part = index - 1;
                original = ReadResource(index);
                pixels = new Color32[LimbGeometry.PixelCount(part)];
            }

            internal Sprite AtOpacity(int selected)
            {
                var variant = selected == 100 ? full : adjusted;
                int geometry = (roundShoulder ? 1 : 0) | (smoothRightArm ? 2 : 0) | (strictDamage ? 4 : 0);
                if (variant.Sprite != null && variant.Fill == selected && variant.Geometry == geometry)
                    return variant.Sprite;
                ApplyToPixels(original, pixels, selected);
                var styled = artwork.StyleNative(pixels, part, roundShoulder, smoothRightArm, strictDamage);
                if (variant.Sprite == null)
                    variant.Sprite = CreateVariant(source, styled, Scale);
                else
                {
                    Texture2D texture = variant.Sprite.texture;
                    texture.SetPixels32(styled, 0);
                    texture.Apply(false, false);
                }
                variant.Fill = selected;
                variant.Geometry = geometry;
                return variant.Sprite;
            }

            internal void Destroy()
            {
                if (adjusted.Sprite != null) DestroyVariant(adjusted.Sprite);
                if (full.Sprite != null) DestroyVariant(full.Sprite);
            }

            internal static byte[] ReadResource(int index)
            {
                int length = 5 * Widths[index] * Heights[index] * Scale * Scale;
                using (var stream = typeof(Plugin).Assembly.GetManifestResourceStream("CleanHealth.NativeFill." + SpriteNames[index]))
                {
                    if (stream == null || stream.Length != length)
                        throw new InvalidDataException("Unexpected native fill asset for " + SpriteNames[index]);
                    using (var reader = new BinaryReader(stream)) return reader.ReadBytes(length);
                }
            }

            internal static void ApplyToPixels(byte[] original, Color32[] pixels, int opacity)
            {
                int count = pixels.Length;
                if (original.Length != count * 5) throw new ArgumentException("Unexpected native body fill size.");
                int weightOffset = count * 4;
                for (int index = 0; index < count; index++)
                {
                    int offset = index * 4;
                    int amount = 25500 - (100 - opacity) * original[weightOffset + index];
                    byte alpha = (byte)((original[offset + 3] * amount + 12750) / 25500);
                    pixels[index] = Pixels.Rgba(original[offset], original[offset + 1], original[offset + 2], alpha);
                }
            }
        }
    }
}
