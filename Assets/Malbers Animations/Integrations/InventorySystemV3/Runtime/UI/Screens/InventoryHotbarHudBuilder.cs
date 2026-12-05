using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Builds the production UI (v2) hotbar: up to twelve cells along the bottom centre with key labels, and a page marker.
    /// The loadout controller shows as many cells as the capacity profile allows and pages beyond twelve. The hotbar has its
    /// own raycaster so items can be dragged onto it while the rest of the HUD ignores the pointer.
    /// </summary>
    public static class InventoryHotbarHudBuilder
    {
        public const int MaxCells = 12;
        public const float CellSize = 76f;
        public const float CellGap = 8f;
        public const float BarPadding = 10f;

        public static HotbarSlotView[] Build(RectTransform hudLayer, InventoryUITheme theme, out TMP_Text pageLabel, out RectTransform bar)
        {
            RectTransform root = InventoryUIKit.Rect("Hotbar", hudLayer);
            float width = MaxCells * CellSize + (MaxCells - 1) * CellGap + BarPadding * 2f;
            InventoryUIKit.Place(root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(width, CellSize + BarPadding * 2f));
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = InventoryUIKitLayers.HotbarOrder;
            root.gameObject.AddComponent<GraphicRaycaster>();
            InventoryUIKit.Panel(root.gameObject, P.WithAlpha(P.Ink(theme), 0.86f), theme);
            InventoryUIKit.Outline(root, "Border", P.Rule(theme), theme);
            InventoryUIKit.Id(root, InventoryUIIds.Hotbar);
            bar = root;

            var views = new HotbarSlotView[MaxCells];
            for (int i = 0; i < MaxCells; i++)
            {
                InventoryKitSlot cell = InventoryUIKit.Slot(root, theme, CellSize, "Hotbar Slot " + (i + 1), InventoryUIIds.HotbarSlot(i + 1));
                var rect = (RectTransform)cell.transform;
                InventoryUIKit.Place(rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(BarPadding + i * (CellSize + CellGap), 0f), new Vector2(CellSize, CellSize));
                views[i] = cell.gameObject.AddComponent<HotbarSlotView>();
                views[i].ConfigureKit(i, cell.GetComponent<Button>(), cell);
            }
            var group = root.gameObject.AddComponent<InventoryUINavigationGroup>();
            group.Configure(InventoryUINavigationLayout.HorizontalRow);

            pageLabel = InventoryUIKit.Text(root, "Page", 16f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft);
            pageLabel.fontStyle = FontStyles.Normal;
            InventoryUIKit.Place(pageLabel.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(80f, 30f));
            return views;
        }
    }

    /// <summary>Sorting orders shared by the production UI's layers.</summary>
    public static class InventoryUIKitLayers
    {
        public const int HudOrder = 10;
        public const int HotbarOrder = 15;
        public const int ScreenOrder = 20;
        public const int ModalOrder = 30;
        public const int ToastOrder = 40;
    }
}
