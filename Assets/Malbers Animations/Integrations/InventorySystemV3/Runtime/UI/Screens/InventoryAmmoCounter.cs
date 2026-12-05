using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// HUD ammo counter beside the hotbar: the ammo the drawn bow or gun fires, and how many are left (red at none). A
    /// weapon with a chamber shows "loaded / carried". It appears while a ranged weapon is drawn, or equipped when no
    /// character reports what is drawn, and never takes input.
    /// </summary>
    [InventoryDescription("HUD ammo counter shown while a bow or gun is drawn")]
    [DisallowMultipleComponent]
    public sealed class InventoryAmmoCounter : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text count;
        [SerializeField] private TMP_Text label;
        [Tooltip("Seconds to fade in or out.")]
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.2f;

        public const float Width = 190f;
        public const float Height = 76f;

        private InventoryItemDefinition shownAmmo;
        private int shownCount = -1;
        private int shownLoaded = -1;
        private bool shownEmpty;
        private bool visible;

        /// <summary>True while it is showing (a ranged weapon is drawn).</summary>
        public bool Visible => visible;
        /// <summary>The number it shows ("24", or "2 / 18" for a chamber).</summary>
        public string CountText => count != null ? count.text : string.Empty;
        /// <summary>The ammo name it shows.</summary>
        public string LabelText => label != null ? label.text : string.Empty;

        public void Configure(InventoryV3Controller bag, InventoryLoadoutController equipment, InventoryUITheme uiTheme,
            CanvasGroup fade, Image ammoIcon, TMP_Text countText, TMP_Text nameText)
        {
            inventory = bag;
            loadout = equipment;
            theme = uiTheme;
            group = fade;
            icon = ammoIcon;
            count = countText;
            label = nameText;
        }

        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            shownCount = -1; // redraw with the new colours
        }

        private void OnEnable()
        {
            if (group != null) group.alpha = 0f;
            visible = false;
            shownCount = -1;
        }

        private void LateUpdate()
        {
            Refresh();
            if (group == null) return;
            float target = visible ? 1f : 0f;
            if (!Mathf.Approximately(group.alpha, target))
                group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / fadeSeconds);
        }

        /// <summary>Reads the drawn weapon and its ammo, and redraws when anything changed.</summary>
        public void Refresh()
        {
            if (inventory == null || inventory.Container == null || loadout == null || loadout.Ammo == null)
            {
                visible = false;
                return;
            }

            InventoryItemDefinition weapon;
            int loaded = 0, chamber = 0;
            IInventoryRangedWeaponState state = InventoryRangedWeapons.For(inventory);
            if (state != null)
            {
                if (!state.TryGetDrawn(out weapon, out loaded, out chamber)) weapon = null;
            }
            else weapon = loadout.EquippedRangedWeapon;

            visible = weapon != null && weapon.IsRangedWeapon;
            if (!visible) return;

            InventoryItemDefinition ammo = loadout.Ammo.GetActive(weapon.FiresAmmo);
            int carried = ammo != null ? inventory.Container.GetTotalQuantity(ammo.ItemId) : 0;
            int shownLoadedNow = chamber > 0 ? loaded : -1;
            bool empty = carried <= 0 && (chamber <= 0 || loaded <= 0);
            if (ammo == shownAmmo && carried == shownCount && shownLoadedNow == shownLoaded && empty == shownEmpty) return;

            shownAmmo = ammo;
            shownCount = carried;
            shownLoaded = shownLoadedNow;
            shownEmpty = empty;
            if (count != null)
            {
                count.text = chamber > 0 ? loaded + " / " + carried : carried.ToString();
                InventoryUIKit.SetColor(count, empty ? P.Loss(theme) : P.Text(theme));
            }
            if (label != null)
                label.text = ammo != null
                    ? ammo.DisplayName
                    : InventoryLocalization.Format("inventory-v3.ammo.none.title", "No {0}", weapon.FiresAmmo.PluralName.ToLowerInvariant());
            if (icon != null)
            {
                Sprite sprite = ammo != null && ammo.Icon != null ? ammo.Icon : weapon.FiresAmmo.Icon;
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }
        }

        /// <summary>Builds the counter to the left of the hotbar on a HUD layer.</summary>
        public static InventoryAmmoCounter Build(RectTransform hudLayer, InventoryUITheme theme, InventoryV3Controller inventory,
            InventoryLoadoutController loadout)
        {
            float hotbarWidth = InventoryHotbarHudBuilder.MaxCells * InventoryHotbarHudBuilder.CellSize +
                                (InventoryHotbarHudBuilder.MaxCells - 1) * InventoryHotbarHudBuilder.CellGap + InventoryHotbarHudBuilder.BarPadding * 2f;
            RectTransform root = InventoryUIKit.Rect("Ammo Counter", hudLayer);
            InventoryUIKit.Place(root, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-hotbarWidth * 0.5f - 16f, 40f),
                new Vector2(Width, Height + InventoryHotbarHudBuilder.BarPadding * 2f - 20f));
            InventoryUIKit.Panel(root.gameObject, P.WithAlpha(P.Ink(theme), 0.86f), theme);
            InventoryUIKit.Outline(root, "Border", P.Rule(theme), theme);
            var fade = root.gameObject.AddComponent<CanvasGroup>();
            fade.interactable = false;
            fade.blocksRaycasts = false;
            fade.alpha = 0f;

            RectTransform iconRect = InventoryUIKit.Rect("Icon", root);
            InventoryUIKit.Place(iconRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(48f, 48f));
            Image image = InventoryUIKit.Img(iconRect.gameObject, Color.white);
            image.preserveAspect = true;
            image.enabled = false;

            TMP_Text number = InventoryUIKit.Text(root, "Count", 30f, P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true);
            InventoryUIKit.Anchor(number.rectTransform, new Vector2(0f, 0.42f), Vector2.one, new Vector2(70f, 0f), new Vector2(-10f, -4f));
            TMP_Text name = InventoryUIKit.Truncate(InventoryUIKit.Text(root, "Name", 15f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft));
            InventoryUIKit.Anchor(name.rectTransform, Vector2.zero, new Vector2(1f, 0.42f), new Vector2(70f, 6f), new Vector2(-10f, 0f));

            var counter = root.gameObject.AddComponent<InventoryAmmoCounter>();
            counter.Configure(inventory, loadout, theme, fade, image, number, name);
            InventoryUIKit.Id(root, "hud.ammo-counter");
            return counter;
        }
    }
}
