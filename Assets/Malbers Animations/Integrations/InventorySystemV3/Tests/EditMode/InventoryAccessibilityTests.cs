using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Contrast, reduced motion, and screen fit for the production UI.</summary>
    public sealed class InventoryAccessibilityTests
    {
        private static InventoryUITheme Theme => AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);

        private static float Luminance(Color c)
        {
            float Channel(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Channel(c.r) + 0.7152f * Channel(c.g) + 0.0722f * Channel(c.b);
        }

        // WCAG 2 contrast of a (possibly translucent) foreground drawn on an opaque background.
        private static float Contrast(Color foreground, Color background)
        {
            Color shown = Color.Lerp(background, new Color(foreground.r, foreground.g, foreground.b, 1f), foreground.a);
            float a = Luminance(shown) + 0.05f, b = Luminance(background) + 0.05f;
            return Mathf.Max(a, b) / Mathf.Min(a, b);
        }

        [Test]
        public void Palette_TextPairsMeetWcagAA()
        {
            InventoryUITheme theme = Theme;
            Assert.That(theme, Is.Not.Null);
            Assert.That(Contrast(P.Text(theme), P.Slate(theme)), Is.GreaterThanOrEqualTo(7f), "Parchment on Slate");
            Assert.That(Contrast(P.Accent(theme), P.Ink(theme)), Is.GreaterThanOrEqualTo(7f), "Gold on Ink");
            Assert.That(Contrast(P.Muted(theme), P.Ink(theme)), Is.GreaterThanOrEqualTo(4.5f), "Muted on Ink");
            Assert.That(Contrast(P.Muted(theme), P.Slate(theme)), Is.GreaterThanOrEqualTo(4.5f), "Muted on Slate");
            Assert.That(Contrast(P.OnAccent(theme), P.Accent(theme)), Is.GreaterThanOrEqualTo(4.5f), "Dark text on a gold button");
        }

        [Test]
        public void SelectedRows_KeepSecondaryTextReadableOnLift()
        {
            InventoryUITheme theme = Theme;
            var root = new GameObject("Rows", typeof(RectTransform));
            try
            {
                InventoryKitRow row = InventoryUIKit.ListRow(root.transform, theme);
                row.Bind(null, P.Muted(theme), "Iron Ore", "Common · 4 kg");
                row.SetSelected(true);
                Assert.That(Contrast(row.subtitle.color, P.Lift(theme)), Is.GreaterThanOrEqualTo(4.5f),
                    "Muted text on Lift is below 4.5:1, so a selected row lightens it.");
                row.SetSelected(false);
                Assert.That(row.subtitle.color, Is.EqualTo((Color)P.Muted(theme)), "Unselected rows return to muted text.");
                row.SetSubtitleColor(P.Loss(theme));
                row.SetSelected(true);
                Assert.That(row.subtitle.color, Is.EqualTo((Color)P.Loss(theme)), "A reason colour (for example Loss) is kept.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ReducedMotion_FollowsTheThemeOrTheGame()
        {
            bool forced = InventoryMotion.ForceReduced;
            try
            {
                InventoryMotion.ForceReduced = false;
                InventoryUITheme theme = ScriptableObject.CreateInstance<InventoryUITheme>();
                Assert.That(InventoryMotion.Reduced(theme), Is.EqualTo(theme.ReduceMotion));
                InventoryMotion.ForceReduced = true;
                Assert.That(InventoryMotion.Reduced(theme), Is.True, "A game's accessibility setting turns motion off.");
                Object.DestroyImmediate(theme);
            }
            finally { InventoryMotion.ForceReduced = forced; }
        }

        [Test]
        public void DemoCombat_UsesDamagePointsAndFrostbiteChillsAndSlows()
        {
            string data = InventoryV3QuestForgeThemeAssets.Root + "/Data/";
            foreach (string weapon in new[] { "IronSword", "HunterBow", "WoodcutterAxe" })
            {
                var item = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(data + "Items/" + weapon + ".asset");
                Assert.That(item.BaseStats.Summary(), Is.EqualTo("+10 damage"), weapon + " carries its damage as a base stat.");
                Assert.That(System.Linq.Enumerable.Count(item.GetActions(InventoryItemActionPhase.Equip), action => action != null && action.name == "EquipDamageBonus"), Is.Zero,
                    weapon + " no longer adds its damage twice through an equip action.");
            }

            var superItems = AssetDatabase.LoadAssetAtPath<MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemCatalog>(data + "InventoryV3SuperItemCatalog.asset");
            foreach (string id in new[] { "malbers.v3.demo.iron-sword", "malbers.v3.demo.hunter-bow", "malbers.v3.demo.woodcutter-axe" })
                Assert.That(superItems.Contains(id), Is.True, id + " is presented as a Super Item (Super Item replaces the Weapon Manager).");

            var ruby = AssetDatabase.LoadAssetAtPath<InventorySocketableDefinition>(data + "Socketables/RubySocketable.asset");
            Assert.That(ruby.Stats.Summary(), Is.EqualTo("+4 damage"));
            var frostbite = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(data + "Enchantments/FrostbiteEnchantment.asset");
            Assert.That(frostbite.Stats.Summary(), Is.EqualTo("+5 damage"));
            Assert.That(frostbite.HasOnHitEffects, Is.True);
            InventoryStatusEffectDefinition chilled = frostbite.OnHitEffects[0].effect;
            Assert.That(chilled.EffectId, Is.EqualTo(InventoryStatusEffectPresets.Id(InventoryStatusEffectPreset.Chilled)), "Frostbite hits apply Chilled.");
            StringAssert.Contains("40% slower", chilled.Summary);
            Assert.That(frostbite.EquippedEffect, Is.Not.Null, "Frost particles on the blade.");
            Assert.That(frostbite.EquippedEffect.GetComponentsInChildren<ParticleSystem>(true), Is.Not.Empty);
            Assert.That(chilled.AppliedEffect, Is.Not.Null, "A frost burst where the hit lands.");
            StringAssert.Contains("Chilled", frostbite.EffectSummary);
        }

        [Test]
        public void ProductionControls_CanBeClickedWithTheMouse()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3ProductionUIv2Setup.V2Path);
            try
            {
                var misses = new System.Collections.Generic.List<string>();
                foreach (Selectable control in root.GetComponentsInChildren<Selectable>(true))
                {
                    // A control needs a graphic that receives raycasts, on itself or inside it.
                    bool hit = false;
                    foreach (Graphic graphic in control.GetComponentsInChildren<Graphic>(true))
                        if (graphic.raycastTarget) { hit = true; break; }
                    if (!hit) misses.Add(control.transform.parent != null ? control.transform.parent.name + "/" + control.name : control.name);
                }
                Assert.That(misses, Is.Empty, "These controls cannot be clicked:\n" + string.Join("\n", misses));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void ProductionWindows_FitEveryTestedResolution()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3ProductionUIv2Setup.V2Path);
            try
            {
                CanvasScaler scaler = root.GetComponentInChildren<CanvasScaler>(true);
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Vector2[] resolutions =
                {
                    new Vector2(1280, 720), new Vector2(1920, 1080), new Vector2(2560, 1440), new Vector2(3440, 1440),
                    new Vector2(1280, 800), new Vector2(1024, 768)
                };
                foreach (Vector2 screen in resolutions)
                {
                    // CanvasScaler's Match Width Or Height maths.
                    float logWidth = Mathf.Log(screen.x / scaler.referenceResolution.x, 2f);
                    float logHeight = Mathf.Log(screen.y / scaler.referenceResolution.y, 2f);
                    float scale = Mathf.Pow(2f, Mathf.Lerp(logWidth, logHeight, scaler.matchWidthOrHeight));
                    Vector2 canvas = screen / scale;
                    Assert.That(canvas.x, Is.GreaterThanOrEqualTo(1600f), $"{screen.x}×{screen.y}: the 1600-unit chest window must fit.");
                    Assert.That(canvas.y, Is.GreaterThanOrEqualTo(860f), $"{screen.x}×{screen.y}: the 860-unit windows must fit.");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
