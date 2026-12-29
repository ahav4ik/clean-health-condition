using UnityEngine;

namespace Codex.Spt.CleanHealthCondition
{
    // Avoid a managed-to-native constructor call for every pixel in an atlas.
    internal static class Pixels
    {
        internal static Color32 Rgba(byte red, byte green, byte blue, byte alpha) =>
            new Color32 { r = red, g = green, b = blue, a = alpha };
    }
}
