using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    public static partial class InventoryUIKit
    {
        /// <summary>
        /// The item detail panel, laid out top to bottom in a vertical stack so hidden sections close their gap. Fill it
        /// with <see cref="InventoryKitDetail.ShowItem"/> and then the section setters.
        /// </summary>
        public static InventoryKitDetail Detail(Transform parent, InventoryUITheme theme, float iconSize = 96f, string id = null)
        {
            RectTransform rect = Rect("Details", parent);
            Stretch(rect);
            VerticalLayoutGroup stack = Column(rect.gameObject, 16f);
            stack.childAlignment = TextAnchor.UpperLeft;
            var detail = rect.gameObject.AddComponent<InventoryKitDetail>();
            detail.theme = theme;
            if (!string.IsNullOrEmpty(id)) Id(detail, id);

            // Meta line: "Weapon · Rare" on the left, the equipped marker on the right.
            RectTransform metaRow = Rect("Meta", rect);
            Fixed(metaRow.gameObject, -1f, 28f);
            detail.meta = Text(metaRow, "Text", 19f, P.Muted(theme), theme);
            Stretch(detail.meta.rectTransform);
            detail.meta.richText = true;
            detail.mark = Text(metaRow, "Mark", 19f, P.Accent(theme), theme, TextAlignmentOptions.MidlineRight, true);
            Anchor(detail.mark.rectTransform, new Vector2(0.4f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
            detail.markDiamond = DiamondImage(metaRow, "Mark Diamond", InventoryThemeShape.DiamondFilled, P.Accent(theme), theme, 12f);
            detail.markDiamond.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            detail.markDiamond.enabled = false;

            // Title row: rarity-bordered icon, name, description.
            RectTransform titleRow = Rect("Title Row", rect);
            Fixed(titleRow.gameObject, -1f, iconSize + 8f);
            RectTransform frame = Rect("Icon Frame", titleRow);
            Place(frame, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));
            Panel(frame.gameObject, P.Lift(theme), theme);
            detail.iconFrame = Outline(frame, "Rarity", P.Muted(theme), theme);
            RectTransform icon = Rect("Icon", frame);
            Inset(icon, iconSize * 0.2f, iconSize * 0.2f, iconSize * 0.2f, iconSize * 0.2f);
            detail.icon = Img(icon.gameObject, Color.white);
            detail.icon.preserveAspect = true;
            detail.title = Truncate(Text(titleRow, "Name", Size(theme, s => s.heading) * 0.85f, P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true));
            Anchor(detail.title.rectTransform, new Vector2(0f, 0.4f), Vector2.one, new Vector2(iconSize + 26f, 0f), Vector2.zero);
            detail.description = Text(titleRow, "Description", 21f, P.Text(theme, 0.85f), theme, TextAlignmentOptions.TopLeft);
            Anchor(detail.description.rectTransform, Vector2.zero, new Vector2(1f, 0.4f), new Vector2(iconSize + 26f, 0f), new Vector2(0f, -4f));
            detail.description.textWrappingMode = TextWrappingModes.Normal;

            // Stat chips.
            detail.chipsRoot = Rect("Chips", rect);
            HorizontalLayoutGroup chips = Row(detail.chipsRoot.gameObject, 10f);
            chips.childControlWidth = true;
            Fixed(detail.chipsRoot.gameObject, -1f, 40f);

            // Durability.
            RectTransform durability = Rect("Durability", rect);
            Column(durability.gameObject, 8f);
            TMP_Text durabilityLabel = SectionLabel(durability, "inventory-v3.detail.durability", "Durability", theme, out detail.durabilityValue);
            RectTransform bar = Rect("Bar", durability);
            Fixed(bar.gameObject, -1f, 10f);
            Panel(bar.gameObject, P.Lift(theme), theme);
            RectTransform fill = Rect("Fill", bar);
            Stretch(fill);
            detail.durabilityFill = Img(fill.gameObject, P.Gain(theme));
            detail.durabilityRoot = durability.gameObject;

            // Modifications: enhancement track, sockets, enchantment.
            RectTransform mods = Rect("Modifications", rect);
            Column(mods.gameObject, 0f);
            SectionLabel(mods, "inventory-v3.detail.modifications", "Modifications", theme, out TMP_Text modsNote);
            modsNote.text = string.Empty;
            detail.enhancementRow = ModRow(mods, "inventory-v3.detail.enhancement", "Enhancement", theme, out TMP_Text enhancementValue, out RectTransform track);
            detail.enhancementValue = enhancementValue;
            detail.enhancementTrack = track;
            Row(track.gameObject, 7f);
            detail.socketsRow = ModRow(mods, "inventory-v3.detail.sockets", "Sockets", theme, out detail.sockets, out RectTransform socketTrack);
            detail.socketsTrack = socketTrack;
            Row(socketTrack.gameObject, 7f);
            detail.enchantmentRow = ModRow(mods, "inventory-v3.detail.enchantment", "Enchantment", theme, out detail.enchantment, out _);
            detail.modsRoot = mods.gameObject;

            // Stat breakdown table, straight under the chips so damage and the other totals are read first.
            detail.breakdown = Facts(rect, theme, 36f, 18f, "Breakdown");
            detail.PlaceBreakdownUnderChips();

            // Lock box for protected items.
            RectTransform lockBox = Rect("Lock", rect);
            Fixed(lockBox.gameObject, -1f, 58f);
            Panel(lockBox.gameObject, P.Slate(theme), theme);
            Image lockIcon = DiamondImage(lockBox, "Icon", InventoryThemeShape.DiamondDashed, P.Accent(theme), theme, 20f);
            Place(lockIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(20f, 20f));
            detail.lockText = Text(lockBox, "Text", 19f, P.Text(theme, 0.85f), theme);
            Inset(detail.lockText.rectTransform, 52f, 0f, 16f, 0f);
            detail.lockText.textWrappingMode = TextWrappingModes.Normal;
            detail.lockBox = lockBox.gameObject;

            // Empty state (outside the stack flow).
            RectTransform empty = Rect("Empty", rect);
            empty.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Stretch(empty);
            detail.emptyTitle = Text(empty, "Title", 42f, P.Text(theme), theme, TextAlignmentOptions.TopLeft, true);
            Anchor(detail.emptyTitle.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -100f), new Vector2(0f, -40f));
            detail.emptyText = Text(empty, "Text", 21f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            Anchor(detail.emptyText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -150f), new Vector2(0f, -106f));
            detail.emptyState = empty.gameObject;
            empty.gameObject.SetActive(false);
            return detail;
        }

        private static GameObject ModRow(Transform parent, string key, string fallback, InventoryUITheme theme, out TMP_Text value, out RectTransform middle)
        {
            RectTransform row = Rect(fallback, parent);
            Fixed(row.gameObject, -1f, 40f);
            Rule(row, theme, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f));
            TMP_Text label = Label(row, "Label", key, fallback, 19f, P.Muted(theme), theme);
            Anchor(label.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(160f, 0f));
            middle = Rect("Middle", row);
            Anchor(middle, Vector2.zero, Vector2.one, new Vector2(170f, 0f), new Vector2(-150f, 0f));
            value = Text(row, "Value", 19f, P.Text(theme), theme, TextAlignmentOptions.MidlineRight, true);
            Anchor(value.rectTransform, Vector2.zero, Vector2.one, new Vector2(170f, 0f), Vector2.zero);
            value.richText = true;
            if (fallback == "Enchantment")
            {
                // An enchantment's text can be a long sentence (spells): it wraps, and the detail panel grows the row to fit.
                value.textWrappingMode = TextWrappingModes.Normal;
                value.alignment = TextAlignmentOptions.TopRight;
                value.margin = new Vector4(0f, 9f, 0f, 9f);
                label.alignment = TextAlignmentOptions.TopLeft;
                label.margin = new Vector4(0f, 9f, 0f, 0f);
            }
            return row.gameObject;
        }
    }
}
