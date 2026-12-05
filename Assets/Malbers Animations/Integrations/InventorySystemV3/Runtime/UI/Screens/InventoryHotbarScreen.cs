using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) hotbar view (feature 10), a demo surface: the twelve hotbar slots with their item, count or
    /// equipped mark, key, and a Remove button. Items are assigned from the inventory window (drag, or Item actions).
    /// </summary>
    [InventoryDescription("Demo list of the hotbar slots", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryHotbarScreen : InventoryFeatureScreen
    {
        public const int HotbarFeatureIndex = 10;

        [SerializeField] private RectTransform list;
        private readonly List<InventoryKitRow> rows = new List<InventoryKitRow>();

        public override int FeatureIndex => HotbarFeatureIndex;
        // The first slot, so a pad always has somewhere to start (even with nothing assigned); Right reaches Remove.
        public override Selectable FirstSelectable => rows.Count > 0 ? rows[0].button : null;
        public IReadOnlyList<InventoryKitRow> Rows => rows;

        public override void Show()
        {
            base.Show();
            Refresh();
        }

        public override void Refresh()
        {
            InventoryLoadoutController loadout = features != null ? features.Loadout : null;
            if (loadout == null || loadout.Hotbar == null) return;
            HotbarBindings hotbar = loadout.Hotbar;
            while (rows.Count < hotbar.Capacity)
            {
                int index = rows.Count;
                InventoryKitRow row = InventoryUIKit.ListRow(list, theme, 64f, false, false, "inventory-v3.hotbar.remove", "Remove",
                    "hotbar.row." + (index + 1), "Slot " + (index + 1));
                row.action.ApplyRole(InventoryKitButtonRole.Secondary);
                row.action.button.onClick.AddListener(() =>
                {
                    features?.Loadout?.ClearHotbarSlot(index);
                    Refresh();
                });
                rows.Add(row);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                InventoryItemDefinition item = i < hotbar.Capacity ? hotbar.GetAssignment(i) : null;
                InventoryKitRow row = rows[i];
                string key = InventoryLocalization.Format("inventory-v3.hotbar.key", "Slot {0}", i + 1);
                if (item == null)
                {
                    row.Bind(null, Color.clear, InventoryLocalization.Get("inventory-v3.hotbar.empty", "Empty"), key);
                    row.SetDimmed(true);
                    row.SetTrailing(string.Empty);
                }
                else
                {
                    bool equipped = loadout.Equipment != null && loadout.Equipment.IsEquipped(item.ItemId);
                    int count = features.Inventory.Container.GetTotalQuantity(item.ItemId);
                    row.Bind(item.Icon, P.Rarity(theme, item.Rarity), item.DisplayName, key);
                    row.SetDimmed(count <= 0);
                    row.SetTrailing(equipped ? InventoryLocalization.Get("inventory-v3.hotbar.equipped", "Equipped") : $"×{count}",
                        equipped ? P.Accent(theme) : P.Text(theme));
                }
                row.action.Interactable = item != null;
            }
            // Up and Down move between slots; Right goes to a slot's Remove button when it has something to remove.
            for (int i = 0; i < rows.Count; i++)
            {
                Button remove = rows[i].action.button;
                bool removable = remove.interactable;
                rows[i].button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? rows[i - 1].button : null,
                    selectOnDown = i + 1 < rows.Count ? rows[i + 1].button : null,
                    selectOnRight = removable ? remove : null
                };
                remove.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? (rows[i - 1].action.button.interactable ? rows[i - 1].action.button : (Selectable)rows[i - 1].button) : null,
                    selectOnDown = i + 1 < rows.Count ? (rows[i + 1].action.button.interactable ? rows[i + 1].action.button : (Selectable)rows[i + 1].button) : null,
                    selectOnLeft = rows[i].button
                };
            }
        }

        public static InventoryHotbarScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Hotbar", layer);
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "inventory-v3.hotbar.title", "Hotbar", new Vector2(1000f, 860f), "hotbar.window");
            window.SetSubtitle(InventoryLocalization.Get("inventory-v3.hotbar.subtitle", "Assign from the inventory window"));
            var screen = root.gameObject.AddComponent<InventoryHotbarScreen>();
            screen.window = window;
            RectTransform listArea = InventoryUIKit.Rect("List", window.body);
            InventoryUIKit.Anchor(listArea, Vector2.zero, Vector2.one, new Vector2(34f, 20f), new Vector2(-34f, -20f));
            ScrollRect scroll = InventoryUIKit.ScrollArea(listArea, "Scroll", theme, out RectTransform content);
            InventoryUIKit.Stretch((RectTransform)scroll.transform);
            InventoryUIKit.Column(content.gameObject, 6f);
            screen.list = content;
            root.gameObject.SetActive(false);
            return screen;
        }
    }
}
