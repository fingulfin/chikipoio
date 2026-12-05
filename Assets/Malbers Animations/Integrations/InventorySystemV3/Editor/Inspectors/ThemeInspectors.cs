using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryUITheme)), CanEditMultipleObjects]
    public sealed class InventoryUIThemeEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "Colours", "Buttons & Slots", "Type & Shapes", "Focus & Motion", "Tooltips", "Popups" };

        protected override string Description => "Inventory Theme: every colour, font and shape of the UI";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        // The shipped-theme box, the live preview and the Apply row sit above the tab strip, so they show on every tab.
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            InventoryV3InspectorStyle.DrawDescription(Description);
            foreach (Object value in targets)
                foreach (InventoryV3ValidationIssue issue in Validate(value).Issues)
                    EditorGUILayout.HelpBox(issue.Message, issue.Severity == InventoryV3IssueSeverity.Error ? MessageType.Error
                        : issue.Severity == InventoryV3IssueSeverity.Warning ? MessageType.Warning : MessageType.Info);

            DrawHeader((InventoryUITheme)target);

            int tab = Mathf.Clamp(SelectedTab, 0, tabs.Length - 1);
            int chosen = InventoryV3InspectorStyle.Tabs(tab, tabs);
            if (chosen != tab) SelectedTab = tab = chosen;
            DrawTab(tab);
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawHeader(InventoryUITheme theme)
        {
            if (Single && InventoryV3ThemeAssets.IsShipped(theme))
            {
                Group(() =>
                {
                    EditorGUILayout.HelpBox("This theme ships with Inventory V3 and may be restored by updates. Make your own copy and change that.", MessageType.Info);
                    if (GUILayout.Button("Make my own copy"))
                    {
                        InventoryUITheme copy = InventoryV3ThemeAssets.Duplicate(theme, "Assets", InventoryV3ThemeAssets.DefaultUserThemeName);
                        if (copy != null) Selection.activeObject = copy;
                        GUIUtility.ExitGUI();
                    }
                });
            }

            if (Single) Group(() => DrawPreview(theme));
            Tools(
                ("Apply to UI", true, () =>
                {
                    InventoryThemeScope scope = InventoryV3ThemeAssets.FindSceneScope();
                    string report = scope != null ? InventoryV3ThemeAssets.ApplyToUI(scope, theme)
                        : InventoryV3ThemeAssets.ApplyToPrefabAsset(InventoryV3ProductionUIv2Setup.V2Path, theme);
                    Debug.Log("[Inventory V3] " + report);
                }),
                ("Open Themes page", true, () => InventoryV3HelperWindow.OpenThemes()));
        }

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    Roles("Surfaces", InventoryThemeColor.Window, InventoryThemeColor.Surface, InventoryThemeColor.SurfaceRaised, InventoryThemeColor.EmptyCell,
                        InventoryThemeColor.Rule, InventoryThemeColor.Dim, InventoryThemeColor.Shade);
                    Roles("Text", InventoryThemeColor.TextPrimary, InventoryThemeColor.TextSecondary, InventoryThemeColor.OnAccent);
                    Roles("Accents and states", InventoryThemeColor.Accent, InventoryThemeColor.Gain, InventoryThemeColor.Loss, InventoryThemeColor.Info,
                        InventoryThemeColor.Destructive, InventoryThemeColor.Enchant, InventoryThemeColor.GemFallback);
                    Roles("Rarity", InventoryThemeColor.RarityCommon, InventoryThemeColor.RarityUncommon, InventoryThemeColor.RarityRare,
                        InventoryThemeColor.RarityEpic, InventoryThemeColor.RarityLegendary);
                    Group("Item states", () => Fields("durabilityBanded", "durabilityLowColor", "durabilityMidColor", "durabilityHighColor",
                        "durabilityLowThreshold", "durabilityHighThreshold", "hotbarEquippedEdgeColor", "hotbarActiveEdgeColor",
                        "unavailableIconAlpha", "emptySlotAccentColor"));
                    if (Single) Info(ContrastSummary((InventoryUITheme)target));
                    break;
                case 1:
                    Group("Slots (original UI)", () => Fields("slotBackground", "selectionCorners", "emptySlotColor", "hoverSlotColor",
                        "selectedSlotColor", "disabledSlotColor"));
                    Group("Action buttons (original UI)", () => Fields("primaryButtonColors", "positiveButtonColors", "neutralButtonColors",
                        "destructiveButtonColors"));
                    break;
                case 2:
                    Group(() => Fields("fontAsset", "typeScale"));
                    Group(() => Fields("diamondFilled", "diamondOutline", "diamondDashed", "diamondCheck", "chevron", "dottedLine", "pill", "focusFrame"));
                    Group(() => Field("controlPromptSets"));
                    break;
                case 4:
                    Group(() =>
                    {
                        Fields("showTooltips", "tooltipDelay", "tooltipSwapWindow", "tooltipMaxWidth", "tooltipFooter");
                        Hint("Mouse and keyboard only: tooltips hide while a gamepad is in use. Hold More detail (Left Alt by default) for the extended version.");
                    });
                    Group("Show tooltips for", () => Fields("tooltipItems", "tooltipStatusEffects", "tooltipPrices", "tooltipCrafting",
                        "tooltipActions", "tooltipEquipment", "tooltipCapacity", "tooltipHotbar", "tooltipSmallIcons"));
                    break;
                case 5:
                    Group(() =>
                    {
                        Fields("showUpgradePopups", "upgradePopupFailures", "upgradePopupInputLock", "upgradePopupAutoClose", "upgradePopupMaxQueue");
                        Hint("A popup after enhancing, enchanting, socketing or crafting, closed with Dismiss. Switched off, a notification is shown instead. " +
                             "Its sound is the Upgrades category's, in the Notification Styles.");
                    });
                    Group("Show popups for", () => Fields("upgradePopupEnhance", "upgradePopupEnchant", "upgradePopupSocket", "upgradePopupCraft"));
                    break;
                default:
                    Group(() => Fields("focusFrameColor", "focusFrameThickness", "focusFramePadding", "focusPulseSpeed", "focusPulseMinimumAlpha"));
                    Group(() =>
                    {
                        Fields("reduceMotion", "reduceScreenEffects", "toastSlideSeconds", "hotbarLift");
                        if (serializedObject.FindProperty("reduceMotion").boolValue) Hint("Reduce Motion is on: slides and lifts are off.");
                    });
                    break;
            }
        }

        private void Roles(string title, params InventoryThemeColor[] roles) => Group(title, () =>
        {
            foreach (InventoryThemeColor role in roles)
            {
                string property = InventoryV3SampleThemes.PropertyOf(role);
                if (property != null) Field(property, InventoryThemeColors.DisplayName(role));
            }
        });

        private static string ContrastSummary(InventoryUITheme theme)
        {
            var results = InventoryThemeContrast.Check(theme);
            int passing = results.Count(result => result.Passes);
            return $"{passing} of {results.Count} contrast checks pass (WCAG AA).";
        }

        // A small mock of the production UI drawn with the theme's colours: a window, rows, slots, and buttons.
        private static void DrawPreview(InventoryUITheme theme)
        {
            Rect area = GUILayoutUtility.GetRect(10f, 150f, GUILayout.ExpandWidth(true));
            area = new Rect(area.x, area.y + 2f, area.width, area.height - 4f);
            EditorGUI.DrawRect(area, theme.GetColor(InventoryThemeColor.Window));
            var title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
            title.normal.textColor = theme.AccentColor;
            GUI.Label(new Rect(area.x + 10f, area.y + 6f, 200f, 18f), "Inventory", title);
            EditorGUI.DrawRect(new Rect(area.x, area.y + 28f, area.width, 1f), Over(theme.RuleColor, theme.WindowColor));

            float rowWidth = Mathf.Max(120f, area.width * 0.55f - 20f);
            DrawRow(theme, new Rect(area.x + 10f, area.y + 36f, rowWidth, 30f), "Iron Sword", "Weapon · Rare", InventoryThemeColor.RarityRare, false, false);
            DrawRow(theme, new Rect(area.x + 10f, area.y + 70f, rowWidth, 30f), "Hearty Stew", "Food · Common", InventoryThemeColor.RarityCommon, true, false);
            DrawRow(theme, new Rect(area.x + 10f, area.y + 104f, rowWidth, 30f), "Ember Charm", "Not enough gold", InventoryThemeColor.RarityLegendary, false, true);

            float slotsX = area.x + rowWidth + 24f;
            InventoryThemeColor[] rarities = { InventoryThemeColor.RarityCommon, InventoryThemeColor.RarityUncommon, InventoryThemeColor.RarityEpic };
            for (int i = 0; i < 3; i++)
            {
                var cell = new Rect(slotsX + i * 40f, area.y + 36f, 36f, 36f);
                EditorGUI.DrawRect(cell, theme.GetColor(i == 2 ? InventoryThemeColor.EmptyCell : InventoryThemeColor.Surface));
                if (i < 2) EditorGUI.DrawRect(new Rect(cell.x, cell.y + 4f, 3f, cell.height - 8f), theme.GetColor(rarities[i]));
                if (i == 0) Outline(cell, theme.AccentColor);
            }
            DrawButton(new Rect(slotsX, area.y + 82f, 76f, 22f), "Use", theme.AccentColor, theme.OnAccentTextColor);
            DrawButton(new Rect(slotsX + 80f, area.y + 82f, 64f, 22f), "Drop", theme.SurfaceColor, Color.Lerp(theme.DestructiveColor, theme.TextPrimaryColor, 0.35f));
            var gain = new GUIStyle(EditorStyles.miniBoldLabel); gain.normal.textColor = theme.GainColor;
            var loss = new GUIStyle(EditorStyles.miniBoldLabel); loss.normal.textColor = theme.LossColor;
            GUI.Label(new Rect(slotsX, area.y + 110f, 70f, 16f), "+12 gold", gain);
            GUI.Label(new Rect(slotsX + 70f, area.y + 110f, 70f, 16f), "-3 dur", loss);
        }

        private static void DrawRow(InventoryUITheme theme, Rect rect, string name, string detail, InventoryThemeColor rarity, bool selected, bool warning)
        {
            EditorGUI.DrawRect(rect, theme.GetColor(selected ? InventoryThemeColor.SurfaceRaised : InventoryThemeColor.Surface));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y + 4f, 3f, rect.height - 8f), theme.GetColor(rarity));
            if (selected) Outline(rect, theme.AccentColor);
            var nameStyle = new GUIStyle(EditorStyles.miniBoldLabel); nameStyle.normal.textColor = theme.TextPrimaryColor;
            var detailStyle = new GUIStyle(EditorStyles.miniLabel);
            detailStyle.normal.textColor = warning ? theme.LossColor : theme.TextSecondaryColor;
            GUI.Label(new Rect(rect.x + 10f, rect.y + 1f, rect.width - 12f, 14f), name, nameStyle);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 14f, rect.width - 12f, 14f), detail, detailStyle);
        }

        private static void DrawButton(Rect rect, string text, Color fill, Color label)
        {
            EditorGUI.DrawRect(rect, fill);
            var style = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = label;
            GUI.Label(rect, text, style);
        }

        private static void Outline(Rect rect, Color color)
        {
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1.5f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1.5f, rect.width, 1.5f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1.5f, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - 1.5f, rect.y, 1.5f, rect.height), color);
        }

        private static Color Over(Color top, Color bottom) => Color.Lerp(bottom, new Color(top.r, top.g, top.b, 1f), top.a);
    }

    [CustomEditor(typeof(InventoryThemeScope)), CanEditMultipleObjects]
    public sealed class InventoryThemeScopeEditor : InventoryV3Inspector
    {
        protected override string Description => "Applies one theme to every Inventory UI element below it";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Field("theme"));
            if (!Single) return;
            var scope = (InventoryThemeScope)target;
            Tools(
                ("Apply to UI", scope.Theme != null, () => Debug.Log("[Inventory V3] " + InventoryV3ThemeAssets.ApplyToUI(scope))),
                ("Open Themes page", true, () => InventoryV3HelperWindow.OpenThemes()));
        }
    }

    [CustomEditor(typeof(InventoryThemedColor)), CanEditMultipleObjects]
    public sealed class InventoryThemedColorEditor : InventoryV3Inspector
    {
        protected override string Description => "Colours this graphic from a theme colour role";

        protected override void DrawTab(int tab)
        {
            EditorGUI.BeginChangeCheck();
            Group(() => Fields("role", "overrideAlpha", "alpha", "mixWith", "mixAmount"));
            Group(() =>
            {
                Field("ignoreTheme");
                InventoryThemeScope scope = Single ? ((Component)target).GetComponentInParent<InventoryThemeScope>(true) : null;
                bool driven = scope != null && scope.Theme != null && !serializedObject.FindProperty("ignoreTheme").boolValue;
                DrivenField("theme", driven ? $"Set by the Theme Scope on '{scope.name}'." : null, driven);
            });
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                // Picking a role shows its colour at once; otherwise the graphic's colour is left for the theme to set.
                foreach (Object value in targets)
                {
                    var each = (InventoryThemedColor)value;
                    InventoryUITheme source = each.ResolveTheme();
                    if (source == null || each.Role == InventoryThemeColor.None || each.IgnoreTheme || each.Graphic == null) continue;
                    Undo.RecordObject(each.Graphic, "Theme colour");
                    each.Apply(source);
                    EditorUtility.SetDirty(each.Graphic);
                }
            }

            if (!Single) return;
            var themed = (InventoryThemedColor)target;
            InventoryUITheme theme = themed.ResolveTheme();
            if (theme == null)
                Info("No theme: put this under an Inventory Theme Scope or assign a Theme.");
            else if (themed.Role != InventoryThemeColor.None && !themed.IgnoreTheme)
                Group(() =>
                {
                    Rect swatch = GUILayoutUtility.GetRect(10f, 16f, GUILayout.ExpandWidth(true));
                    EditorGUI.DrawRect(swatch, themed.Resolve(theme));
                    Hint(InventoryThemeColors.DisplayName(themed.Role) + " from " + theme.name);
                });
        }
    }
}
