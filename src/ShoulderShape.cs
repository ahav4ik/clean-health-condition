using System;
using System.Collections.Generic;
using UnityEngine;

namespace Codex.Spt.CleanHealthCondition
{
    internal sealed class ShoulderShape
    {
        internal const int Width = 444;
        internal const int Height = 792;
        internal const int ArmWidth = 135;
        internal const int ArmHeight = 291;

        private const int Top = 171;
        private const int Bottom = 264;
        private const int Left = 99;
        private const int Right = 188;
        private const float ArmLeft = 18.5f;
        private const float ArmTop = 52.1f;

        private readonly byte[] footprint;
        private readonly Row[] rows = new Row[Bottom - Top + 2];
        private readonly Color32[] backgroundCopy = new Color32[Width * Height];

        private struct Row
        {
            internal float Left, Right, Cutoff;
            internal float SourceLeft, SourceRight, SourceY;
            internal float Tip, Blend;
            internal bool Visible;
        }

        internal ShoulderShape(byte[] footprint)
        {
            if (footprint.Length != Width * Height) throw new ArgumentException("Unexpected health silhouette size.");
            this.footprint = footprint;
            List<Point> cap = BuildCap();
            for (int i = 0; i < rows.Length; i++)
                rows[i] = MakeRow(cap, Top - 1 + i);
        }

        internal byte[] RoundedFootprint()
        {
            return ApplyToFootprint(footprint);
        }

        internal byte[] ApplyToFootprint(byte[] shape)
        {
            var result = (byte[])shape.Clone();
            for (int y = Top; y < Bottom; y++)
            {
                Row row = rows[y - Top + 1];
                for (int x = Left; x < Right && x < row.Cutoff; x++)
                {
                    int i = y * Width + x;
                    result[i] = Byte(Lerp(shape[i], 255 * Coverage(row, x), row.Blend));
                }
            }
            return result;
        }

        internal void ApplyBackground(Color32[] output)
        {
            Array.Copy(output, backgroundCopy, output.Length);
            for (int y = Top; y < Bottom; y++)
            {
                Row row = rows[y - Top + 1];
                for (int x = Left; x < Right && x < row.Cutoff; x++)
                {
                    int i = (Height - 1 - y) * Width + x;
                    Color32 rounded = Remap(backgroundCopy, Width, Height, x, row, false);
                    output[i] = Mix(backgroundCopy[i], rounded, row.Blend);
                }
            }
        }

        internal void ApplyNativeArm(Color32[] source, Color32[] output)
        {
            Array.Copy(source, output, source.Length);
            for (int y = 0; y < ArmHeight; y++)
            {
                float ay = (ArmTop + (y + .5f) / 3) * Height / 262 - .5f;
                if (ay < Top || ay >= Bottom) continue;
                Row row = AtRow(ay);
                for (int x = 0; x < ArmWidth; x++)
                {
                    float ax = (ArmLeft + (x + .5f) / 3) * Width / 146 - .5f;
                    if (ax < Left || ax >= Right || ax >= row.Cutoff) continue;
                    if (ax + 1.04f >= row.Cutoff) continue;
                    int i = (ArmHeight - 1 - y) * ArmWidth + x;
                    Color32 rounded = Remap(source, ArmWidth, ArmHeight, ax, row, true);
                    float inset = Math.Min(OutlineCoverage(ax - 1.04f, ay - 1.04f), OutlineCoverage(ax + 1.04f, ay - 1.04f));
                    inset = Math.Min(inset, Math.Min(OutlineCoverage(ax - 1.04f, ay + 1.04f), OutlineCoverage(ax + 1.04f, ay + 1.04f)));
                    rounded.a = Byte(rounded.a * inset);
                    output[i] = Mix(source[i], rounded, row.Blend);
                }
            }
        }

        private float OutlineCoverage(float x, float y)
        {
            if (y >= Top && y < Bottom)
            {
                Row row = AtRow(y);
                return x < row.Cutoff ? Coverage(row, x) : 0;
            }
            return footprint[(int)y * Width + (int)x] / 255f;
        }

        private Row MakeRow(List<Point> cap, int y)
        {
            float left, right;
            bool visible = Span(cap, y, out left, out right);
            float blend = 1 - Smooth(247, Bottom, y);
            int chest = ChestStart(y);
            float cutoff = chest - 1.5f;
            if (visible && y > 226)
            {
                float oldLeft, oldRight;
                GetStockArm(y, out oldLeft, out oldRight);
                float keepCurve = 1 - Smooth(226, Bottom, y);
                left = Lerp(oldLeft, left, keepCurve);
                right = Lerp(oldRight, right, keepCurve);
            }

            float sourceY = y + 45 * (1 - Smooth(172, Bottom, y));
            int sy = (int)sourceY;
            float sl, sr, nl, nr;
            GetStockArm(sy, out sl, out sr);
            GetStockArm(sy + 1, out nl, out nr);
            return new Row
            {
                Left = left, Right = Math.Min(right, cutoff - .9f), Cutoff = cutoff,
                SourceLeft = Lerp(sl, nl, sourceY - sy), SourceRight = Lerp(sr, nr, sourceY - sy), SourceY = sourceY,
                Tip = 1 - Smooth(176, 199, y), Blend = blend, Visible = visible
            };
        }

        private Row AtRow(float y)
        {
            int i = (int)y - Top + 1;
            Row a = rows[i], b = rows[i + 1];
            float t = y - (int)y;
            return new Row
            {
                Left = Lerp(a.Left, b.Left, t), Right = Lerp(a.Right, b.Right, t), Cutoff = Lerp(a.Cutoff, b.Cutoff, t),
                SourceLeft = Lerp(a.SourceLeft, b.SourceLeft, t), SourceRight = Lerp(a.SourceRight, b.SourceRight, t),
                SourceY = Lerp(a.SourceY, b.SourceY, t), Tip = Lerp(a.Tip, b.Tip, t), Blend = Lerp(a.Blend, b.Blend, t),
                Visible = a.Visible && b.Visible
            };
        }

        private int ChestStart(int y)
        {
            int x = 221;
            while (x >= 0 && footprint[y * Width + x] > 0) x--;
            return x + 1;
        }

        private void GetStockArm(int y, out float left, out float right)
        {
            int end = ChestStart(y) - 1;
            int x = Left - 12;
            while (x < end && footprint[y * Width + x] < 128) x++;
            left = x;
            while (x < end && footprint[y * Width + x] >= 128) x++;
            right = Math.Max(left + 1, x - 1);
        }

        private static Color32 Remap(Color32[] source, int width, int height, float x, Row row, bool native)
        {
            float coverage = Coverage(row, x);
            if (coverage <= 0) return default(Color32);
            float u = Clamp((x - row.Left) / Math.Max(1, row.Right - row.Left));
            Color32 fill = Read(source, width, height, Lerp(row.SourceLeft, row.SourceRight, u), row.SourceY, native);
            if (row.Tip > 0)
            {
                // Use the original line across the very top of the rounded cap.
                // The translucent interior opens continuously just below it.
                Color32 outer = Read(source, width, height, Lerp(row.SourceLeft, row.SourceRight, .1f), row.SourceY, native);
                Color32 inner = Read(source, width, height, Lerp(row.SourceLeft, row.SourceRight, .9f), row.SourceY, native);
                fill = Mix(fill, Mix(outer, inner, u), row.Tip);
            }
            fill.a = Byte(fill.a * coverage);
            return fill;
        }

        private static Color32 Read(Color32[] source, int width, int height, float x, float y, bool native)
        {
            if (native)
            {
                x = ((x + .5f) * 146 / Width - ArmLeft) * 3 - .5f;
                y = ((y + .5f) * 262 / Height - ArmTop) * 3 - .5f;
            }
            int ix = (int)x, iy = (int)y;
            int i = (height - 1 - iy) * width + ix;
            return Mix(Mix(source[i], source[i + 1], x - ix), Mix(source[i - width], source[i - width + 1], x - ix), y - iy);
        }

        private static float Coverage(Row row, float x)
        {
            return row.Visible ? Smooth(-.75f, .75f, Math.Min(x - row.Left, row.Right - x)) : 0;
        }

        private static bool Span(List<Point> polygon, float y, out float left, out float right)
        {
            left = 0;
            right = 0;
            int hits = 0;
            for (int i = 1; i < polygon.Count; i++)
            {
                Point a = polygon[i - 1], b = polygon[i];
                if ((a.y > y) == (b.y > y)) continue;
                float x = Lerp(a.x, b.x, (y - a.y) / (b.y - a.y));
                if (hits++ == 0) left = right = x;
                else { left = Math.Min(left, x); right = Math.Max(right, x); }
            }
            return hits >= 2;
        }

        private readonly record struct Point(float x, float y);

        private static List<Point> BuildCap()
        {
            // Atlas coordinates of the native left arm at the join, shoulder and
            // inside edge. The final third blends back into the original arm.
            var path = new List<Point> { new Point(111, 266) };
            Curve(path, new Point(123, 237), new Point(145, 201), new Point(153, 184));
            Curve(path, new Point(159, 173), new Point(171, 170), new Point(175, 177));
            Curve(path, new Point(180, 185), new Point(171, 190), new Point(169, 201));
            Curve(path, new Point(165, 216), new Point(158, 248), new Point(152, 266));
            path.Add(path[0]);
            return path;
        }

        private static void Curve(List<Point> path, Point b, Point c, Point d)
        {
            Point a = path[path.Count - 1];
            for (int i = 1; i <= 24; i++)
            {
                float t = i / 24f, s = 1 - t;
                path.Add(new Point(a.x * s * s * s + 3 * b.x * s * s * t + 3 * c.x * s * t * t + d.x * t * t * t,
                    a.y * s * s * s + 3 * b.y * s * s * t + 3 * c.y * s * t * t + d.y * t * t * t));
            }
        }

        private static Color32 Mix(Color32 a, Color32 b, float t)
        {
            if (t <= 0) return a;
            if (t >= 1) return b;
            float p = a.a * (1 - t), q = b.a * t, alpha = p + q;
            if (alpha < .5f) return default(Color32);
            return Pixels.Rgba(Byte((a.r * p + b.r * q) / alpha), Byte((a.g * p + b.g * q) / alpha),
                Byte((a.b * p + b.b * q) / alpha), Byte(alpha));
        }

        internal static float Smooth(float a, float b, float value)
        {
            float t = Clamp((value - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        private static float Clamp(float value) { return Math.Max(0, Math.Min(1, value)); }
        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static byte Byte(float value) { return (byte)(value + .5f); }
    }
}
