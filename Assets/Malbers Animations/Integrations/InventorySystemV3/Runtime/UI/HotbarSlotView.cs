using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [InventoryDescription("One hotbar cell: shortcut, quantity and use", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class HotbarSlotView : MonoBehaviour,
        IPointerClickHandler,
        ISubmitHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler,
        IDropHandler
    {
        [SerializeField] private int slotIndex;
        [SerializeField] private Button selectable;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image background;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image itemIcon;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Text shortcutLabel;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Text quantityLabel;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image activeEdge;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image durabilityFill;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image equippedIndicator;
        [Tooltip("Production UI cell. When set, it draws the slot and the images above are unused.")]
        [SerializeField] private InventoryKitSlot kitVisual;

        /// <summary>Shortcut labels for the twelve direct hotbar keys (their defaults; see <see cref="KeyLabelFor"/>).</summary>
        public static readonly string[] KeyLabels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };

        /// <summary>The key that uses a hotbar slot now, rebinds included ("1", or "Z" after a rebind); null when it has none.</summary>
        public static string KeyLabelFor(InventoryInputRouter router, int slot)
        {
            if (slot < 0) return null;
            if (router != null)
            {
                var action = router.FindAction($"Hotbar{slot + 1:00}");
                if (action != null)
                {
                    string path = router.GetEffectivePath(action.name, InventoryInputDeviceMode.KeyboardMouse);
                    return string.IsNullOrEmpty(path) ? null : MalbersAnimations.Controls.ControlNames.ShortName(path);
                }
            }
            return slot < KeyLabels.Length ? KeyLabels[slot] : null;
        }

        private InventoryLoadoutController controller;
        private InventoryDragGhost dragGhost;

        public int SlotIndex => slotIndex;

        /// <summary>The key label this slot shows now (the production UI cell's), or null.</summary>
        public string KeyLabel => kitVisual != null ? kitVisual.Data.keyLabel : null;

        /// <summary>True while the equipped badge is shown.</summary>
        public bool EquippedIndicatorVisible => kitVisual != null
            ? kitVisual.Data.occupied && kitVisual.Data.equipped
            : equippedIndicator != null && equippedIndicator.gameObject.activeSelf;

        public InventoryKitSlot KitVisual => kitVisual;

        /// <summary>Cooldown and interaction-lock state, drawn only by production UI cells.</summary>
        public void SetState(float cooldown, float seconds, bool disabled)
        {
            if (kitVisual == null) return;
            kitVisual.SetCooldown(cooldown, seconds);
            kitVisual.SetDisabled(disabled);
        }

        /// <summary>Configures a hotbar slot drawn by a production UI cell.</summary>
        public void ConfigureKit(int index, Button button, InventoryKitSlot visual)
        {
            slotIndex = index;
            selectable = button;
            kitVisual = visual;
            itemIcon = visual != null ? visual.icon : null;
        }

        public void Initialize(InventoryLoadoutController owner)
        {
            controller = owner;
            AttachTooltip();
        }

        public void Initialize(InventoryLoadoutController owner, int runtimeSlotIndex)
        {
            controller = owner;
            slotIndex = runtimeSlotIndex;
            AttachTooltip();
        }

        private readonly InventoryTooltipHotbar tooltipSubject = new InventoryTooltipHotbar();

        private void AttachTooltip() => InventoryTooltipTrigger.Attach(gameObject, InventoryTooltipKind.Hotbar, () =>
        {
            tooltipSubject.Index = slotIndex;
            return tooltipSubject;
        });

        public void Bind(
            InventoryItemDefinition definition,
            int ownedQuantity,
            bool active,
            bool equipped,
            InventoryUITheme theme,
            float durabilityNormalized = -1f)
        {
            bool assigned = definition != null;
            bool available = assigned && (ownedQuantity > 0 || equipped);
            if (kitVisual != null)
            {
                kitVisual.Bind(new InventoryKitSlotData
                {
                    occupied = assigned,
                    icon = assigned ? definition.Icon : null,
                    rarity = assigned ? definition.Rarity : InventoryItemRarity.Common,
                    quantity = assigned && definition.Stackable ? ownedQuantity : assigned ? 1 : 0,
                    durability = assigned && definition.UsesDurability ? durabilityNormalized : -1f,
                    equipped = equipped,
                    dimmed = assigned && !available,
                    broken = assigned && definition.UsesDurability && durabilityNormalized == 0f,
                    keyLabel = KeyLabelFor(controller != null ? controller.InputRouter : null, slotIndex)
                });
                kitVisual.SetSelected(active);
                // The hotbar builder places cells by hand, so the active cell can rise without a layout undoing it.
                var cell = (RectTransform)kitVisual.transform;
                cell.anchoredPosition = new Vector2(cell.anchoredPosition.x, active && theme != null ? theme.HotbarLift : 0f);
                if (selectable != null) selectable.interactable = true;
                return;
            }

            if (itemIcon != null)
            {
                itemIcon.enabled = assigned;
                itemIcon.sprite = assigned ? definition.Icon : null;
                itemIcon.preserveAspect = true;
                itemIcon.raycastTarget = false;
                itemIcon.color = available ? Color.white : new Color(1f, 1f, 1f, theme != null ? theme.UnavailableIconAlpha : 0.3f);
            }

            if (shortcutLabel != null)
            {
                shortcutLabel.text = (slotIndex + 1).ToString();
            }

            if (quantityLabel != null)
            {
                quantityLabel.gameObject.SetActive(assigned && ownedQuantity > 1);
                quantityLabel.text = ownedQuantity > 1 ? $"x{ownedQuantity}" : string.Empty;
            }

            if (activeEdge != null)
            {
                activeEdge.enabled = active;
                activeEdge.color = theme == null ? Color.white
                    : equipped ? theme.HotbarEquippedEdgeColor : theme.HotbarActiveEdgeColor;
                activeEdge.raycastTarget = false;
            }

            if (equippedIndicator != null)
            {
                equippedIndicator.gameObject.SetActive(assigned && equipped);
                equippedIndicator.raycastTarget = false;
            }

            if (durabilityFill != null)
            {
                bool showDurability = assigned && definition.UsesDurability && durabilityNormalized >= 0f;
                durabilityFill.transform.parent.gameObject.SetActive(showDurability);
                durabilityFill.fillAmount = Mathf.Clamp01(durabilityNormalized);
                durabilityFill.color = theme != null ? theme.GetDurabilityColor(durabilityFill.fillAmount) : Color.white;
            }

            if (background != null)
            {
                Color color = background.color;
                color.a = assigned && !available ? 0.6f : 1f;
                background.color = color;
            }

            if (selectable != null)
            {
                selectable.interactable = true;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                controller?.ActivateHotbarSlot(slotIndex);
            }
            else if (eventData.button == PointerEventData.InputButton.Right)
            {
                controller?.ClearHotbarSlot(slotIndex);
            }
        }

        public void OnSubmit(BaseEventData eventData)
        {
            controller?.SubmitHotbarSlot(slotIndex);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (controller == null || !controller.BeginHotbarDrag(slotIndex))
            {
                eventData.pointerDrag = null;
                return;
            }

            if (itemIcon != null)
            {
                itemIcon.canvasRenderer.SetAlpha(0.45f);
            }
            // The ghost lives on the root canvas; the production UI puts each screen on its own nested layer canvas.
            dragGhost = GetComponentInParent<InventoryDragGhost>(true);
            dragGhost?.Show(itemIcon != null ? itemIcon.sprite : null, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            dragGhost?.Move(eventData);
        }

        public void OnDrop(PointerEventData eventData)
        {
            controller?.DropOnHotbarSlot(slotIndex);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (itemIcon != null)
            {
                itemIcon.canvasRenderer.SetAlpha(1f);
            }
            dragGhost?.Hide();

            controller?.EndHotbarDrag();
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            int index,
            Button button,
            Image slotBackground,
            Image icon,
            Text shortcut,
            Text quantity,
            Image edge,
            Image durability = null,
            Image equipped = null)
        {
            slotIndex = index;
            selectable = button;
            background = slotBackground;
            itemIcon = icon;
            shortcutLabel = shortcut;
            quantityLabel = quantity;
            activeEdge = edge;
            durabilityFill = durability;
            equippedIndicator = equipped;
        }
#endif
    }
}
