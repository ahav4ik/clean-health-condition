using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using EFT.HealthSystem;
using EFT.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

[assembly: AssemblyVersion("1.10.0.0")]

namespace Codex.Spt.CleanHealthCondition
{
    [BepInPlugin(Id, "Clean Health Condition", "1.10.0")]
    [BepInProcess("EscapeFromTarkov.exe")]
    public sealed partial class Plugin : BaseUnityPlugin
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

        private readonly List<WeakReference<CharacterHealthPanel>> panels = new List<WeakReference<CharacterHealthPanel>>();
        private readonly ConditionalWeakTable<CharacterHealthPanel, PanelState> states =
            new ConditionalWeakTable<CharacterHealthPanel, PanelState>();
        private readonly ConditionalWeakTable<Image, Layer> bodyLayers = new ConditionalWeakTable<Image, Layer>();
        private readonly Dictionary<Contour, ContourArt> contours = new Dictionary<Contour, ContourArt>();
        private readonly Dictionary<Sprite, NativeBodyFill> bodyFills = new Dictionary<Sprite, NativeBodyFill>();
        private ConfigEntry<bool> enabledOption;
        private ConfigEntry<int> fillOption;
        private ConfigEntry<int> leftArmFillOption;
        private ConfigEntry<int> shadowOpacityOption;
        private ConfigEntry<int> shadowSpreadOption;
        private ConfigEntry<Contour> contourOption;
        private Harmony harmony;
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
            internal readonly int FillOpacity;
            internal readonly int LeftArmFill;
            internal readonly int ShadowOpacity;
            internal readonly int ShadowSpread;

            internal Appearance(int fillOpacity, int shadowOpacity, int shadowSpread, int leftArmFill)
            {
                FillOpacity = fillOpacity;
                LeftArmFill = leftArmFill;
                ShadowOpacity = shadowOpacity;
                ShadowSpread = shadowOpacity == 0 ? 100 : shadowSpread;
            }

            internal bool Matches(Appearance other)
            {
                return FillOpacity == other.FillOpacity && LeftArmFill == other.LeftArmFill &&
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
            internal Layer[] Layers;
        }

        private sealed class Layer
        {
            internal readonly Image Image;
            internal readonly Sprite Source;
            internal readonly int Index;
            internal Sprite Applied;
            internal int FillOpacity;
            internal bool ReducedFill;

            internal Layer(Image image, Sprite source, int index)
            {
                Image = image;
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
                texture.SetPixels32(output);
                texture.Apply(false, false);
                appearance = selected;
            }
        }

        private void Awake()
        {
            enabledOption = Config.Bind("Health Condition", "Enabled", true,
                "Use the selected reference silhouette in the raid HUD. Toggle at any time.");
            contourOption = Config.Bind("Health Condition", "Reference", Contour.Clean,
                "StockEFT is the original. Photo1, Photo2, Photo3 and Clean use the original outline and their own fill.");
            fillOption = Config.Bind("Health Condition", "Fill Opacity", 100,
                new ConfigDescription("100% matches the stock fill transparency. The outline and injury colors stay visible at lower values.",
                    new AcceptableValueRange<int>(0, 100)));
            leftArmFillOption = Config.Bind("Health Condition", "Left Arm Fill", 80,
                new ConfigDescription("Fill inside the arm on the left side of the screen, as a percentage of Fill Opacity. Changes live.",
                    new AcceptableValueRange<int>(0, 100)));
            shadowOpacityOption = Config.Bind("Health Condition", "Shadow Opacity", 0,
                new ConfigDescription("Strength of the separate soft shadow. 0% leaves the area outside the outline transparent.",
                    new AcceptableValueRange<int>(0, 100)));
            shadowSpreadOption = Config.Bind("Health Condition", "Shadow Spread", 100,
                new ConfigDescription("How far the shadow extends outward. 100% is the stock reach.",
                    new AcceptableValueRange<int>(25, 200)));

            harmony = new Harmony(Id);
            try
            {
                InstallPatch(harmony);
                instance = this;
                Config.SettingChanged += MarkSettingsDirty;
                Logger.LogInfo("Stock outline styles, fill opacity and shadow controls are available in F12.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                Logger.LogError("Could not install the raid health silhouette patch: " + error);
            }
        }

        internal static void InstallPatch(Harmony harmony)
        {
            if (typeof(CharacterHealthPanel).Module.ModuleVersionId != new Guid("cc2d80b0-6d5b-4cb1-a581-6d2cc901d4c7"))
                throw new NotSupportedException("The installed SPT client differs from the tested 40743 build.");

            var show = AccessTools.DeclaredMethod(typeof(CharacterHealthPanel), "Show", new[] { typeof(IHealthController) });
            if (show == null)
                throw new MissingMethodException(typeof(CharacterHealthPanel).FullName, "Show");
            var updatePart = AccessTools.DeclaredMethod(typeof(BodyPartImage), "Update", Type.EmptyTypes);
            if (updatePart == null)
                throw new MissingMethodException(typeof(BodyPartImage).FullName, "Update");

            harmony.Patch(show, postfix: new HarmonyMethod(typeof(Plugin), "OnPanelShown"));
            harmony.Patch(updatePart, postfix: new HarmonyMethod(typeof(Plugin), "OnPartUpdated"));
        }

        private static void OnPanelShown(CharacterHealthPanel __instance)
        {
            if (instance != null && __instance != null)
                instance.TrackPanel(__instance);
        }

        private static void OnPartUpdated(BodyPartImage __instance)
        {
            if (instance != null && __instance != null)
                instance.RefreshDamage(__instance._bodyPartImage);
        }

        private void RefreshDamage(Image image)
        {
            Layer layer;
            if (image == null || !bodyLayers.TryGetValue(image, out layer)) return;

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
            for (int index = panels.Count - 1; index >= 0; index--)
            {
                CharacterHealthPanel target;
                if (!panels[index].TryGetTarget(out target) || target == null)
                    panels.RemoveAt(index);
            }

            PanelState state;
            if (!states.TryGetValue(panel, out state))
            {
                state = new PanelState();
                states.Add(panel, state);
                panels.Add(new WeakReference<CharacterHealthPanel>(panel));
            }

            RefreshPanel(panel, state, enabledOption.Value, SelectedContour(), SelectedAppearance());
        }

        private void MarkSettingsDirty(object sender, SettingChangedEventArgs args)
        {
            Interlocked.Exchange(ref settingsDirty, 1);
        }

        private void Update()
        {
            if (Interlocked.Exchange(ref settingsDirty, 0) != 0)
                RefreshTrackedPanels(enabledOption.Value, SelectedContour(), SelectedAppearance());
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
            for (int index = panels.Count - 1; index >= 0; index--)
            {
                CharacterHealthPanel panel;
                if (!panels[index].TryGetTarget(out panel) || panel == null)
                {
                    panels.RemoveAt(index);
                    continue;
                }

                PanelState state;
                if (states.TryGetValue(panel, out state))
                    RefreshPanel(panel, state, enabled, contour, appearance);
            }
        }

        private void RefreshPanel(CharacterHealthPanel panel, PanelState state, bool enabled, Contour contour, Appearance appearance)
        {
            try
            {
                if (enabled && !(contour == Contour.StockEFT && appearance.IsStock))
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
            Logger.LogWarning("Could not update the raid health silhouette: " + error.Message);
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
                    return;

                Sprite active = image.overrideSprite;
                Layer existing = state.Layers == null ? null : state.Layers[index];
                if ((existing != null && (existing.Image != image || existing.Source != source)) ||
                    (active != source && (existing == null || active != existing.Applied)))
                    return;

                layers[index] = existing ?? new Layer(image, source, index);
                prior[index] = active;
            }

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
                bodyLayers.Remove(layer.Image);
                if (fillOpacity < 100) bodyLayers.Add(layer.Image, layer);
            }

            state.Layers = layers;
        }

        private void RestorePanel(PanelState state)
        {
            if (state.Layers == null)
                return;

            foreach (Layer layer in state.Layers)
            {
                if (layer.Image == null) continue;
                bodyLayers.Remove(layer.Image);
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
                variant = new BackgroundVariant(CreateVariant(source, output, ReferenceArt.Scale, true), output, appearance);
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
            if (sprite == null || sprite.name != SpriteNames[index] || sprite.packed || sprite.associatedAlphaSplitTexture != null)
                return null;

            Rect rect = sprite.rect;
            Texture2D texture = sprite.texture;
            return texture != null && texture.width == Widths[index] && texture.height == Heights[index] &&
                rect.x == 0 && rect.y == 0 && rect.width == Widths[index] && rect.height == Heights[index] ? sprite : null;
        }

        private static Sprite CreateVariant(Sprite source, Color32[] pixels, int scale, bool keepReadable)
        {
            Texture2D stock = source.texture;
            var texture = new Texture2D(stock.width * scale, stock.height * scale, TextureFormat.RGBA32, false,
                scale == 1 && !stock.isDataSRGB);
            Sprite sprite = null;
            try
            {
                texture.name = "Clean Health Condition / " + stock.name;
                texture.hideFlags = HideFlags.HideAndDontSave;
                texture.filterMode = scale == 1 ? stock.filterMode : FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.SetPixels32(pixels);
                texture.Apply(false, !keepReadable);
                Rect rect = source.rect;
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

        private void OnDestroy()
        {
            if (!ReferenceEquals(instance, this))
                return;

            Config.SettingChanged -= MarkSettingsDirty;
            harmony.UnpatchSelf();
            instance = null;
            RefreshTrackedPanels(false, Contour.Clean, default(Appearance));
            foreach (ContourArt art in contours.Values)
            {
                foreach (BackgroundVariant variant in art.Backgrounds.Values)
                    DestroyVariant(variant.Sprite);
            }
            foreach (NativeBodyFill fill in bodyFills.Values) fill.Destroy();
            bodyFills.Clear();
            contours.Clear();
            panels.Clear();
        }
    }
}
