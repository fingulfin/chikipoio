using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Everything a slot cell can show. Build one with <see cref="From"/> or fill it directly.</summary>
    public struct InventoryKitSlotData
    {
        public bool occupied;
        public Sprite icon;
        public InventoryItemRarity rarity;
        public int quantity;
        /// <summary>0 to 1, or negative when the item has no durability.</summary>
        public float durability;
        public bool equipped;
        public bool locked;
        public bool isNew;
        public bool broken;
        /// <summary>Assigned but unavailable (a depleted hotbar entry, or an item that cannot be used right now).</summary>
        public bool dimmed;
        public int enhancement;
        /// <summary>One entry per socket: the gem's colour, or clear for an empty socket. Null when the item has none.</summary>
        public Color[] sockets;
        public bool enchanted;
        public string keyLabel;

        public static InventoryKitSlotData Empty => new InventoryKitSlotData { durability = -1f };

        /// <summary>Maps an inventory slot, including forge modifications, to cell data.</summary>
        public static InventoryKitSlotData From(InventorySlotState state, bool equipped, InventoryUITheme theme,
            InventoryModificationCatalog catalog = null, bool isNew = false)
        {
            if (state == null || state.IsEmpty) return Empty;
            InventoryItemDefinition item = state.Definition;
            InventoryItemModifications mods = InventoryItemModifications.OrNone(state.Modifications);
            var data = new InventoryKitSlotData
            {
                occupied = true,
                icon = item.Icon,
                rarity = item.Rarity,
                quantity = state.Quantity,
                durability = item.UsesDurability && item.MaxDurability > 0 ? Mathf.Clamp01(state.Durability / (float)item.MaxDurability) : -1f,
                equipped = equipped,
                locked = IsProtected(item),
                isNew = isNew,
                broken = item.UsesDurability && item.MaxDurability > 0 && state.Durability <= 0,
                enhancement = mods.EnhancementLevel,
                enchanted = mods.HasEnchantment
            };
            if (item.SocketCount > 0)
            {
                data.sockets = new Color[item.SocketCount];
                for (int i = 0; i < data.sockets.Length; i++)
                {
                    string gem = i < mods.GemIds.Count ? mods.GemIds[i] : null;
                    data.sockets[i] = string.IsNullOrEmpty(gem) ? Color.clear : GemColor(gem, catalog, theme);
                }
            }
            return data;
        }

        /// <summary>An item that can be neither dropped, discarded, nor sold shows a lock.</summary>
        public static bool IsProtected(InventoryItemDefinition item) =>
            item != null && !item.Droppable && !item.Discardable && !item.Sellable;

        public static Color GemColor(string gemId, InventoryModificationCatalog catalog, InventoryUITheme theme)
        {
            InventorySocketableDefinition gem = catalog != null ? catalog.GetSocketable(gemId) : null;
            return gem != null && gem.Color.a > 0f ? gem.Color : P.GemFallback(theme);
        }
    }

    /// <summary>
    /// A QuestForge-style slot cell: rarity stripe, icon, stack count, durability bar, equipped diamond, lock, new dot,
    /// enhancement level, socket diamonds, enchant spark, and a gold selection inset.
    /// </summary>
    [InventoryDescription("Inventory grid cell: icon, stack, durability, sockets, cooldown and marks", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitSlot : MonoBehaviour, IInventoryThemeable
    {
        public Image background;
        public Image stripe;
        public Image icon;
        public TMP_Text quantity;
        public TMP_Text keyLabel;
        public RectTransform durabilityTrack;
        [InventoryShowIf(nameof(durabilityTrack))]
        public Image durabilityFill;
        public Image equipped;
        public Image lockIcon;
        public Image newDot;
        public TMP_Text enhancement;
        public RectTransform socketsRoot;
        [InventoryShowIf(nameof(socketsRoot))]
        public List<Image> sockets = new List<Image>();
        public Image enchant;
        public Image selection;
        public Image brokenFrame;
        public Image cooldown;
        public TMP_Text cooldownText;
        public InventoryUITheme theme;
        [Tooltip("Gem and rune colours come from here. Empty uses the theme's gem colour.")]
        public InventoryModificationCatalog modifications;

        public InventoryKitSlotData Data { get; private set; } = InventoryKitSlotData.Empty;
        public bool Selected { get; private set; }
        public bool Hovered { get; private set; }

        public void Bind(InventoryKitSlotData data)
        {
            Data = data;
            bool on = data.occupied;
            if (background != null) InventoryUIKit.SetColor(background, on ? P.Slate(theme) : P.EmptyCell(theme));
            if (stripe != null)
            {
                stripe.enabled = on;
                InventoryUIKit.SetColor(stripe, P.Rarity(theme, data.rarity));
            }

            if (icon != null)
            {
                icon.enabled = on && data.icon != null;
                icon.sprite = data.icon;
                float alpha = data.dimmed ? (theme != null ? theme.UnavailableIconAlpha : 0.3f) : data.broken ? 0.45f : 1f;
                icon.color = new Color(1f, 1f, 1f, alpha);
            }

            if (quantity != null)
            {
                bool show = on && (data.quantity > 1 || data.dimmed && data.quantity == 0);
                quantity.gameObject.SetActive(show);
                if (show) quantity.SetText("×{0}", data.quantity);
                InventoryUIKit.SetColor(quantity, data.dimmed && data.quantity == 0 ? P.Loss(theme) : P.Text(theme));
            }

            if (keyLabel != null)
            {
                keyLabel.gameObject.SetActive(!string.IsNullOrEmpty(data.keyLabel));
                keyLabel.text = data.keyLabel;
            }

            if (durabilityTrack != null)
            {
                bool show = on && data.durability >= 0f;
                durabilityTrack.gameObject.SetActive(show);
                if (show && durabilityFill != null)
                {
                    durabilityFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(data.durability), 1f);
                    InventoryUIKit.SetColor(durabilityFill, P.Durability(theme, data.durability));
                }
            }

            Toggle(equipped, on && data.equipped, P.Accent(theme));
            Toggle(lockIcon, on && data.locked, P.Muted(theme));
            Toggle(newDot, on && data.isNew, P.Accent(theme));
            Toggle(enchant, on && data.enchanted, P.Enchant(theme));
            Toggle(brokenFrame, on && data.broken, P.WithAlpha(P.Loss(theme), 0.75f));

            if (enhancement != null)
            {
                bool show = on && data.enhancement > 0;
                enhancement.gameObject.SetActive(show);
                if (show) enhancement.SetText("+{0}", data.enhancement);
                InventoryUIKit.SetColor(enhancement, P.Accent(theme));
                // The level and the new dot share the top-left corner; the level moves right when both show.
                enhancement.rectTransform.anchoredPosition = new Vector2(on && data.isNew ? 24f : 12f, enhancement.rectTransform.anchoredPosition.y);
            }

            BindSockets(on ? data.sockets : null);
            RefreshSelection();
        }

        /// <summary>Takes a new theme. Every colour follows through its theme role; the owning screen rebinds item data.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public bool Disabled { get; private set; }
        public float Cooldown { get; private set; }

        /// <summary>Draws a cooldown sweep (1 just used, 0 ready) with the seconds left.</summary>
        public void SetCooldown(float fraction, float seconds)
        {
            fraction = Mathf.Clamp01(fraction);
            if (Mathf.Approximately(fraction, Cooldown) && (cooldown == null || cooldown.enabled == fraction > 0f)) return;
            Cooldown = fraction;
            if (cooldown != null)
            {
                cooldown.enabled = fraction > 0f;
                cooldown.fillAmount = fraction;
            }
            if (cooldownText != null)
            {
                cooldownText.gameObject.SetActive(fraction > 0f);
                if (fraction > 0f) cooldownText.SetText("{0:1}", seconds);
            }
        }

        /// <summary>Shows the item as unusable right now (for example during an interaction) with a lock.</summary>
        public void SetDisabled(bool value)
        {
            if (Disabled == value) return;
            Disabled = value;
            if (lockIcon != null && Data.occupied)
            {
                lockIcon.enabled = value || Data.locked;
                InventoryUIKit.SetColor(lockIcon, value ? P.Text(theme) : P.Muted(theme));
            }
            if (icon != null && Data.occupied) icon.color = new Color(1f, 1f, 1f, value ? 0.3f : Data.dimmed ? (theme != null ? theme.UnavailableIconAlpha : 0.3f) : 1f);
        }

        private Coroutine flashRoutine;

        /// <summary>Flashes the slot's frame in the loss colour for a moment (and shakes the icon unless motion is reduced).</summary>
        public void FlashRefused(bool reducedMotion)
        {
            if (!isActiveAndEnabled) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Flash(reducedMotion));
        }

        private System.Collections.IEnumerator Flash(bool reducedMotion)
        {
            const float Duration = 0.5f;
            RectTransform shaken = icon != null ? icon.rectTransform : null;
            Vector2 rest = shaken != null ? shaken.anchoredPosition : Vector2.zero;
            if (brokenFrame != null)
            {
                brokenFrame.enabled = true;
                InventoryUIKit.SetColor(brokenFrame, P.Loss(theme));
            }
            for (float t = 0f; t < Duration; t += Time.unscaledDeltaTime)
            {
                if (shaken != null && !reducedMotion) shaken.anchoredPosition = rest + new Vector2(Mathf.Sin(t * 60f) * 3f * (1f - t / Duration), 0f);
                yield return null;
            }
            if (shaken != null) shaken.anchoredPosition = rest;
            // Back to what the slot's data says (a broken item keeps its frame).
            Toggle(brokenFrame, Data.occupied && Data.broken, P.WithAlpha(P.Loss(theme), 0.75f));
            flashRoutine = null;
        }

        public void SetSelected(bool value)
        {
            Selected = value;
            RefreshSelection();
        }

        public void SetHovered(bool value)
        {
            Hovered = value;
            RefreshSelection();
        }

        private void RefreshSelection()
        {
            if (selection != null)
            {
                selection.enabled = Selected;
                InventoryUIKit.SetColor(selection, P.Accent(theme));
            }

            if (background != null && Data.occupied)
                InventoryUIKit.SetColor(background, Selected || Hovered ? P.Lift(theme) : P.Slate(theme));
        }

        private void BindSockets(Color[] colors)
        {
            int count = colors != null ? colors.Length : 0;
            if (socketsRoot != null) socketsRoot.gameObject.SetActive(count > 0);
            while (sockets.Count < count && socketsRoot != null) sockets.Add(InventoryUIKit.CreateSocketDiamond(socketsRoot, theme));
            for (int i = 0; i < sockets.Count; i++)
            {
                Image socket = sockets[i];
                if (socket == null) continue;
                bool show = i < count;
                socket.gameObject.SetActive(show);
                if (!show) continue;
                bool filled = colors[i].a > 0f;
                socket.sprite = InventoryUIKit.Diamond(theme, filled ? InventoryThemeShape.DiamondFilled : InventoryThemeShape.DiamondOutline);
                InventoryUIKit.SetColor(socket, filled ? colors[i] : P.Muted(theme));
            }
        }

        private static void Toggle(Image image, bool show, InventoryPaletteColor color)
        {
            if (image == null) return;
            image.enabled = show;
            InventoryUIKit.SetColor(image, color);
        }
    }
}
