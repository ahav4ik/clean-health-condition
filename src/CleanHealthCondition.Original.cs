using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Patching;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using EFT.HealthSystem;
using EFT.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Codex.Spt.CleanHealthCondition
{
    [BepInPlugin(Id, "Clean Health Condition", "2.0.0")]
    [BepInProcess("EscapeFromTarkov.exe")]
    [BepInDependency("com.sptushonka.core", ">=5.0.1 <5.0.2")]
    public sealed partial class Plugin : BasePlugin
    {
        public const string Id = "local.codex.spt.cleanhealthcondition";
        private const int BackgroundWidth = 148;
        private const int BackgroundHeight = 264;
        private const int ScreenLeftArmIndex = 5;

        private static readonly string[] SpriteNames =
        {
            "battle_char_back", "battle_head", "battle_chest", "battle_belly",
            "battle_hand_left", "battle_hand_right", "battle_leg_left", "battle_leg_right"
        };

        private static readonly int[] Widths = { BackgroundWidth, 41, 60, 56, 47, 45, 50, 48 };
        private static readonly int[] Heights = { BackgroundHeight, 45, 64, 50, 98, 97, 170, 129 };
        private static Plugin instance;

        // Keep wrappers alive while their Unity objects exist. IL2CPP can otherwise
        // materialize a different managed wrapper for the same native Image.
        private readonly List<PanelState> panels = new();
        private readonly Dictionary<IntPtr, Layer> bodyLayers = new();
        private readonly Dictionary<Contour, ContourArt> contours = new();
        private readonly Dictionary<Sprite, NativeBodyFill> bodyFills = new();
        private ShowPatch showPatch;
        private ColorPatch colorPatch;
        private HealthPump pump;
        private int cleanupCountdown;
        private static int styleRevision;
        private ConfigEntry<bool> enabledOption;
        private ConfigEntry<int> fillOption;
        private ConfigEntry<int> leftArmFillOption;
        private ConfigEntry<int> shadowOpacityOption;
        private ConfigEntry<int> shadowSpreadOption;
        private ConfigEntry<Contour> contourOption;
        private int settingsDirty;
        private bool warned;

        private enum Contour
        {
            StockEFT,
            Photo1,
            Photo2,
            Photo3,
            Clean
        }

        private struct Appearance
        {
            private readonly int revision;
            internal readonly int FillOpacity;
            internal readonly int LeftArmFill;
            internal readonly int ShadowOpacity;
            internal readonly int ShadowSpread;

            internal Appearance(int fillOpacity, int shadowOpacity, int shadowSpread, int leftArmFill)
            {
                revision = styleRevision;
                FillOpacity = fillOpacity;
                LeftArmFill = leftArmFill;
                ShadowOpacity = shadowOpacity;
                ShadowSpread = shadowOpacity == 0 ? 100 : shadowSpread;
            }

            internal bool Matches(Appearance other)
            {
                return revision == other.revision && FillOpacity == other.FillOpacity && LeftArmFill == other.LeftArmFill &&
                    ShadowOpacity == other.ShadowOpacity && ShadowSpread == other.ShadowSpread;
            }

            internal int FillForLayer(int index)
            {
                return index == ScreenLeftArmIndex ? (FillOpacity * LeftArmFill + 50) / 100 : FillOpacity;
            }

            internal bool IsStock
            {
                get { return FillOpacity == 100 && LeftArmFill == 100 && ShadowOpacity == 100 && ShadowSpread == 100; }
            }
        }

        private sealed class ContourArt
        {
            internal readonly ReferenceArt Reference;
            internal readonly Dictionary<Sprite, BackgroundVariant> Backgrounds = new Dictionary<Sprite, BackgroundVariant>();

            internal ContourArt(Contour contour)
            {
                Reference = ReferenceArt.Load(contour);
            }
        }

        private sealed class PanelState
        {
            internal CharacterHealthPanel Panel;
            internal Layer[] Layers;
        }

        private sealed class Layer
        {
            internal readonly Image Image;
            internal readonly IntPtr Key;
            internal readonly Sprite Source;
            internal readonly int Index;
            internal Sprite Applied;
            internal int FillOpacity;
            internal bool ReducedFill;

            internal Layer(Image image, Sprite source, int index)
            {
                Image = image;
                Key = image.Pointer;
                Source = source;
                Index = index;
            }
        }

        private sealed class BackgroundVariant
        {
            internal readonly Sprite Sprite;
            private readonly Color32[] output;
            private Appearance appearance;

            internal BackgroundVariant(Sprite sprite, Color32[] output, Appearance appearance)
            {
                Sprite = sprite;
                this.output = output;
                this.appearance = appearance;
            }

            internal void ApplyAppearance(ReferenceArt reference, Appearance selected)
            {
                if (appearance.Matches(selected))
                    return;

                reference.ApplyBackground(output, selected);
                Texture2D texture = Sprite.texture;
                texture.SetPixels32(output, 0);
                texture.Apply(false, false);
                appearance = selected;
            }
        }

        public override void Load()
        {
            try
            {
                Configure();
                ReadOptions();
                pump = AddComponent<HealthPump>();
                showPatch = new ShowPatch();
                colorPatch = new ColorPatch();
                showPatch.Enable();
                colorPatch.Enable();
                if (!showPatch.IsActive || !colorPatch.IsActive)
                    throw new InvalidOperationException("Health HUD hooks could not be enabled.");
                instance = this;
                Config.SettingChanged += MarkSettingsDirty;
                Log.LogInfo("Clean Health Condition 2.0.0 ready. Extras integrated. Show and ApplyColor patches active.");
            }
            catch (Exception error)
            {
                Log.LogError("Health HUD initialization failed. " + error);
                Unload();
            }
        }

        private sealed class ShowPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod() =>
                typeof(CharacterHealthPanel).GetMethod(nameof(CharacterHealthPanel.Show), new[] { typeof(IHealthController) });

            [PatchPostfix]
            private static void After(CharacterHealthPanel __instance)
            {
                if (instance == null || __instance == null) return;
                try { instance.TrackPanel(__instance); }
                catch (Exception error) { instance.WarnOnce(error); }
            }
        }

        private sealed class ColorPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod() =>
                typeof(BodyPartImage).GetMethod(nameof(BodyPartImage.ApplyColor), Type.EmptyTypes);

            [PatchPostfix]
            private static void After(BodyPartImage __instance)
            {
                if (instance == null || instance.bodyLayers.Count == 0 || __instance == null) return;
                try { instance.RefreshDamage(__instance._bodyPartImage); }
                catch (Exception error) { instance.WarnOnce(error); }
            }
        }

        private void RefreshDamage(Image image)
        {
            Layer layer;
            if (image == null || !bodyLayers.TryGetValue(image.Pointer, out layer)) return;

            bool adjust = ShouldAdjustNativeFill(image.color, layer.FillOpacity);
            if (adjust == layer.ReducedFill || image.overrideSprite != layer.Applied) return;

            try
            {
                Sprite sprite = GetNativeFill(layer).AtOpacity(adjust ? layer.FillOpacity : 100);
                image.overrideSprite = sprite;
                layer.Applied = sprite;
                layer.ReducedFill = adjust;
            }
            catch (Exception error)
            {
                WarnOnce(error);
            }
        }

        // Only the healthy neutral fill follows this slider. The native sprite
        // carries the full stock damage and colored-mode indicators.
        internal static bool ShouldAdjustNativeFill(Color color, int fillOpacity)
        {
            float min = Math.Min(color.r, Math.Min(color.g, color.b));
            return fillOpacity < 100 && min >= .4975f;
        }

        private void TrackPanel(CharacterHealthPanel panel)
        {
            PrunePanels();
            var state = panels.Find(p => p.Panel == panel);
            if (state == null)
            {
                state = new PanelState { Panel = panel };
                panels.Add(state);
            }
            RefreshPanel(panel, state, enabledOption.Value, SelectedContour(), SelectedAppearance());
            if (state.Layers != null && !reportedReady)
            {
                reportedReady = true;
                Log.LogInfo("Raid health HUD matched. All eight layers applied.");
            }
        }

        private bool reportedReady;

        private void PrunePanels()
        {
            for (int i = panels.Count - 1; i >= 0; --i)
            {
                if (panels[i].Panel != null) continue;
                RestorePanel(panels[i]);
                panels.RemoveAt(i);
            }
            if (panels.Count == 0 && contours.Count != 0) ReleaseTextures();
        }

        internal static void Tick()
        {
            var owner = instance;
            if (owner == null) return;
            try
            {
                if (owner.panels.Count > 0 && --owner.cleanupCountdown <= 0)
                {
                    owner.cleanupCountdown = 120;
                    owner.PrunePanels();
                }
                if (Interlocked.Exchange(ref owner.settingsDirty, 0) == 0) return;
                owner.ReadOptions();
                owner.RefreshTrackedPanels(owner.enabledOption.Value, owner.SelectedContour(), owner.SelectedAppearance());
            }
            catch (Exception error) { owner.WarnOnce(error); }
        }

        private void MarkSettingsDirty(object sender, SettingChangedEventArgs args)
        {
            Interlocked.Exchange(ref settingsDirty, 1);
        }

        private Contour SelectedContour()
        {
            Contour selected = contourOption.Value;
            return Enum.IsDefined(typeof(Contour), selected) ? selected : Contour.Clean;
        }

        private Appearance SelectedAppearance()
        {
            return new Appearance(fillOption.Value, shadowOpacityOption.Value, shadowSpreadOption.Value, leftArmFillOption.Value);
        }

        private void RefreshTrackedPanels(bool enabled, Contour contour, Appearance appearance)
        {
            foreach (var state in panels)
                if (state.Panel != null) RefreshPanel(state.Panel, state, enabled, contour, appearance);
        }

        private void RefreshPanel(CharacterHealthPanel panel, PanelState state, bool enabled, Contour contour, Appearance appearance)
        {
            try
            {
                if (enabled && !(contour == Contour.StockEFT && appearance.IsStock && !HasRefinements))
                    ApplySilhouette(panel, state, contour, appearance);
                else
                    RestorePanel(state);
            }
            catch (Exception error)
            {
                WarnOnce(error);
            }
        }

        private void WarnOnce(Exception error)
        {
            if (warned) return;
            warned = true;
            Log.LogWarning("Could not update the raid health silhouette: " + error.Message);
        }

        private void ApplySilhouette(CharacterHealthPanel panel, PanelState state, Contour contour, Appearance appearance)
        {
            Image[] images =
            {
                panel._background, GetImage(panel._headImage), GetImage(panel._chestImage), GetImage(panel._stomachImage),
                GetImage(panel._leftHandImage), GetImage(panel._rightHandImage),
                GetImage(panel._leftLegImage), GetImage(panel._rightLegImage)
            };
            var layers = new Layer[SpriteNames.Length];
            var prior = new Sprite[layers.Length];
            for (int index = 0; index < layers.Length; index++)
            {
                Image image = images[index];
                Sprite source = GetOriginalSprite(image, index);
                if (source == null)
                    throw new InvalidOperationException("Unexpected HUD layer " + SpriteNames[index] + ". Leaving native artwork in place.");

                Sprite active = image.overrideSprite;
                Layer existing = state.Layers == null ? null : state.Layers[index];
                if ((existing != null && (existing.Image != image || existing.Source != source)) ||
                    (active != source && (existing == null || active != existing.Applied)))
                    return;

                layers[index] = existing ?? new Layer(image, source, index);
                prior[index] = active;
            }

            artwork ??= new Artwork(ReadFootprint());
            ContourArt art;
            if (!contours.TryGetValue(contour, out art))
            {
                art = new ContourArt(contour);
                contours.Add(contour, art);
            }

            BackgroundVariant backgroundVariant = GetBackground(art, layers[0].Source, appearance);
            var replacements = new Sprite[layers.Length];
            replacements[0] = backgroundVariant.Sprite;
            for (int index = 1; index < layers.Length; index++)
            {
                Layer layer = layers[index];
                int requestedFill = appearance.FillForLayer(index);
                int fill = ShouldAdjustNativeFill(layer.Image.color, requestedFill) ? requestedFill : 100;
                replacements[index] = GetNativeFill(layer).AtOpacity(fill);
            }

            backgroundVariant.ApplyAppearance(art.Reference, appearance);
            SwapLayers(state, layers, prior, replacements, appearance);
        }

        private void SwapLayers(PanelState state, Layer[] layers, Sprite[] prior, Sprite[] replacements, Appearance appearance)
        {
            int applied = 0;
            try
            {
                for (int index = 0; index < layers.Length; index++)
                {
                    applied = index + 1;
                    if (prior[index] != replacements[index])
                        layers[index].Image.overrideSprite = replacements[index] == layers[index].Source ? null : replacements[index];
                }
            }
            catch
            {
                for (int index = applied - 1; index >= 0; index--)
                {
                    Layer layer = layers[index];
                    if (layer.Image != null && layer.Image.overrideSprite == replacements[index])
                        layer.Image.overrideSprite = prior[index] == layer.Source ? null : prior[index];
                }
                throw;
            }

            layers[0].Applied = replacements[0];
            for (int index = 1; index < layers.Length; index++)
            {
                Layer layer = layers[index];
                int fillOpacity = appearance.FillForLayer(index);
                layer.Applied = replacements[index];
                layer.FillOpacity = fillOpacity;
                layer.ReducedFill = ShouldAdjustNativeFill(layer.Image.color, fillOpacity);
                bodyLayers.Remove(layer.Key);
                if (fillOpacity < 100) bodyLayers.Add(layer.Key, layer);
            }

            state.Layers = layers;
        }

        private void RestorePanel(PanelState state)
        {
            if (state.Layers == null)
                return;

            foreach (Layer layer in state.Layers)
            {
                bodyLayers.Remove(layer.Key);
                if (layer.Image == null) continue;
                if (layer.Applied != null && layer.Applied != layer.Source && layer.Image.overrideSprite == layer.Applied)
                    layer.Image.overrideSprite = null;
            }
            state.Layers = null;
        }

        private static BackgroundVariant GetBackground(ContourArt art, Sprite source, Appearance appearance)
        {
            BackgroundVariant variant;
            if (!art.Backgrounds.TryGetValue(source, out variant))
            {
                var output = new Color32[ReferenceArt.Width * ReferenceArt.Height];
                art.Reference.ApplyBackground(output, appearance);
                variant = new BackgroundVariant(CreateVariant(source, output, ReferenceArt.Scale), output, appearance);
                art.Backgrounds.Add(source, variant);
            }
            return variant;
        }

        private NativeBodyFill GetNativeFill(Layer layer)
        {
            NativeBodyFill fill;
            if (!bodyFills.TryGetValue(layer.Source, out fill))
            {
                fill = new NativeBodyFill(layer.Source, layer.Index);
                bodyFills.Add(layer.Source, fill);
            }
            return fill;
        }

        private static Image GetImage(BodyPartImage part)
        {
            return part != null ? part._bodyPartImage : null;
        }

        private static Sprite GetOriginalSprite(Image image, int index)
        {
            if (image == null || image.type != Image.Type.Simple || image.preserveAspect || image.useSpriteMesh)
                return null;

            Sprite sprite = image.sprite;
            if (sprite == null || sprite.name != SpriteNames[index])
                return null;

            // Build 48982 packs all eight sprites into the battlescreen atlas.
            // Its texture dimensions and packing rotations are unrelated to our RGBA data.
            Rect rect = sprite.rect;
            return rect.width == Widths[index] && rect.height == Heights[index] ? sprite : null;
        }

        private static Sprite CreateVariant(Sprite source, Color32[] pixels, int scale)
        {
            Rect rect = source.rect;
            int width = (int)rect.width * scale, height = (int)rect.height * scale;
            if (pixels.Length != width * height) throw new InvalidOperationException("Incorrect HUD layer size.");
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            Sprite sprite = null;
            try
            {
                texture.name = "Clean Health Condition / " + source.name;
                texture.hideFlags = HideFlags.HideAndDontSave;
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.SetPixels32(pixels, 0);
                texture.Apply(false, false);
                Vector2 pivot = source.pivot;
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(pivot.x / rect.width, pivot.y / rect.height),
                    source.pixelsPerUnit * scale, 1, SpriteMeshType.FullRect, source.border * scale, false);
                if (sprite == null)
                    throw new InvalidOperationException("Could not create the health sprite " + source.name);

                sprite.name = texture.name;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                return sprite;
            }
            catch
            {
                if (sprite != null)
                    UnityEngine.Object.Destroy(sprite);
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        private static void DestroyVariant(Sprite sprite)
        {
            Texture2D texture = sprite.texture;
            UnityEngine.Object.Destroy(sprite);
            UnityEngine.Object.Destroy(texture);
        }

        public override bool Unload()
        {
            if (instance == this) instance = null;
            Config.SettingChanged -= MarkSettingsDirty;
            if (colorPatch?.IsActive == true) colorPatch.Disable();
            if (showPatch?.IsActive == true) showPatch.Disable();
            if (pump != null) UnityEngine.Object.Destroy(pump);
            foreach (var state in panels) RestorePanel(state);
            panels.Clear();
            ReleaseTextures();
            artwork = null;
            return true;
        }

        private void ReleaseTextures()
        {
            bodyLayers.Clear();
            foreach (ContourArt art in contours.Values)
            {
                foreach (BackgroundVariant variant in art.Backgrounds.Values)
                    DestroyVariant(variant.Sprite);
            }
            foreach (NativeBodyFill fill in bodyFills.Values) fill.Destroy();
            bodyFills.Clear();
            contours.Clear();
        }
    }

    public sealed class HealthPump : MonoBehaviour
    {
        public HealthPump(IntPtr pointer) : base(pointer) { }
        public void LateUpdate() => Plugin.Tick();
    }
}
