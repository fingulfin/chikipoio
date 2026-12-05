using TMPro;
using UnityEngine;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>HUD banner shown while the player's inventory has no free slot.</summary>
    [InventoryDescription("HUD banner shown while the inventory is full", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryHudCapacityBanner : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text tally;

        public bool Showing => panel != null && panel.activeSelf;

        public void Configure(InventoryV3Controller player, GameObject banner, TMP_Text heading, TMP_Text count)
        {
            inventory = player;
            panel = banner;
            title = heading;
            tally = count;
        }

        private void Update()
        {
            InventoryContainer container = inventory != null ? inventory.Container : null;
            bool full = container != null && container.OccupiedSlotCount >= container.Capacity;
            if (panel != null && panel.activeSelf != full) panel.SetActive(full);
            if (full && tally != null) tally.text = $"{container.OccupiedSlotCount} / {container.Capacity}";
        }

        public static InventoryHudCapacityBanner Build(RectTransform world, InventoryUITheme theme, InventoryV3Controller player)
        {
            RectTransform root = InventoryUIKit.Rect("Capacity Banner", world);
            InventoryUIKit.Stretch(root);
            RectTransform banner = InventoryUIKit.Rect("Banner", root);
            InventoryUIKit.Place(banner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(760f, 84f));
            InventoryUIKit.Panel(banner.gameObject, P.WithAlpha(P.Ink(theme), 0.95f), theme);
            RectTransform accent = InventoryUIKit.Rect("Accent", banner);
            InventoryUIKit.Anchor(accent, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));
            InventoryUIKit.Img(accent.gameObject, P.Loss(theme));
            TMP_Text heading = InventoryUIKit.Label(banner, "Title", "inventory-v3.capacity.full", "Inventory full", 22f, P.Text(theme), theme,
                TextAlignmentOptions.BottomLeft, true);
            InventoryUIKit.Anchor(heading.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(28f, 0f), new Vector2(-150f, -8f));
            TMP_Text body = InventoryUIKit.Label(banner, "Body", "inventory-v3.capacity.help", "Store, drop or sell an item to pick this up.",
                17f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            InventoryUIKit.Anchor(body.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(28f, 8f), new Vector2(-150f, 0f));
            TMP_Text count = InventoryUIKit.Text(banner, "Count", 20f, P.Loss(theme), theme, TextAlignmentOptions.MidlineRight, true);
            InventoryUIKit.Anchor(count.rectTransform, new Vector2(1f, 0f), Vector2.one, new Vector2(-140f, 0f), new Vector2(-24f, 0f));
            var component = root.gameObject.AddComponent<InventoryHudCapacityBanner>();
            component.Configure(player, banner.gameObject, heading, count);
            banner.gameObject.SetActive(false);
            return component;
        }
    }
}
