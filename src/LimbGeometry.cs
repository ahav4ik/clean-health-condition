using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Codex.Spt.CleanHealthCondition
{
    internal sealed class LimbGeometry
    {
        internal const int Width = ShoulderShape.Width;
        internal const int Height = ShoulderShape.Height;
        internal const int Count = Width * Height;
        internal const int ScreenRight = 3;
        internal const int ScreenLeft = 4;
        internal const int PartCount = 7;

        private const int RightTop = 176;
        private const int RightBottom = 230;
        private const int SeamLeft = 261;
        private const int SeamRight = 293;

        private static readonly string[] Sprites = { "battle_head", "battle_chest", "battle_belly", "battle_hand_left", "battle_hand_right", "battle_leg_left", "battle_leg_right" };
        private static readonly float[,] Slots =
        {
            { 74.5f, 37.4f, 41, 45 }, { 73, 75.4f, 60, 64 }, { 69.8f, 110.9f, 56, 50 },
            { 103, 98.1f, 47, 98 }, { 41, 100.6f, 45, 97 }, { 88.1f, 162.4f, 50, 170 }, { 54.1f, 177.6f, 48, 129 }
        };

        private readonly byte[][] parts;
        private readonly byte[] master;
        private readonly byte[] rightArm;
        private readonly byte[] rightKeep = new byte[Count];
        private readonly byte[] backgroundKeep = new byte[Count];
        private readonly ShoulderShape shoulder;
        private readonly Stencil[] stencils = new Stencil[4];

        internal LimbGeometry(byte[] footprint, ShoulderShape shoulder)
        {
            this.shoulder = shoulder;
            master = footprint;
            parts = LoadParts();
            rightArm = (byte[])parts[ScreenRight].Clone();
            ShapeRightArm();
        }

        internal static int PartOf(string spriteName) { return Array.IndexOf(Sprites, spriteName); }

        internal static int PixelCount(int part) { return 9 * (int)(Slots[part, 2] * Slots[part, 3]); }

        internal Stencil For(bool left, bool right)
        {
            int index = (left ? 1 : 0) + (right ? 2 : 0);
            if (stencils[index] != null) return stencils[index];

            var masks = (byte[][])parts.Clone();
            if (left) masks[ScreenLeft] = shoulder.ApplyToFootprint(parts[ScreenLeft]);
            if (right) masks[ScreenRight] = rightArm;
            byte[] envelope = left ? shoulder.RoundedFootprint() : (byte[])master.Clone();
            var ownership = new byte[Count];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int indexTop = y * Width + x;
                    if (right && y >= RightTop && y < RightBottom && x >= SeamLeft && x < SeamRight)
                        envelope[indexTop] = Scale(envelope[indexTop], backgroundKeep[indexTop]);
                    if (envelope[indexTop] < 128) continue;

                    int strongest = 0;
                    for (int part = 0; part < masks.Length; part++)
                    {
                        int coverage = masks[part][indexTop];
                        if (coverage <= strongest) continue;
                        strongest = coverage;
                        ownership[indexTop] = (byte)(part + 1);
                    }
                }
            return stencils[index] = new Stencil(ownership, envelope);
        }

        internal void SmoothRightBackground(Color32[] output)
        {
            for (int y = RightTop; y < RightBottom; y++)
                for (int x = SeamLeft; x < SeamRight; x++)
                {
                    int i = (Height - 1 - y) * Width + x;
                    output[i].a = Scale(output[i].a, backgroundKeep[y * Width + x]);
                }
        }

        internal void ApplyRightTintShape(Color32[] output)
        {
            int width = (int)Slots[ScreenRight, 2] * 3;
            int height = (int)Slots[ScreenRight, 3] * 3;
            for (int y = 0; y < height; y++)
            {
                float ay = AtlasY(ScreenRight, y);
                if (ay < RightTop || ay >= RightBottom) continue;
                for (int x = 0; x < width; x++)
                {
                    float ax = AtlasX(ScreenRight, x);
                    if (ax < SeamLeft || ax >= SeamRight) continue;
                    int i = (height - 1 - y) * width + x;
                    int row = Math.Min(RightBottom - 1, (int)(ay + .5f));
                    int column = Math.Min(SeamRight - 1, (int)(ax + .5f));
                    output[i].a = Scale(output[i].a, rightKeep[row * Width + column]);
                }
            }
        }

        private void ShapeRightArm()
        {
            var left = new float[Height];
            var torso = new float[Height];
            for (int y = RightTop - 3; y <= RightBottom + 3; y++)
            {
                int i = y * Width;
                int a = SeamLeft, b = SeamRight;
                while (a < SeamRight && parts[ScreenRight][i + a] < 128) a++;
                while (b > SeamLeft && parts[1][i + b] < 128) b--;
                left[y] = a;
                torso[y] = b;
            }

            for (int y = RightTop; y < RightBottom; y++)
            {
                float strength = ShoulderShape.Smooth(176, 191, y) * (1 - ShoulderShape.Smooth(213, RightBottom, y));
                float edge = Math.Max(Mean(left, y), Mean(torso, y) + 2.6f);
                for (int x = SeamLeft; x < SeamRight; x++)
                {
                    int i = y * Width + x;
                    float taper = 1 - strength * (1 - ShoulderShape.Smooth(edge - 1.7f, edge + 1.7f, x));
                    byte raw = parts[ScreenRight][i];
                    rightKeep[i] = (byte)(255 * taper + .5f);
                    rightArm[i] = Scale(raw, rightKeep[i]);
                    int oldUnion = Math.Max(parts[1][i], raw);
                    int newUnion = Math.Max(parts[1][i], rightArm[i]);
                    backgroundKeep[i] = oldUnion == 0 ? (byte)255 : (byte)((newUnion * 255 + oldUnion / 2) / oldUnion);
                }
            }
        }

        private static float Mean(float[] values, int y)
        {
            return (values[y - 2] + 4 * values[y - 1] + 6 * values[y] + 4 * values[y + 1] + values[y + 2]) / 16;
        }

        private static float AtlasX(int part, int x)
        {
            return (Slots[part, 0] - Slots[part, 2] / 2 + (x + .5f) / 3) * Width / 146 - .5f;
        }

        private static float AtlasY(int part, int y)
        {
            return (Slots[part, 1] - Slots[part, 3] / 2 + (y + .5f) / 3) * Height / 262 - .5f;
        }

        private static byte Scale(byte alpha, byte weight) { return (byte)((alpha * weight + 127) / 255); }

        private static byte[][] LoadParts()
        {
            var result = new byte[PartCount][];
            using (var file = typeof(LimbGeometry).Assembly.GetManifestResourceStream("HealthRefinements.LimbMasks"))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new BinaryReader(gzip))
                for (int i = 0; i < result.Length; i++)
                {
                    result[i] = reader.ReadBytes(Count);
                    if (result[i].Length != Count) throw new InvalidDataException("Incomplete limb silhouette.");
                }
            return result;
        }

        internal sealed class Stencil
        {
            private readonly byte[] owners;
            private readonly byte[] envelope;
            private byte[] fill;
            private byte[] glow;

            internal Stencil(byte[] owners, byte[] envelope)
            {
                this.owners = owners;
                this.envelope = envelope;
            }

            internal byte[] Fill { get { if (fill == null) BuildLighting(); return fill; } }
            internal byte[] Glow { get { if (glow == null) BuildLighting(); return glow; } }

            internal void ClipNative(int part, Color32[] pixels)
            {
                int width = (int)Slots[part, 2] * 3, height = (int)Slots[part, 3] * 3;
                byte owner = (byte)(part + 1);
                for (int y = 0; y < height; y++)
                {
                    float ay = AtlasY(part, y);
                    int top = Math.Max(0, (int)Math.Floor(ay - 1.02f));
                    int bottom = Math.Min(Height - 1, (int)Math.Ceiling(ay + 1.02f));
                    for (int x = 0; x < width; x++)
                    {
                        int i = (height - 1 - y) * width + x;
                        if (pixels[i].a == 0) continue;
                        float ax = AtlasX(part, x);
                        int left = Math.Max(0, (int)Math.Floor(ax - 1.02f));
                        int right = Math.Min(Width - 1, (int)Math.Ceiling(ax + 1.02f));
                        pixels[i].a = Scale(pixels[i].a, InteriorOpacity(owner, left, top, right, bottom));
                    }
                }
            }

            private byte InteriorOpacity(byte part, int left, int top, int right, int bottom)
            {
                // Fully reserve one bilinear texel at another limb's seam.
                // The backdrop and glow still draw the line between the limbs.
                byte limit = 255;
                for (int y = top; y <= bottom; y++)
                    for (int x = left; x <= right; x++)
                    {
                        int i = y * Width + x;
                        if (owners[i] != part) return 0;
                        limit = Math.Min(limit, envelope[i]);
                    }
                return limit;
            }

            private void BuildLighting()
            {
                var ridge = new byte[Count];
                for (int y = 1; y < Height - 1; y++)
                    for (int x = 1; x < Width - 1; x++)
                    {
                        int i = y * Width + x;
                        byte owner = owners[i];
                        if (owner != 0 && (owners[i - 1] != owner || owners[i + 1] != owner ||
                            owners[i - Width] != owner || owners[i + Width] != owner)) ridge[i] = 255;
                    }
                ushort[] distances = EvenShadow.DistanceFrom(ridge);
                byte[] profile = GlowFalloff();
                fill = new byte[Count];
                glow = new byte[Count];
                for (int i = 0; i < Count; i++)
                {
                    int bottom = (Height - 1 - i / Width) * Width + i % Width;
                    int d = distances[i];
                    if (owners[i] > 0) fill[bottom] = (byte)(255 * ShoulderShape.Smooth(2.5f, 10, d / (float)EvenShadow.UnitsPerPixel) + .5f);
                    if (d < profile.Length) glow[bottom] = profile[d];
                }
            }

            private static byte[] GlowFalloff()
            {
                var result = new byte[30 * EvenShadow.UnitsPerPixel];
                for (int i = 0; i < result.Length; i++)
                {
                    double d = i / (double)EvenShadow.UnitsPerPixel;
                    double inner = d / 3, outer = d / 7.4;
                    result[i] = (byte)(103 * Math.Exp(-.5 * inner * inner) + 43 * Math.Exp(-.5 * outer * outer) + .5);
                }
                return result;
            }
        }
    }
}
