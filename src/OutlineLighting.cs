using System;
using UnityEngine;

namespace Codex.Spt.CleanHealthCondition
{
    internal static class OutlineLighting
    {
        private static readonly double[] Linear = MakeLinear();
        private static readonly byte[] Srgb = MakeSrgb();

        internal static void ApplyPalette(Color32[] pixels, byte[] fill, Color contour, Color interior, Color shadow, byte[] shade, int shadowOpacity)
        {
            var edge = new Tint(contour);
            var body = new Tint(interior);
            var cast = new Tint(shadow);
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                int a = p.a * 255;
                int b = shade == null ? 0 : (255 - p.a) * ((shade[i] * shadowOpacity + 50) / 100);
                int total = a + b;
                if (total == 0) continue;

                double u = fill[i] / 255.0;
                double luminance = .2126 * Linear[p.r] + .7152 * Linear[p.g] + .0722 * Linear[p.b];
                // Keep the stock shading detail while giving even the darkest
                // stripes enough light to show the chosen hue.
                double value = .14 + .86 * luminance;
                double r = value * Lerp(edge.R, body.R, u);
                double g = value * Lerp(edge.G, body.G, u);
                double blue = value * Lerp(edge.B, body.B, u);
                pixels[i] = Pixels.Rgba(Encode((r * a + cast.R * b) / total), Encode((g * a + cast.G * b) / total),
                    Encode((blue * a + cast.B * b) / total), (byte)((total + 127) / 255));
            }
        }

        internal static void Glow(Color32[] pixels, byte[] ridge, Color color, int brightness)
        {
            if (brightness == 0) return;
            var tint = new Tint(color);
            for (int i = 0; i < pixels.Length; i++)
            {
                int intensity = (ridge[i] * brightness + 50) / 100;
                if (intensity == 0) continue;
                Color32 p = pixels[i];
                int emitted = intensity * 255;
                int paint = (255 - intensity) * p.a;
                int sum = emitted + paint;
                pixels[i] = Pixels.Rgba(Encode((tint.R * emitted + Linear[p.r] * paint) / sum),
                    Encode((tint.G * emitted + Linear[p.g] * paint) / sum),
                    Encode((tint.B * emitted + Linear[p.b] * paint) / sum), (byte)((sum + 127) / 255));
            }
        }

        private struct Tint
        {
            internal readonly double R, G, B;

            internal Tint(Color color)
            {
                R = Linear[Byte(color.r)];
                G = Linear[Byte(color.g)];
                B = Linear[Byte(color.b)];
            }
        }

        private static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        private static int Byte(float value) { return (int)(Math.Max(0, Math.Min(1, value)) * 255 + .5f); }
        private static byte Encode(double value) { return Srgb[(int)(Math.Max(0, Math.Min(1, value)) * (Srgb.Length - 1) + .5)]; }

        private static double[] MakeLinear()
        {
            var result = new double[256];
            for (int i = 0; i < result.Length; i++)
            {
                double t = i / 255.0;
                result[i] = t <= .04045 ? t / 12.92 : Math.Pow((t + .055) / 1.055, 2.4);
            }
            return result;
        }

        private static byte[] MakeSrgb()
        {
            var result = new byte[4097];
            for (int i = 0; i < result.Length; i++)
            {
                double t = i / (double)(result.Length - 1);
                double srgb = t <= .0031308 ? t * 12.92 : 1.055 * Math.Pow(t, 1 / 2.4) - .055;
                result[i] = (byte)(srgb * 255 + .5);
            }
            return result;
        }
    }
}
