using System;
using System.IO;

namespace Codex.Spt.CleanHealthCondition
{
    public sealed partial class Plugin
    {
        private sealed class ShadowField
        {
            private const int Width = ReferenceArt.Width;
            private const int Height = ReferenceArt.Height;
            private const int Count = Width * Height;
            private const int EdgeMargin = 33;
            private static readonly byte[] Native = LoadNativeShadow();

            private readonly int[] anchor;
            private byte[] expanded;
            private int radius;

            internal ShadowField(UnityEngine.Color32[] silhouette)
            {
                anchor = LocateSilhouette(silhouette);
            }

            internal byte[] AtSpread(int spread)
            {
                if (expanded != null && radius == spread) return expanded;
                var values = new byte[Count];
                float ratio = 100f / spread;
                for (int y = 0; y < Height; y++)
                {
                    int row = y * Width;
                    for (int x = 0; x < Width; x++)
                    {
                        int i = row + x;
                        int foot = anchor[i];
                        int ox = foot % Width, oy = foot / Width;
                        float sx = (ox + (x - ox) * ratio + .5f) / ReferenceArt.Scale - .5f;
                        float sy = (oy + (y - oy) * ratio + .5f) / ReferenceArt.Scale - .5f;
                        values[i] = (byte)(Sample(sx, sy) + .5f);
                    }
                }
                if (spread != 100)
                {
                    int blur = Math.Max(1, Math.Abs(spread - 100) / 10);
                    var horizontal = new byte[Count];
                    Soften(values, horizontal, Height, Width, Width, 1, blur);
                    Soften(horizontal, values, Width, Height, 1, Width, blur);
                }
                FeatherCanvasEdge(values);
                expanded = values;
                radius = spread;
                return values;
            }

            private static void Soften(byte[] source, byte[] target, int lines, int length, int lineStride, int step, int blur)
            {
                // The nearest limb changes between the legs and under the arms.
                // Blur the resulting seam without changing the silhouette texture.
                int kernel = 2 * blur + 1;
                for (int line = 0; line < lines; line++)
                {
                    int start = line * lineStride;
                    int sum = source[start] * (blur + 1);
                    for (int i = 1; i <= blur; i++) sum += source[start + i * step];
                    for (int position = 0; position < length; position++)
                    {
                        target[start + position * step] = (byte)((sum + blur) / kernel);
                        sum += source[start + Math.Min(length - 1, position + blur + 1) * step];
                        sum -= source[start + Math.Max(0, position - blur) * step];
                    }
                }
            }

            private static void FeatherCanvasEdge(byte[] values)
            {
                for (int y = 0; y < Height; y++)
                {
                    int marginY = Math.Min(y, Height - 1 - y);
                    for (int x = 0; x < Width; x++)
                    {
                        int margin = Math.Min(marginY, Math.Min(x, Width - 1 - x));
                        if (margin >= EdgeMargin) continue;
                        float t = margin / (float)EdgeMargin;
                        int index = y * Width + x;
                        values[index] = (byte)(values[index] * t * t * (3 - 2 * t) + .5f);
                    }
                }
            }

            private static float Sample(float x, float y)
            {
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
                float dx = x - ix, dy = y - iy;
                float bottom = Read(ix, iy) * (1 - dx) + Read(ix + 1, iy) * dx;
                float top = Read(ix, iy + 1) * (1 - dx) + Read(ix + 1, iy + 1) * dx;
                return bottom * (1 - dy) + top * dy;
            }

            private static byte Read(int x, int y)
            {
                return x < 0 || y < 0 || x >= BackgroundWidth || y >= BackgroundHeight ? (byte)0 : Native[y * BackgroundWidth + x];
            }

            private static byte[] LoadNativeShadow()
            {
                using (var resource = typeof(Plugin).Assembly.GetManifestResourceStream("CleanHealth.StockShadow"))
                {
                    int length = BackgroundWidth * BackgroundHeight;
                    if (resource == null || resource.Length != length) throw new InvalidDataException("Unexpected stock shadow resource.");
                    using (var data = new BinaryReader(resource)) return data.ReadBytes(length);
                }
            }

            private static int[] LocateSilhouette(UnityEngine.Color32[] silhouette)
            {
                var anchors = new int[Count];
                var distances = new int[Count];
                for (int i = 0; i < Count; i++)
                {
                    bool inside = silhouette[i].a >= 100;
                    distances[i] = inside ? 0 : 100000;
                    anchors[i] = inside ? i : -1;
                }
                Scan(anchors, distances, 1);
                Scan(anchors, distances, -1);
                if (anchors[0] < 0) throw new InvalidDataException("Silhouette contains no visible pixels.");
                return anchors;
            }

            private static void Scan(int[] anchors, int[] distances, int step)
            {
                for (int i = step == 1 ? 0 : Count - 1; i >= 0 && i < Count; i += step)
                {
                    if (distances[i] == 0) continue;
                    int x = i % Width, y = i / Width;
                    int ox = x - step, oy = y - step;
                    if (ox >= 0 && ox < Width) Neighbor(i, i - step, 10, anchors, distances);
                    if (oy < 0 || oy >= Height) continue;
                    int row = oy * Width;
                    Neighbor(i, row + x, 10, anchors, distances);
                    if (x > 0) Neighbor(i, row + x - 1, 14, anchors, distances);
                    if (x < Width - 1) Neighbor(i, row + x + 1, 14, anchors, distances);
                }
            }

            private static void Neighbor(int index, int other, int cost, int[] anchors, int[] distances)
            {
                int candidate = distances[other] + cost;
                if (candidate >= distances[index]) return;
                distances[index] = candidate;
                anchors[index] = anchors[other];
            }
        }
    }
}
