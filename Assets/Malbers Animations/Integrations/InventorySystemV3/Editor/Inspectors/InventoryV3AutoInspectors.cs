using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    // UI Kit
    [CustomEditor(typeof(InventoryKitButton)), CanEditMultipleObjects] public sealed class InventoryKitButtonEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitCurrencyChip)), CanEditMultipleObjects] public sealed class InventoryKitCurrencyChipEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitDetail)), CanEditMultipleObjects] public sealed class InventoryKitDetailEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitFilterBar)), CanEditMultipleObjects] public sealed class InventoryKitFilterBarEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitModal)), CanEditMultipleObjects] public sealed class InventoryKitModalEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitRow)), CanEditMultipleObjects] public sealed class InventoryKitRowEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitScrollFollow)), CanEditMultipleObjects] public sealed class InventoryKitScrollFollowEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitSelectRelay)), CanEditMultipleObjects] public sealed class InventoryKitSelectRelayEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitSlot)), CanEditMultipleObjects] public sealed class InventoryKitSlotEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitStickScroll)), CanEditMultipleObjects] public sealed class InventoryKitStickScrollEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitTab)), CanEditMultipleObjects] public sealed class InventoryKitTabEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitToast)), CanEditMultipleObjects] public sealed class InventoryKitToastEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryKitWindow)), CanEditMultipleObjects] public sealed class InventoryKitWindowEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryPointerHoldRelay)), CanEditMultipleObjects] public sealed class InventoryPointerHoldRelayEditor : InventoryV3AutoInspector { }

    [CustomEditor(typeof(InventoryKitFacts)), CanEditMultipleObjects]
    public sealed class InventoryKitFactsEditor : InventoryV3AutoInspector
    {
        protected override string[] BuilderSet => new[] { "rowHeight", "fontSize", "labels", "values", "rows" };
    }

    [CustomEditor(typeof(InventoryKitStepper)), CanEditMultipleObjects]
    public sealed class InventoryKitStepperEditor : InventoryV3AutoInspector
    {
        protected override string[] BuilderSet => new[] { "minimum", "maximum", "step", "current" };
    }

    [CustomEditor(typeof(InventoryKitSegmented)), CanEditMultipleObjects]
    public sealed class InventoryKitSegmentedEditor : InventoryV3AutoInspector
    {
        protected override void DrawTab(int tab)
        {
            base.DrawTab(tab);
            int options = serializedObject.FindProperty("options").arraySize;
            int underlines = serializedObject.FindProperty("underlines").arraySize;
            if (tab == 0 && options != underlines)
                Warning($"Options and Underlines should match: {options} options, {underlines} underlines.");
        }
    }

    // Screens
    [CustomEditor(typeof(InventoryBuybackScreen)), CanEditMultipleObjects] public sealed class InventoryBuybackScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryChestScreen)), CanEditMultipleObjects] public sealed class InventoryChestScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryDeveloperScreen)), CanEditMultipleObjects] public sealed class InventoryDeveloperScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryFeatureIndexScreen)), CanEditMultipleObjects] public sealed class InventoryFeatureIndexScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryEffectsCodexScreen)), CanEditMultipleObjects] public sealed class InventoryEffectsCodexScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryCodexRowFocus)), CanEditMultipleObjects] public sealed class InventoryCodexRowFocusEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryFloatingCurrencyText)), CanEditMultipleObjects] public sealed class InventoryFloatingCurrencyTextEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryHotbarScreen)), CanEditMultipleObjects] public sealed class InventoryHotbarScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryHudCapacityBanner)), CanEditMultipleObjects] public sealed class InventoryHudCapacityBannerEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryHudLayout)), CanEditMultipleObjects] public sealed class InventoryHudLayoutEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryHudWalletChip)), CanEditMultipleObjects] public sealed class InventoryHudWalletChipEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryAmmoCounter)), CanEditMultipleObjects] public sealed class InventoryAmmoCounterEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryAmmoType)), CanEditMultipleObjects] public sealed class InventoryAmmoTypeEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryLoadoutScreen)), CanEditMultipleObjects] public sealed class InventoryLoadoutScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryLockScreen)), CanEditMultipleObjects] public sealed class InventoryLockScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryLootScreen)), CanEditMultipleObjects] public sealed class InventoryLootScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryMainWindowScreen)), CanEditMultipleObjects] public sealed class InventoryMainWindowScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryNotificationsScreen)), CanEditMultipleObjects] public sealed class InventoryNotificationsScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventorySellScreen)), CanEditMultipleObjects] public sealed class InventorySellScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryShopScreen)), CanEditMultipleObjects] public sealed class InventoryShopScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventorySplitScreen)), CanEditMultipleObjects] public sealed class InventorySplitScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryStatusChip)), CanEditMultipleObjects] public sealed class InventoryStatusChipEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryStatusHud)), CanEditMultipleObjects] public sealed class InventoryStatusHudEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryStatusScreenEffects)), CanEditMultipleObjects] public sealed class InventoryStatusScreenEffectsEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryStatusWorldDisplay)), CanEditMultipleObjects] public sealed class InventoryStatusWorldDisplayEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryVendorDialogueScreen)), CanEditMultipleObjects] public sealed class InventoryVendorDialogueScreenEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryWorldPromptCard)), CanEditMultipleObjects] public sealed class InventoryWorldPromptCardEditor : InventoryV3AutoInspector { }

    [CustomEditor(typeof(InventoryChestCell)), CanEditMultipleObjects]
    public sealed class InventoryChestCellEditor : InventoryV3AutoInspector
    {
        protected override string[] BuilderSet => new[] { "index" };
    }

    [CustomEditor(typeof(InventoryControlsScreen)), CanEditMultipleObjects]
    public sealed class InventoryControlsScreenEditor : InventoryV3AutoInspector
    {
        protected override void DrawTab(int tab)
        {
            base.DrawTab(tab);
            if (tab == 0 && serializedObject.FindProperty("standalone").boolValue
                && serializedObject.FindProperty("input").objectReferenceValue == null
                && ((Component)target).GetComponentInParent<InventoryInputRouter>(true) == null
                && Object.FindAnyObjectByType<InventoryInputRouter>() == null)
                Warning("Standalone needs an Input Router. None is set or in the scene, so this panel can't take commands.");
        }
    }

    [CustomEditor(typeof(InventoryWalletScreen)), CanEditMultipleObjects]
    public sealed class InventoryWalletScreenEditor : InventoryV3AutoInspector
    {
        private static readonly string[] CardLists = { "cardStripes", "cardNames", "cardBalances", "cardFills", "cardCaps" };

        protected override void DrawTab(int tab)
        {
            base.DrawTab(tab);
            if (tab != 0) return;
            int cards = serializedObject.FindProperty("cards").arraySize;
            foreach (string list in CardLists)
            {
                if (serializedObject.FindProperty(list).arraySize == cards) continue;
                Warning($"The card lists should all have {cards} entries, one per card.");
                return;
            }
        }
    }

    // Station
    [CustomEditor(typeof(InventoryStationLineRow)), CanEditMultipleObjects] public sealed class InventoryStationLineRowEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryStationQueueRow)), CanEditMultipleObjects] public sealed class InventoryStationQueueRowEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryStationRecipeRow)), CanEditMultipleObjects] public sealed class InventoryStationRecipeRowEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryStationWindowController)), CanEditMultipleObjects] public sealed class InventoryStationWindowControllerEditor : InventoryV3AutoInspector { }

    [CustomEditor(typeof(InventoryStationWindowView)), CanEditMultipleObjects]
    public sealed class InventoryStationWindowViewEditor : InventoryV3AutoInspector
    {
        protected override void DrawTab(int tab)
        {
            base.DrawTab(tab);
            if (tab == 0 && !((InventoryStationWindowView)target).IsBuilt)
                Warning("Not built: Window, List Content and Craft Button must be set. Rebuild the station window prefab.");
        }
    }

    // Small UI
    [CustomEditor(typeof(InventorySlotView)), CanEditMultipleObjects] public sealed class InventorySlotViewEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(HotbarSlotView)), CanEditMultipleObjects] public sealed class HotbarSlotViewEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryWorldPromptLabel)), CanEditMultipleObjects] public sealed class InventoryWorldPromptLabelEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryFocusFrame)), CanEditMultipleObjects] public sealed class InventoryFocusFrameEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryDiamondTrail)), CanEditMultipleObjects] public sealed class InventoryDiamondTrailEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryTallyPill)), CanEditMultipleObjects] public sealed class InventoryTallyPillEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryButtonTheme)), CanEditMultipleObjects] public sealed class InventoryButtonThemeEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryInstanceStats)), CanEditMultipleObjects] public sealed class InventoryInstanceStatsEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryStationQueueWidget)), CanEditMultipleObjects] public sealed class InventoryStationQueueWidgetEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryControllerActionHint)), CanEditMultipleObjects] public sealed class InventoryControllerActionHintEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryDragGhost)), CanEditMultipleObjects] public sealed class InventoryDragGhostEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryDragPageFlip)), CanEditMultipleObjects] public sealed class InventoryDragPageFlipEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryUIAnchor)), CanEditMultipleObjects] public sealed class InventoryUIAnchorEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryUIFeedback)), CanEditMultipleObjects] public sealed class InventoryUIFeedbackEditor : InventoryV3AutoInspector { }

    // Runtime helpers
    [CustomEditor(typeof(InventoryLootBeacon)), CanEditMultipleObjects] public sealed class InventoryLootBeaconEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryLootBurst)), CanEditMultipleObjects] public sealed class InventoryLootBurstEditor : InventoryV3AutoInspector { }
    // Item actions
    [CustomEditor(typeof(InventoryItemUsedListener)), CanEditMultipleObjects] public sealed class InventoryItemUsedListenerEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryTeleportPoint)), CanEditMultipleObjects] public sealed class InventoryTeleportPointEditor : InventoryV3AutoInspector { }
    // Tooltips
    [CustomEditor(typeof(InventoryTooltip)), CanEditMultipleObjects]
    public sealed class InventoryTooltipEditor : InventoryV3AutoInspector
    {
        public const string EmptyTooltip = "INV3-UI-001";
        public const string NoPresenter = "INV3-UI-002";

        // Health: a tooltip with nothing to say, and a scene with no inventory canvas to show it.
        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var issues = new System.Collections.Generic.List<InventoryV3ValidationIssue>();
            if (value is InventoryTooltip tooltip)
            {
                if (string.IsNullOrWhiteSpace(tooltip.Title) && string.IsNullOrWhiteSpace(tooltip.Text) && tooltip.GetComponent<IInventoryTooltipSource>() == null)
                    issues.Add(new InventoryV3ValidationIssue(EmptyTooltip, InventoryV3IssueSeverity.Warning,
                        "This tooltip has no title or text, so nothing shows. Type a title, or add a component that implements IInventoryTooltipSource.", tooltip));
                if (tooltip.gameObject.scene.IsValid() && Object.FindAnyObjectByType<InventoryV3Controller>(FindObjectsInactive.Include) == null)
                    issues.Add(new InventoryV3ValidationIssue(NoPresenter, InventoryV3IssueSeverity.Recommendation,
                        "Tooltips are shown by the Inventory V3 canvas, and there is none in the open scenes yet.", tooltip));
            }
            return new InventoryV3ValidationResult(issues);
        }
    }
    [CustomEditor(typeof(InventoryTooltipTrigger)), CanEditMultipleObjects] public sealed class InventoryTooltipTriggerEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryTooltipPresenter)), CanEditMultipleObjects] public sealed class InventoryTooltipPresenterEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryTooltipView)), CanEditMultipleObjects] public sealed class InventoryTooltipViewEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryHudPointerSurface)), CanEditMultipleObjects] public sealed class InventoryHudPointerSurfaceEditor : InventoryV3AutoInspector { }

    // ─── Upgrade popups ───
    [CustomEditor(typeof(InventoryUpgradePopupPresenter)), CanEditMultipleObjects] public sealed class InventoryUpgradePopupPresenterEditor : InventoryV3AutoInspector { }
    [CustomEditor(typeof(InventoryUpgradePopupView)), CanEditMultipleObjects] public sealed class InventoryUpgradePopupViewEditor : InventoryV3AutoInspector { }
}
