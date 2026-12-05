using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Inventory themes (THEMES_PLAN.md, rows TH01–TH14): colour roles, themed graphics, the scope, the production prefab
    /// guard, rebuild safety, theme creation, contrast, and the sample themes.
    /// </summary>
    public sealed class InventoryThemeTests
    {
        private const string TempFolder = "Assets/InventoryV3ThemeTestTemp";
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
            if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
        }

        private static InventoryUITheme QuestForge => InventoryV3ThemeAssets.QuestForgeTheme;

        /// <summary>A copy of the QuestForge theme with every role set to its own unusual colour.</summary>
        private InventoryUITheme DistinctTheme()
        {
            InventoryUITheme theme = Object.Instantiate(QuestForge);
            created.Add(theme);
            int i = 0;
            foreach (InventoryThemeColor role in InventoryThemeColors.All)
            {
                i++;
                theme.SetColor(role, new Color((i * 53 % 251) / 255f, (i * 97 % 241) / 255f, (i * 29 % 233) / 255f,
                    role == InventoryThemeColor.Rule || role == InventoryThemeColor.Dim ? 0.5f : 1f));
            }
            return theme;
        }

        private static void AssertColor(Color actual, Color expected, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.004f), message + " (r)");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.004f), message + " (g)");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.004f), message + " (b)");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.004f), message + " (a)");
        }

        private static string PathOf(Transform root, Transform target)
        {
            var parts = new List<string>();
            for (Transform t = target; t != null && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        /// <summary>Every themed graphic under <paramref name="root"/> shows its role's colour for <paramref name="theme"/>.</summary>
        private static int AssertFollows(GameObject root, InventoryUITheme theme)
        {
            int checkedCount = 0;
            var wrong = new List<string>();
            foreach (InventoryThemedColor themed in root.GetComponentsInChildren<InventoryThemedColor>(true))
            {
                if (themed.Role == InventoryThemeColor.None || themed.IgnoreTheme || themed.Graphic == null) continue;
                checkedCount++;
                Color expected = themed.Resolve(theme), actual = themed.Graphic.color;
                if (Mathf.Abs(expected.r - actual.r) > 0.004f || Mathf.Abs(expected.g - actual.g) > 0.004f ||
                    Mathf.Abs(expected.b - actual.b) > 0.004f || Mathf.Abs(expected.a - actual.a) > 0.004f)
                    wrong.Add($"{PathOf(root.transform, themed.transform)} ({themed.Role})");
            }
            Assert.That(wrong, Is.Empty, "Themed graphics that did not follow the theme:\n" + string.Join("\n", wrong.Take(25)));
            return checkedCount;
        }

        // ─── TH01 roles ────────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Roles_EveryRoleReadsAndWritesItsOwnSetting()
        {
            InventoryUITheme theme = DistinctTheme();
            var seen = new HashSet<Color>();
            foreach (InventoryThemeColor role in InventoryThemeColors.All)
            {
                Assert.That(InventoryV3SampleThemes.PropertyOf(role), Is.Not.Null, role + " has a serialised field.");
                Assert.That(seen.Add(theme.GetColor(role)), Is.True, role + " reads a colour no other role reads.");
                Assert.That(InventoryThemeColors.DisplayName(role), Is.Not.EqualTo("None"));
                Assert.That(InventoryThemeColors.Group(role), Is.Not.Empty);
            }
            AssertColor(theme.GetColor(InventoryThemeColor.Accent), theme.AccentColor, "Accent maps to the accent setting");
            AssertColor(theme.GetColor(InventoryThemeColor.RarityEpic), theme.GetRarityColor(InventoryItemRarity.Epic), "Epic maps to rarity");
            AssertColor(theme.GetColor(InventoryThemeColor.Shade), theme.ShadeColor, "Shade has its own setting");
            Assert.That(Enum.GetValues(typeof(InventoryThemeColor)).Length, Is.EqualTo(InventoryThemeColors.All.Length + 1), "All lists every role.");
        }

        [Test]
        public void Roles_SetColorRaisesChangedAndChangesTheFingerprint()
        {
            InventoryUITheme theme = DistinctTheme();
            string before = theme.Fingerprint;
            int version = theme.Version;
            InventoryUITheme raised = null;
            Action<InventoryUITheme> handler = value => raised = value;
            InventoryUITheme.Changed += handler;
            try
            {
                theme.SetColor(InventoryThemeColor.Accent, Color.magenta);
            }
            finally
            {
                InventoryUITheme.Changed -= handler;
            }
            Assert.That(raised, Is.SameAs(theme));
            Assert.That(theme.Version, Is.GreaterThan(version));
            Assert.That(theme.Fingerprint, Is.Not.EqualTo(before));
            Assert.That(theme.Fingerprint, Is.EqualTo(theme.Fingerprint), "The fingerprint is stable while nothing changes.");
            Assert.That(Object.Instantiate(QuestForge).Fingerprint, Is.EqualTo(QuestForge.Fingerprint), "Equal themes have equal fingerprints.");
        }

        [Test]
        public void Palette_ValuesCarryTheirRoleOpacityAndBlend()
        {
            InventoryUITheme a = QuestForge, b = DistinctTheme();
            InventoryPaletteColor accent = P.Accent(a);
            Assert.That(accent.Role, Is.EqualTo(InventoryThemeColor.Accent));
            AssertColor(accent, a.AccentColor, "The value is the theme's colour");
            AssertColor(accent.Resolve(b), b.AccentColor, "It resolves for another theme");

            InventoryPaletteColor faded = P.WithAlpha(P.Ink(a), 0.4f);
            Assert.That(faded.Role, Is.EqualTo(InventoryThemeColor.Window));
            Assert.That(faded.Resolve(b).a, Is.EqualTo(0.4f).Within(0.001f), "The opacity is kept");

            InventoryPaletteColor mixed = P.Mix(P.Destructive(a), P.Text(a), 0.35f);
            AssertColor(mixed.Resolve(b), Color.Lerp(b.DestructiveColor, b.TextPrimaryColor, 0.35f), "Blends resolve both roles");
            AssertColor(P.Shade(a, 0.55f).Resolve(b), new Color(b.ShadeColor.r, b.ShadeColor.g, b.ShadeColor.b, 0.55f), "Shade overlays keep their opacity");
            Assert.That(((InventoryPaletteColor)Color.white).IsThemed, Is.False, "A plain colour has no role");
            Assert.That(P.Kind(a, InventoryNotificationKind.Error).Role, Is.EqualTo(InventoryThemeColor.Loss));
            Assert.That(P.Rarity(a, InventoryItemRarity.Legendary).Role, Is.EqualTo(InventoryThemeColor.RarityLegendary));
        }

        // ─── TH02 themed colour ────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void ThemedColor_AppliesRoleOpacityAndBlendAndSkipsWhenUnchanged()
        {
            var go = new GameObject("Themed", typeof(RectTransform), typeof(Image));
            created.Add(go);
            var themed = go.AddComponent<InventoryThemedColor>();
            InventoryUITheme theme = DistinctTheme();
            themed.Configure(P.WithAlpha(P.Gain(QuestForge), 0.3f));
            Assert.That(themed.Apply(theme), Is.True);
            AssertColor(go.GetComponent<Image>().color, new Color(theme.GainColor.r, theme.GainColor.g, theme.GainColor.b, 0.3f), "Role at the stored opacity");
            Assert.That(themed.Apply(theme), Is.False, "Nothing changes the second time.");

            themed.Configure(InventoryThemeColor.None);
            go.GetComponent<Image>().color = Color.cyan;
            Assert.That(themed.Apply(theme), Is.False, "No role leaves the colour alone.");
            Assert.That(go.GetComponent<Image>().color, Is.EqualTo(Color.cyan));
        }

        [Test]
        public void KitFactories_TagWhatTheyBuildAndPlainColoursStayUntagged()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            created.Add(root);
            Image panel = InventoryUIKit.Panel(InventoryUIKit.Rect("Panel", root.transform).gameObject, P.Slate(QuestForge), QuestForge);
            TMP_Text label = InventoryUIKit.Text(root.transform, "Label", 20f, P.Muted(QuestForge), QuestForge);
            Image icon = InventoryUIKit.Img(InventoryUIKit.Rect("Icon", root.transform).gameObject, Color.white);
            Assert.That(panel.GetComponent<InventoryThemedColor>().Role, Is.EqualTo(InventoryThemeColor.Surface));
            Assert.That(label.GetComponent<InventoryThemedColor>().Role, Is.EqualTo(InventoryThemeColor.TextSecondary));
            Assert.That(icon.GetComponent<InventoryThemedColor>(), Is.Null, "White icon tints are not themed.");

            InventoryUIKit.SetColor(label, P.Accent(QuestForge));
            Assert.That(label.GetComponent<InventoryThemedColor>().Role, Is.EqualTo(InventoryThemeColor.Accent), "State changes keep the role current.");
            InventoryUIKit.SetColor(label, Color.red);
            Assert.That(label.GetComponent<InventoryThemedColor>().Role, Is.EqualTo(InventoryThemeColor.None), "A plain colour clears the role.");
        }

        // ─── TH03, TH04 scope and themeable views ──────────────────────────────────────────────────────────────────

        [Test]
        public void Scope_RecoloursKitControlsAndTheirStateFromANewTheme()
        {
            var root = new GameObject("UI", typeof(RectTransform));
            created.Add(root);
            InventoryThemeScope scope = root.AddComponent<InventoryThemeScope>();
            scope.MarkApplied(QuestForge);
            InventoryKitWindow window = InventoryUIKit.Window(InventoryUIKit.Rect("Window", root.transform), QuestForge, null, "Test", new Vector2(800f, 600f));
            InventoryKitTab tab = InventoryUIKit.Tab(window, null, "Tab");
            window.SelectTab(0);
            InventoryKitSlot slot = InventoryUIKit.Slot(window.body, QuestForge, 96f);
            slot.Bind(new InventoryKitSlotData { occupied = true, rarity = InventoryItemRarity.Epic, quantity = 3, durability = 0.5f, equipped = true });
            slot.SetSelected(true);
            InventoryKitRow row = InventoryUIKit.ListRow(window.body, QuestForge, 80f, true, true, null, "Buy");
            row.Bind(null, P.Rarity(QuestForge, InventoryItemRarity.Rare), "Row", "Detail");
            row.SetSelected(true);
            row.SetChecked(true);
            row.SetSubtitleColor(P.Loss(QuestForge));
            InventoryKitButton primary = InventoryUIKit.Button(window.body, "Primary", null, "Use", InventoryKitButtonRole.Primary, QuestForge);
            InventoryKitButton destructive = InventoryUIKit.Button(window.body, "Drop", null, "Drop", InventoryKitButtonRole.Destructive, QuestForge);
            InventoryKitToast toast = InventoryUIKit.Toast(window.body, QuestForge);
            toast.Bind(InventoryNotificationKind.Error, null, "Title", "Body");

            InventoryUITheme next = DistinctTheme();
            InventoryThemeApplyReport report = scope.Apply(next);

            Assert.That(report.Graphics, Is.GreaterThan(30));
            Assert.That(report.Themeables, Is.GreaterThan(5));
            int count = AssertFollows(root, next);
            Assert.That(count, Is.EqualTo(report.Graphics));
            AssertColor(tab.label.color, next.TextPrimaryColor, "The selected tab stays selected");
            AssertColor(slot.background.color, next.SurfaceRaisedColor, "The selected slot stays lifted");
            AssertColor(slot.stripe.color, next.GetRarityColor(InventoryItemRarity.Epic), "Rarity follows");
            AssertColor(row.subtitle.color, next.LossColor, "A row's warning subtitle keeps its role");
            AssertColor(row.check.color, next.AccentColor, "A checked row stays checked");
            AssertColor(primary.background.color, next.AccentColor, "Primary buttons fill with the accent");
            AssertColor(primary.label.color, next.OnAccentTextColor, "Primary labels use text on accent");
            AssertColor(destructive.label.color, Color.Lerp(next.DestructiveColor, next.TextPrimaryColor, 0.35f), "Blends follow");
            AssertColor(toast.accent.color, next.LossColor, "Toasts keep their kind");
            Assert.That(primary.theme, Is.SameAs(next), "Views hold the new theme for later drawing.");
            Assert.That(scope.IsStale, Is.False);

            next.SetColor(InventoryThemeColor.Accent, new Color(0.1f, 0.9f, 0.2f, 1f));
            Assert.That(scope.IsStale, Is.True, "Editing the theme marks the UI stale.");
            scope.Apply();
            AssertColor(primary.background.color, new Color(0.1f, 0.9f, 0.2f, 1f), "Applying again follows the edit");

            scope.Apply(QuestForge);
            AssertFollows(root, QuestForge);
        }

        [Test]
        public void Scope_SwapsTheThemeFontOnTextThatUsedTheOldOne()
        {
            var root = new GameObject("UI", typeof(RectTransform));
            created.Add(root);
            InventoryThemeScope scope = root.AddComponent<InventoryThemeScope>();
            scope.MarkApplied(QuestForge);
            TMP_Text text = InventoryUIKit.Text(root.transform, "Text", 20f, P.Text(QuestForge), QuestForge);
            InventoryUITheme next = DistinctTheme();
            TMP_FontAsset other = TMP_Settings.defaultFontAsset;
            Assume.That(other, Is.Not.Null);
            Assume.That(other, Is.Not.SameAs(QuestForge.FontAsset));
            var so = new SerializedObject(next);
            so.FindProperty("fontAsset").objectReferenceValue = other;
            so.ApplyModifiedPropertiesWithoutUndo();
            InventoryThemeApplyReport report = scope.Apply(next);
            Assert.That(report.Fonts, Is.EqualTo(1));
            Assert.That(text.font, Is.SameAs(other));
        }

        [Test]
        public void EveryComponentThatHoldsAThemeTakesANewOne()
        {
            Assembly runtime = typeof(InventoryUITheme).Assembly;
            var missing = new List<string>();
            foreach (Type type in runtime.GetTypes().Where(type => typeof(MonoBehaviour).IsAssignableFrom(type)))
            {
                if (type == typeof(InventoryThemeScope) || type == typeof(InventoryThemedColor)) continue;
                bool holds = false;
                for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                    holds |= t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        .Any(field => field.FieldType == typeof(InventoryUITheme));
                if (holds && !typeof(IInventoryThemeable).IsAssignableFrom(type)) missing.Add(type.Name);
            }
            Assert.That(missing, Is.Empty, "These components hold a theme but cannot take a new one: " + string.Join(", ", missing));
        }

        // ─── TH05, TH06 production prefab ──────────────────────────────────────────────────────────────────────────

        [Test]
        public void ProductionPrefab_HasNoBakedThemeColours()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3ProductionUIv2Setup.V2Path);
            Assert.That(prefab, Is.Not.Null);
            InventoryThemeScope scope = prefab.GetComponentInChildren<InventoryThemeScope>(true);
            Assert.That(scope, Is.Not.Null, "The canvas owns one theme scope.");
            Assert.That(scope.Theme, Is.Not.Null);
            Assert.That(scope.GetComponent<Canvas>(), Is.Not.Null, "The scope sits on the canvas.");
            Assert.That(prefab.GetComponentsInChildren<InventoryThemeScope>(true).Length, Is.EqualTo(1));

            var baked = new List<string>();
            int themed = 0;
            foreach (Graphic graphic in prefab.GetComponentsInChildren<Graphic>(true))
            {
                InventoryThemedColor tag = graphic.GetComponent<InventoryThemedColor>();
                if (tag != null && tag.Role != InventoryThemeColor.None) { themed++; continue; }
                Color c = graphic.color;
                bool white = c.r > 0.999f && c.g > 0.999f && c.b > 0.999f;
                if (white || c.a < 0.001f) continue;
                baked.Add($"{PathOf(prefab.transform, graphic.transform)} #{ColorUtility.ToHtmlStringRGBA(c)}");
            }
            Assert.That(baked, Is.Empty, "Graphics with a colour but no theme role (build them with palette values):\n" + string.Join("\n", baked.Take(30)));
            Assert.That(themed, Is.GreaterThan(1000));
            AssertFollows(prefab, scope.Theme);
        }

        [Test]
        public void ProductionPrefab_FollowsAnotherThemeAndComesBackUnchanged()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3ProductionUIv2Setup.V2Path);
            try
            {
                InventoryThemeScope scope = root.GetComponentInChildren<InventoryThemeScope>(true);
                InventoryUITheme original = scope.Theme;
                Dictionary<Graphic, Color> before = root.GetComponentsInChildren<Graphic>(true).ToDictionary(g => g, g => g.color);

                InventoryUITheme next = DistinctTheme();
                InventoryThemeApplyReport report = scope.Apply(next);
                Assert.That(report.GraphicsChanged, Is.GreaterThan(1000), "Nearly every graphic changes colour.");
                AssertFollows(root, next);

                scope.Apply(original);
                var differ = before.Where(pair => pair.Key != null && pair.Key.color != pair.Value)
                    .Select(pair => $"{PathOf(root.transform, pair.Key.transform)} {pair.Value} -> {pair.Key.color}").ToList();
                Assert.That(differ, Is.Empty, "Switching back restores the built colours exactly:\n" + string.Join("\n", differ.Take(25)));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ─── TH07, TH08 rebuild and creation ───────────────────────────────────────────────────────────────────────

        [Test]
        public void EnsureTheme_NeverOverwritesAnExistingTheme()
        {
            InventoryUITheme theme = QuestForge;
            Color original = theme.AccentColor;
            var so = new SerializedObject(theme);
            try
            {
                so.FindProperty("accentColor").colorValue = Color.magenta;
                so.ApplyModifiedPropertiesWithoutUndo();
                InventoryV3QuestForgeThemeAssets.EnsureFontAsset(out TMP_FontAsset font);
                Assert.That(InventoryV3QuestForgeThemeAssets.EnsureTheme(font), Is.False);
                AssertColor(theme.AccentColor, Color.magenta, "A customer's edit survives EnsureTheme (and so every rebuild)");
            }
            finally
            {
                so.Update();
                so.FindProperty("accentColor").colorValue = original;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Assert.That(InventoryV3ThemeAssets.PrefabTheme(InventoryV3ProductionUIv2Setup.V2Path), Is.Not.Null, "The rebuild reads the prefab's theme.");
        }

        [Test]
        public void CreateMenuCopy_IsACompleteTheme()
        {
            AssetDatabase.CreateFolder("Assets", "InventoryV3ThemeTestTemp");
            InventoryUITheme copy = InventoryV3ThemeAssets.Duplicate(null, TempFolder, "Copy");
            Assert.That(copy, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(copy), Does.StartWith(TempFolder));
            Assert.That(copy.FontAsset, Is.SameAs(QuestForge.FontAsset));
            Assert.That(copy.SlotBackground, Is.Not.Null);
            Assert.That(copy.DiamondFilled, Is.Not.Null);
            Assert.That(copy.Pill, Is.Not.Null);
            Assert.That(copy.ControlPromptSets.Count, Is.EqualTo(QuestForge.ControlPromptSets.Count));
            Assert.That(copy.Fingerprint, Is.EqualTo(QuestForge.Fingerprint), "It starts with the QuestForge colours.");
            Assert.That(InventoryV3ThemeAssets.IsShipped(copy), Is.False, "Copies are the customer's own.");
            Assert.That(InventoryV3ThemeAssets.IsShipped(QuestForge), Is.True);
        }

        [Test]
        public void ThemeOwnedProperties_AreOnlyColoursOfThemedGraphics()
        {
            var go = new GameObject("Themed", typeof(RectTransform), typeof(Image));
            created.Add(go);
            Image image = go.GetComponent<Image>();
            Assert.That(InventoryV3ThemeAssets.IsThemeOwnedProperty(image, "m_Color"), Is.False, "Untagged graphics keep scene colours.");
            go.AddComponent<InventoryThemedColor>().Configure(InventoryThemeColor.Accent);
            Assert.That(InventoryV3ThemeAssets.IsThemeOwnedProperty(image, "m_Color.r"), Is.True);
            Assert.That(InventoryV3ThemeAssets.IsThemeOwnedProperty(image, "m_Sprite"), Is.False);
            var scopeObject = new GameObject("Scope");
            created.Add(scopeObject);
            InventoryThemeScope scope = scopeObject.AddComponent<InventoryThemeScope>();
            Assert.That(InventoryV3ThemeAssets.IsThemeOwnedProperty(scope, "appliedFingerprint"), Is.True);
            Assert.That(InventoryV3ThemeAssets.IsThemeOwnedProperty(scope, "theme"), Is.False, "A scene's own theme choice survives a rebuild.");
        }

        // ─── TH12, TH14 contrast and samples ───────────────────────────────────────────────────────────────────────

        [Test]
        public void Contrast_MatchesKnownRatios()
        {
            Assert.That(InventoryThemeContrast.Ratio(Color.black, Color.white), Is.EqualTo(21f).Within(0.01f));
            Assert.That(InventoryThemeContrast.Ratio(Color.white, Color.white), Is.EqualTo(1f).Within(0.001f));
            Assert.That(InventoryThemeContrast.Ratio(new Color(0.463f, 0.463f, 0.463f), Color.white), Is.EqualTo(4.54f).Within(0.05f), "#767676 on white");
            Assert.That(InventoryThemeContrast.Ratio(new Color(1f, 1f, 1f, 0f), Color.black), Is.EqualTo(1f).Within(0.001f), "A clear colour draws nothing");
            InventoryUITheme low = DistinctTheme();
            low.SetColor(InventoryThemeColor.TextPrimary, low.SurfaceColor);
            Assert.That(InventoryThemeContrast.Failures(low).Any(f => f.Pair.Foreground == InventoryThemeColor.TextPrimary), Is.True);
            Assert.That(InventoryV3PresentationValidationService.Validate(low).Issues
                .Any(issue => issue.Id == InventoryV3PresentationValidationService.ThemeContrast), Is.True, "The inspector reports it.");
        }

        [Test]
        public void ShippedThemes_AreCompleteAndReadable()
        {
            var themes = new List<InventoryUITheme> { QuestForge };
            themes.AddRange(InventoryV3SampleThemes.Names.Select(InventoryV3SampleThemes.Load));
            foreach (InventoryUITheme theme in themes)
            {
                Assert.That(theme, Is.Not.Null, "Run Maintenance > Build Sample Themes.");
                Assert.That(theme.FontAsset, Is.Not.Null, theme.name);
                Assert.That(theme.SlotBackground, Is.Not.Null, theme.name);
                Assert.That(theme.ControlPromptSets.Count, Is.GreaterThan(0), theme.name);
                Assert.That(InventoryThemeContrast.Failures(theme).Select(f => f.ToString()), Is.Empty, theme.name + " passes WCAG AA on every checked pair.");
                Assert.That(InventoryV3ThemeAssets.IsShipped(theme), Is.True);
            }
            Assert.That(themes.Select(theme => theme.Fingerprint).Distinct().Count(), Is.EqualTo(themes.Count), "Every sample looks different.");
            InventoryUITheme contrast = InventoryV3SampleThemes.Load(InventoryV3SampleThemes.HighContrast);
            Assert.That(InventoryThemeContrast.Check(contrast).Min(result => result.Ratio / result.Pair.Required), Is.GreaterThan(1.2f),
                "High Contrast clears every pair with room to spare.");
        }

        [Test]
        public void HelperThemesPage_RendersWithoutChangingAnything()
        {
            InventoryUITheme theme = QuestForge;
            string fingerprint = theme.Fingerprint;
            var frame = new InventoryV3HelperFrame(new UnityEngine.UIElements.VisualElement(), InventoryV3HelperWindow.CreatePages());
            frame.Select(InventoryV3ScreensPage.PageId, "themes");
            InventoryV3HelperPage page = frame.Find(InventoryV3ScreensPage.PageId);
            Assert.That(page.Root.contentContainer.childCount, Is.GreaterThan(3));
            Assert.That(theme.Fingerprint, Is.EqualTo(fingerprint));
        }
    }
}
