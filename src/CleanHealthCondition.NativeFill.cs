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
            private Sprite clipped;
            private Sprite adjusted;
            private int fill = 100;

            internal NativeBodyFill(Sprite source, int index)
            {
                this.source = source;
                original = ReadResource(index);
                pixels = new Color32[Widths[index] * Heights[index] * Scale * Scale];
            }

            internal Sprite AtOpacity(int selected)
            {
                if (selected == 100)
                {
                    if (clipped == null)
                    {
                        ApplyToPixels(original, pixels, 100);
                        clipped = CreateVariant(source, pixels, Scale, false);
                    }
                    return clipped;
                }
                if (selected == fill && adjusted != null) return adjusted;
                ApplyToPixels(original, pixels, selected);
                if (adjusted == null)
                    adjusted = CreateVariant(source, pixels, Scale, true);
                else
                {
                    Texture2D texture = adjusted.texture;
                    texture.SetPixels32(pixels);
                    texture.Apply(false, false);
                }
                fill = selected;
                return adjusted;
            }

            internal void Destroy()
            {
                if (adjusted != null) DestroyVariant(adjusted);
                if (clipped != null) DestroyVariant(clipped);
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
                    pixels[index] = new Color32(original[offset], original[offset + 1], original[offset + 2], alpha);
                }
            }
        }
    }
}
