using System;

namespace Codex.Spt.CleanHealthCondition
{
    internal sealed class EvenShadow
    {
        private const int Width = ShoulderShape.Width;
        private const int Height = ShoulderShape.Height;
        internal const int UnitsPerPixel = 8;
        private const int EdgeFeather = 36;

        private readonly ushort[] distance;
        private readonly byte[] shadow = new byte[Width * Height];
        private int activeSpread;

        internal EvenShadow(byte[] footprint)
        {
            distance = DistanceFrom(footprint);
        }

        internal byte[] AtSpread(int spread)
        {
            if (activeSpread == spread) return shadow;
            int max = 3 * Math.Max(Width, Height) * UnitsPerPixel / 2;
            var profile = new byte[max];
            for (int index = 0; index < profile.Length; index++)
            {
                double d = index * 100.0 / (spread * UnitsPerPixel);
                double near = d / 21;
                double far = d / 47;
                double density = 50 * Math.Exp(-near * near * .5) + 35 * Math.Exp(-far * far * .5);
                profile[index] = (byte)(density + .5);
            }

            for (int y = 0; y < Height; y++)
            {
                // Fade both ankles together so the even falloff doesn't turn
                // into two heavy spots beneath the lighter ends of the legs.
                float lowerFade = 1 - .34f * ShoulderShape.Smooth(500, 735, y);
                for (int x = 0; x < Width; x++)
                {
                    int index = y * Width + x;
                    int margin = Math.Min(Math.Min(x, Width - 1 - x), Math.Min(y, Height - 1 - y));
                    float feather = ShoulderShape.Smooth(0, EdgeFeather, margin);
                    shadow[(Height - 1 - y) * Width + x] = (byte)(profile[distance[index]] * feather * lowerFade + .5f);
                }
            }
            activeSpread = spread;
            return shadow;
        }

        internal static ushort[] DistanceFrom(byte[] footprint)
        {
            // The lower envelope of squared distances along each axis gives
            // true radial distances, including around diagonal heels and toes.
            var horizontal = new int[Width * Height];
            var line = new int[Height];
            var result = new int[Height];
            var centers = new int[Height];
            var intersections = new float[Height + 1];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++) line[x] = footprint[y * Width + x] >= 128 ? 0 : 1000000;
                Transform(line, result, centers, intersections, Width);
                Array.Copy(result, 0, horizontal, y * Width, Width);
            }

            var distances = new ushort[Width * Height];
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++) line[y] = horizontal[y * Width + x];
                Transform(line, result, centers, intersections, Height);
                for (int y = 0; y < Height; y++)
                    distances[y * Width + x] = (ushort)(Math.Max(0, Math.Sqrt(result[y]) - .5) * UnitsPerPixel + .5);
            }
            return distances;
        }

        private static void Transform(int[] source, int[] target, int[] centers, float[] intersections, int length)
        {
            int last = 0;
            centers[0] = 0;
            intersections[0] = float.NegativeInfinity;
            intersections[1] = float.PositiveInfinity;
            for (int q = 1; q < length; q++)
            {
                float crossing;
                while (true)
                {
                    int p = centers[last];
                    crossing = (source[q] + q * q - source[p] - p * p) / (2f * (q - p));
                    if (crossing > intersections[last]) break;
                    last--;
                }
                centers[++last] = q;
                intersections[last] = crossing;
                intersections[last + 1] = float.PositiveInfinity;
            }
            last = 0;
            for (int q = 0; q < length; q++)
            {
                while (intersections[last + 1] < q) last++;
                int d = q - centers[last];
                target[q] = d * d + source[centers[last]];
            }
        }
    }
}
