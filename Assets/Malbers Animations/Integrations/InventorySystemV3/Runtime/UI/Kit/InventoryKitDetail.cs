using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The item detail panel: meta line with an equipped marker, a rarity-bordered icon, name and description, stat chips,
    /// a durability bar, a modifications block (enhancement track, sockets, enchantment), a stat breakdown, and a lock box
    /// for protected items. Sections hide themselves when they have nothing to show.
    /// </summary>
    [InventoryDescription("Item details pane: title, chips, durability, upgrades, lock and empty state", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitDetail : MonoBehaviour, IInventoryThemeable
    {
        public TMP_Text meta;
        public TMP_Text mark;
        public Image markDiamond;
        public Image iconFrame;
        public Image icon;
        public TMP_Text title;
        public TMP_Text description;
        public RectTransform chipsRoot;
        [InventoryShowIf(nameof(chipsRoot))]
        public List<TMP_Text> chips = new List<TMP_Text>();
        public GameObject durabilityRoot;
        [InventoryShowIf(nameof(durabilityRoot))]
        public TMP_Text durabilityValue;
        [InventoryShowIf(nameof(durabilityRoot))]
        public Image durabilityFill;
        public GameObject modsRoot;
        [InventoryShowIf(nameof(enhancementRow))]
        public RectTransform enhancementTrack;
        [InventoryShowIf(nameof(enhancementRow))]
        public List<Image> enhancementDiamonds = new List<Image>();
        [InventoryShowIf(nameof(enhancementRow))]
        public TMP_Text enhancementValue;
        [InventoryShowIf(nameof(socketsRow))]
        public TMP_Text sockets;
        [InventoryShowIf(nameof(socketsRow))]
        public RectTransform socketsTrack;
        [InventoryShowIf(nameof(socketsRow))]
        public List<Image> socketDiamonds = new List<Image>();
        [InventoryShowIf(nameof(enchantmentRow))]
        public TMP_Text enchantment;
        public GameObject enhancementRow;
        public GameObject socketsRow;
        public GameObject enchantmentRow;
        public InventoryKitFacts breakdown;
        public GameObject lockBox;
        [InventoryShowIf(nameof(lockBox))]
        public TMP_Text lockText;
        public GameObject emptyState;
        [InventoryShowIf(nameof(emptyState))]
        public TMP_Text emptyTitle;
        [InventoryShowIf(nameof(emptyState))]
        public TMP_Text emptyText;
        public InventoryUITheme theme;

        private int chipsUsed;
        private const float ModRowHeight = 40f, EnchantmentPad = 9f;
        private float fittedWidth = -1f;
        private string fittedText;

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        /// <summary>Moves the stat breakdown up to just under the chips (older screens had it last, below the fold).</summary>
        public void PlaceBreakdownUnderChips()
        {
            if (breakdown == null || chipsRoot == null || breakdown.transform.parent != chipsRoot.parent) return;
            int target = chipsRoot.GetSiblingIndex() + 1;
            if (breakdown.transform.GetSiblingIndex() != target) breakdown.transform.SetSiblingIndex(target);
        }

        // A long enchantment (a spell's sentence) wraps under its name and the row grows to fit, instead of running over its
        // label. Set up here, not only when the panel is built, so panels already saved in prefabs get it too.
        private void FitEnchantment()
        {
            if (enchantment == null || enchantmentRow == null) return;
            var row = (RectTransform)enchantmentRow.transform;
            if (enchantment.textWrappingMode != TextWrappingModes.Normal)
            {
                enchantment.textWrappingMode = TextWrappingModes.Normal;
                enchantment.alignment = TextAlignmentOptions.TopRight;
                enchantment.margin = new Vector4(0f, EnchantmentPad, 0f, EnchantmentPad);
                Transform label = row.Find("Label");
                if (label != null && label.TryGetComponent(out TMP_Text labelText))
                {
                    labelText.alignment = TextAlignmentOptions.TopLeft;
                    labelText.margin = new Vector4(0f, EnchantmentPad, 0f, 0f);
                }
            }
            float width = enchantment.rectTransform.rect.width;
            if (width <= 1f) { fittedWidth = -1f; return; } // not laid out yet: LateUpdate fits it
            fittedWidth = width;
            fittedText = enchantment.text;
            float height = enchantment.GetPreferredValues(enchantment.text, width, 0f).y + EnchantmentPad * 2f;
            LayoutElement element = enchantmentRow.GetComponent<LayoutElement>();
            if (element == null) return;
            float wanted = Mathf.Max(ModRowHeight, Mathf.Ceil(height));
            if (Mathf.Approximately(element.preferredHeight, wanted)) return;
            element.minHeight = element.preferredHeight = wanted;
            LayoutRebuilder.MarkLayoutForRebuild(row);
        }

        // Refits the enchantment row once the panel has its width, or when the width changes (the window was resized).
        private void LateUpdate()
        {
            if (enchantment == null || enchantmentRow == null || !enchantmentRow.activeInHierarchy) return;
            float width = enchantment.rectTransform.rect.width;
            if (width > 1f && (!Mathf.Approximately(width, fittedWidth) || !ReferenceEquals(fittedText, enchantment.text))) FitEnchantment();
        }

        public void ShowEmpty(string heading, string text)
        {
            SetContentVisible(false);
            if (emptyState != null) emptyState.SetActive(true);
            if (emptyTitle != null) emptyTitle.text = heading;
            if (emptyText != null) emptyText.text = text;
        }

        public void ShowItem(InventoryItemDefinition item, string displayName, string metaText, string markText, bool marked)
        {
            if (emptyState != null) emptyState.SetActive(false);
            SetContentVisible(true);
            InventoryUIKit.SetColor(iconFrame, P.Rarity(theme, item != null ? item.Rarity : InventoryItemRarity.Common));
            if (icon != null)
            {
                icon.sprite = item != null ? item.Icon : null;
                icon.enabled = icon.sprite != null;
            }
            if (title != null) title.text = displayName;
            if (description != null) description.text = item != null ? item.Description : string.Empty;
            if (meta != null) meta.text = metaText;
            if (mark != null)
            {
                mark.gameObject.SetActive(!string.IsNullOrEmpty(markText));
                mark.text = markText;
                InventoryUIKit.SetColor(mark, marked ? P.Accent(theme) : P.Muted(theme));
            }
            if (markDiamond != null)
            {
                markDiamond.enabled = !string.IsNullOrEmpty(markText);
                markDiamond.sprite = InventoryUIKit.Diamond(theme, marked ? InventoryThemeShape.DiamondFilled : InventoryThemeShape.DiamondOutline);
                InventoryUIKit.SetColor(markDiamond, marked ? P.Accent(theme) : P.Muted(theme));
                // The diamond sits just left of the right-aligned marker text.
                float textWidth = mark != null ? mark.GetPreferredValues(markText ?? string.Empty).x : 0f;
                InventoryUIKit.Place(markDiamond.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-textWidth - 10f, 0f), new Vector2(12f, 12f));
            }
        }

        public void BeginChips() => chipsUsed = 0;

        /// <summary>Adds a "Label value" chip; the value is bold parchment.</summary>
        public void AddChip(string label, string value)
        {
            if (chipsRoot == null) return;
            if (chipsUsed >= chips.Count) chips.Add(InventoryUIKit.CreateChip(chipsRoot, theme));
            TMP_Text chip = chips[chipsUsed++];
            chip.transform.parent.gameObject.SetActive(true);
            chip.text = label + "  <b><color=#" + ColorUtility.ToHtmlStringRGB(P.Text(theme)) + ">" + value + "</color></b>";
        }

        public void EndChips()
        {
            for (int i = chipsUsed; i < chips.Count; i++) chips[i].transform.parent.gameObject.SetActive(false);
            if (chipsRoot != null) chipsRoot.gameObject.SetActive(chipsUsed > 0);
        }

        /// <summary>Shows durability, or hides the section when <paramref name="max"/> is zero.</summary>
        public void SetDurability(int current, int max, string caption)
        {
            if (durabilityRoot == null) return;
            durabilityRoot.SetActive(max > 0);
            if (max <= 0) return;
            float normalized = Mathf.Clamp01(current / (float)max);
            if (durabilityValue != null) durabilityValue.text = caption;
            if (durabilityFill != null)
            {
                durabilityFill.rectTransform.anchorMax = new Vector2(normalized, 1f);
                InventoryUIKit.SetColor(durabilityFill, P.Durability(theme, normalized));
            }
        }

        /// <summary>
        /// Shows forge work. <paramref name="maxLevel"/> of zero hides enhancement; <paramref name="socketColors"/> draws one
        /// diamond per socket (clear for empty) beside <paramref name="socketsText"/>.
        /// </summary>
        public void SetModifications(int level, int maxLevel, string socketsText, string enchantmentText, Color[] socketColors = null)
        {
            int socketCount = socketColors != null ? socketColors.Length : 0;
            while (socketDiamonds.Count < socketCount && socketsTrack != null)
                socketDiamonds.Add(InventoryUIKit.CreateSocketDiamond(socketsTrack, theme, 13f));
            for (int i = 0; i < socketDiamonds.Count; i++)
            {
                bool show = i < socketCount;
                socketDiamonds[i].gameObject.SetActive(show);
                if (!show) continue;
                bool filled = socketColors[i].a > 0f;
                socketDiamonds[i].sprite = InventoryUIKit.Diamond(theme, filled ? InventoryThemeShape.DiamondFilled : InventoryThemeShape.DiamondOutline);
                InventoryUIKit.SetColor(socketDiamonds[i], filled ? socketColors[i] : P.Muted(theme));
            }

            bool showEnhancement = maxLevel > 0;
            bool showSockets = !string.IsNullOrEmpty(socketsText);
            bool showEnchantment = !string.IsNullOrEmpty(enchantmentText);
            if (modsRoot != null) modsRoot.SetActive(showEnhancement || showSockets || showEnchantment);
            if (enhancementRow != null) enhancementRow.SetActive(showEnhancement);
            if (socketsRow != null) socketsRow.SetActive(showSockets);
            if (enchantmentRow != null) enchantmentRow.SetActive(showEnchantment);
            if (sockets != null) sockets.text = socketsText;
            if (enchantment != null) enchantment.text = enchantmentText;
            if (showEnchantment) FitEnchantment();
            if (!showEnhancement) return;
            if (enhancementValue != null) enhancementValue.text = level > 0 ? "+" + level : "None";
            while (enhancementDiamonds.Count < maxLevel && enhancementTrack != null)
                enhancementDiamonds.Add(InventoryUIKit.CreateSocketDiamond(enhancementTrack, theme, 12f));
            for (int i = 0; i < enhancementDiamonds.Count; i++)
            {
                Image diamond = enhancementDiamonds[i];
                bool show = i < maxLevel;
                diamond.gameObject.SetActive(show);
                if (!show) continue;
                bool filled = i < level;
                diamond.sprite = InventoryUIKit.Diamond(theme, filled ? InventoryThemeShape.DiamondFilled : InventoryThemeShape.DiamondOutline);
                InventoryUIKit.SetColor(diamond, filled ? P.Accent(theme) : P.Muted(theme));
            }
        }

        public void SetLock(string text)
        {
            if (lockBox != null) lockBox.SetActive(!string.IsNullOrEmpty(text));
            if (lockText != null) lockText.text = text;
        }

        private void SetContentVisible(bool visible)
        {
            foreach (Transform child in transform)
                if (emptyState == null || child.gameObject != emptyState) child.gameObject.SetActive(visible);
        }
    }
}
