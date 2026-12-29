using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Codex.Spt.CleanHealthCondition
{
    public sealed partial class Plugin
    {
        private sealed class ReferenceArt
        {
            internal const int Scale = 3;
            internal const int Width = BackgroundWidth * Scale;
            internal const int Height = BackgroundHeight * Scale;
            private const int PixelCount = Width * Height;
            private const int RecordSize = 8;

            private static readonly double[] Linear = MakeLinearTable();
            private static readonly byte[] Srgb = MakeSrgbTable();

            private readonly Color32[] full = new Color32[PixelCount];
            private readonly Color32[] clearFill = new Color32[PixelCount];
            private ShadowField shadow;

            private ReferenceArt(byte[] pixels)
            {
                for (int index = 0; index < PixelCount; index++)
                {
                    int offset = index * RecordSize;
                    full[index] = ColorAt(pixels, offset);
                    clearFill[index] = ColorAt(pixels, offset + 4);
                }
            }

            internal static ReferenceArt Load(Contour photo)
            {
                using (var resource = typeof(Plugin).Assembly.GetManifestResourceStream("CleanHealth.Reference." + photo + ".gz"))
                {
                    if (resource == null) throw new InvalidDataException("Missing health artwork for " + photo);
                    using (var stream = new GZipStream(resource, CompressionMode.Decompress))
                    {
                        var data = new byte[PixelCount * RecordSize];
                        int offset = 0;
                        while (offset < data.Length)
                        {
                            int read = stream.Read(data, offset, data.Length - offset);
                            if (read == 0) throw new EndOfStreamException("Incomplete health artwork for " + photo);
                            offset += read;
                        }
                        if (stream.ReadByte() != -1) throw new InvalidDataException("Unexpected health artwork dimensions.");
                        return new ReferenceArt(data);
                    }
                }
            }

            internal void ApplyBackground(Color32[] output, Appearance appearance)
            {
                ApplyFill(output, appearance.FillOpacity, appearance.LeftArmFill);
                if (roundShoulder) artwork.Shoulder.ApplyBackground(output);
                if (smoothRightArm) artwork.Limbs.SmoothRightBackground(output);
                byte[] field = null;
                if (appearance.ShadowOpacity > 0)
                    field = evenShadow ? artwork.GetShadow(roundShoulder).AtSpread(appearance.ShadowSpread)
                        : (shadow ??= new ShadowField(full)).AtSpread(appearance.ShadowSpread);

                if (customPalette)
                    OutlineLighting.ApplyPalette(output, artwork.Limbs.For(roundShoulder, smoothRightArm).Fill,
                        contourColor, fillColor, shadowColor, field, appearance.ShadowOpacity);
                else if (field != null) PaintShadow(output, appearance, field);

                if (glowBrightness > 0)
                    OutlineLighting.Glow(output, artwork.Limbs.For(roundShoulder, smoothRightArm).Glow,
                        customPalette ? contourColor : new Color { r = .68f, g = .68f, b = .67f, a = 1 }, glowBrightness);
            }

            private static void PaintShadow(Color32[] output, Appearance appearance, byte[] field)
            {
                for (int i = 0; i < PixelCount; i++)
                {
                    Color32 pixel = output[i];
                    int shade = (field[i] * appearance.ShadowOpacity + 50) / 100;
                    if (shade == 0 || pixel.a == 255) continue;
                    int paint = pixel.a * 255;
                    int under = (255 - pixel.a) * shade;
                    int total = paint + under;
                    double retained = paint / (double)total;
                    output[i] = Pixels.Rgba(Encode(Linear[pixel.r] * retained), Encode(Linear[pixel.g] * retained),
                        Encode(Linear[pixel.b] * retained), (byte)((total + 127) / 255));
                }
            }

            private void ApplyFill(Color32[] output, int fillPercent, int leftArmFill)
            {
                if (output.Length != PixelCount) throw new ArgumentException("Unexpected health background size.");

                if (fillPercent == 0 || (fillPercent == 100 && leftArmFill == 100))
                {
                    Array.Copy(fillPercent == 100 ? full : clearFill, output, PixelCount);
                    return;
                }

                for (int index = 0; index < PixelCount; index++)
                {
                    Color32 original = full[index];
                    Color32 empty = clearFill[index];
                    if (original.r == empty.r && original.g == empty.g && original.b == empty.b && original.a == empty.a)
                    {
                        output[index] = original;
                        continue;
                    }

                    int fill = fillPercent;
                    if (leftArmFill < 100)
                        fill = (fillPercent * (25500 - (100 - leftArmFill) * LeftArmMask.Weights[index]) + 12750) / 25500;
                    int a = original.a * fill;
                    int b = empty.a * (100 - fill);
                    int sum = a + b;
                    output[index] = sum == 0 ? default(Color32) : Pixels.Rgba(
                        Blend(original.r, empty.r, a, b, sum), Blend(original.g, empty.g, a, b, sum),
                        Blend(original.b, empty.b, a, b, sum), (byte)((sum + 50) / 100));
                }
            }

            private static class LeftArmMask
            {
                internal static readonly byte[] Weights = Load();

                private static byte[] Load()
                {
                    using (var stream = typeof(Plugin).Assembly.GetManifestResourceStream("CleanHealth.LeftArmFill"))
                    {
                        if (stream == null || stream.Length != PixelCount)
                            throw new InvalidDataException("Unexpected screen-left arm fill mask size.");
                        using (var reader = new BinaryReader(stream)) return reader.ReadBytes(PixelCount);
                    }
                }
            }

            private static Color32 ColorAt(byte[] bytes, int i) { return Pixels.Rgba(bytes[i], bytes[i + 1], bytes[i + 2], bytes[i + 3]); }

            private static byte Blend(byte a, byte b, int weightA, int weightB, int sum)
            {
                return Encode((Linear[a] * weightA + Linear[b] * weightB) / sum);
            }

            private static byte Encode(double linear) { return Srgb[(int)(linear * (Srgb.Length - 1) + .5)]; }

            private static double[] MakeLinearTable()
            {
                var result = new double[256];
                for (int i = 0; i < result.Length; i++)
                {
                    double x = i / 255.0;
                    result[i] = x <= .04045 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4);
                }
                return result;
            }

            private static byte[] MakeSrgbTable()
            {
                var result = new byte[4097];
                for (int i = 0; i < result.Length; i++)
                {
                    double x = i / (double)(result.Length - 1);
                    result[i] = (byte)((x <= .0031308 ? x * 12.92 : 1.055 * Math.Pow(x, 1 / 2.4) - .055) * 255 + .5);
                }
                return result;
            }
        }
    }
}
