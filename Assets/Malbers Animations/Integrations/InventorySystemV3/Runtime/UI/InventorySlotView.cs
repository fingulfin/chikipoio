using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [InventoryDescription("One inventory grid cell: drag, select and hover", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventorySlotView : MonoBehaviour,
        IInventoryThemeable,
        IPointerClickHandler,
        IPointerEnterHandler,
        IPointerExitHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler,
        IDropHandler,
        ISelectHandler,
        ISubmitHandler
    {
        [SerializeField] private int slotIndex;
        [SerializeField] private Button selectable;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image background;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image itemIcon;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Text quantityText;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Text indexText;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image selectionCorners;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image rarityEdge;
        [InventoryShowIf(nameof(kitVisual), InventoryShowWhen.NotSet)]
        [SerializeField] private Image equippedIndicator;
        [Tooltip("Production UI cell. When set, it draws the slot and the images above are unused.")]
        [SerializeField] private InventoryKitSlot kitVisual;

        private InventoryV3Controller controller;
        private bool occupied;
        private bool selected;
        private bool pointerHovered;
        private bool selectionUsesLineFrame;
        private InventoryUITheme currentTheme;
        private InventoryDragGhost dragGhost;

        public int SlotIndex => slotIndex;

        /// <summary>True while the equipped badge is shown.</summary>
        public bool EquippedIndicatorVisible => kitVisual != null
            ? kitVisual.Data.occupied && kitVisual.Data.equipped
            : equippedIndicator != null && equippedIndicator.gameObject.activeSelf;

        public InventoryKitSlot KitVisual => kitVisual;

        /// <summary>Configures a slot drawn by a production UI cell.</summary>
        public void ConfigureKit(int index, Button button, InventoryKitSlot visual)
        {
            slotIndex = index;
            selectable = button;
            kitVisual = visual;
            itemIcon = visual != null ? visual.icon : null;
        }

        public void Initialize(InventoryV3Controller owner)
        {
            controller = owner;
            InventoryTooltipTrigger.Attach(gameObject, InventoryTooltipKind.Item, TooltipSubject);
        }

        // The item in this cell now (the grid pages and filters, so the container slot is read when the tooltip shows).
        private object TooltipSubject()
        {
            if (controller == null || controller.Container == null) return null;
            int index = controller.GetContainerIndexForVisibleSlot(slotIndex);
            InventorySlotState state = index >= 0 ? controller.Container.GetSlot(index) : null;
            return state != null && !state.IsEmpty ? state : null;
        }

        /// <summary>Takes a new theme; the owning controller rebinds the slot with it.</summary>
        public void ApplyTheme(InventoryUITheme value) => currentTheme = value;

        public void Bind(InventorySlotState state, bool selected, InventoryUITheme theme)
        {
            Bind(state, selected, false, theme);
        }

        public void Bind(InventorySlotState state, bool selected, bool equipped, InventoryUITheme theme)
        {
            occupied = state != null && !state.IsEmpty;
            this.selected = selected;
            currentTheme = theme;
            if (kitVisual != null)
            {
                kitVisual.Bind(InventoryKitSlotData.From(state, equipped, theme, kitVisual.modifications));
                if (selectable != null) selectable.interactable = true;
                RefreshSelectionVisual();
                return;
            }

            if (background != null)
            {
                if (theme != null && theme.SlotBackground != null)
                {
                    background.sprite = theme.SlotBackground;
                    background.type = Image.Type.Simple;
                }

                background.color = theme != null ? theme.GetSlotColor(selected, pointerHovered) : Color.white;
            }

            if (itemIcon != null)
            {
                itemIcon.enabled = occupied;
                itemIcon.sprite = occupied ? state.Definition.Icon : null;
                itemIcon.color = Color.white;
                itemIcon.preserveAspect = true;
                itemIcon.raycastTarget = false;
            }

            if (quantityText != null)
            {
                quantityText.gameObject.SetActive(occupied && state.Quantity > 1);
                quantityText.text = occupied && state.Quantity > 1 ? $"x{state.Quantity}" : string.Empty;
            }

            if (indexText != null)
            {
                // Slot-number labels were removed from the design; keep the field so existing prefabs stay wired,
                // but never show it.
                indexText.text = string.Empty;
                if (indexText.gameObject.activeSelf) indexText.gameObject.SetActive(false);
            }

            if (selectionCorners != null)
            {
                selectionUsesLineFrame = selectionCorners.transform.Find("Top Line") != null;
                if (selectionUsesLineFrame)
                {
                    selectionCorners.sprite = null;
                    selectionCorners.color = Color.clear;
                    selectionCorners.enabled = false;
                    Color lineColor = theme != null ? theme.SelectedSlotColor : Color.white;
                    for (int i = 0; i < selectionCorners.transform.childCount; i++)
                    {
                        if (selectionCorners.transform.GetChild(i).TryGetComponent(out Image line))
                        {
                            line.color = lineColor;
                            line.raycastTarget = false;
                        }
                    }
                }
                else
                {
                    if (theme != null && theme.SelectionCorners != null)
                    {
                        selectionCorners.sprite = theme.SelectionCorners;
                    }
                    selectionCorners.color = theme != null ? theme.SelectedSlotColor : Color.white;
                }
                selectionCorners.raycastTarget = false;
                RefreshSelectionVisual();
            }

            if (rarityEdge != null)
            {
                // Always drive the edge deterministically so an empty cell can never keep a leftover rarity colour:
                // occupied slots show their rarity, empty slots show the theme's neutral default accent.
                rarityEdge.enabled = true;
                rarityEdge.color = occupied && theme != null
                    ? theme.GetRarityColor(state.Definition.Rarity)
                    : (theme != null ? theme.EmptySlotAccentColor : Color.clear);
                rarityEdge.raycastTarget = false;
            }

            if (equippedIndicator != null)
            {
                equippedIndicator.gameObject.SetActive(occupied && equipped);
                equippedIndicator.raycastTarget = false;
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
                controller?.SelectVisibleSlot(slotIndex);
                if (eventData.clickCount >= 2 && occupied)
                {
                    controller?.QuickTransferSelected();
                }
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (controller != null)
            {
                controller.SetVisibleSlotHovered(slotIndex, true);
            }
            else
            {
                pointerHovered = true;
                RefreshSelectionVisual();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // The grid owns clearing hover so crossing the gaps between slots does not
            // flash the focus indicator back to the selected item.
        }

        public void OnSelect(BaseEventData eventData)
        {
            controller?.SelectVisibleSlot(slotIndex);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            controller?.SubmitVisibleSlot(slotIndex);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!occupied || controller == null)
            {
                eventData.pointerDrag = null;
                return;
            }

            controller.BeginVisibleDrag(slotIndex);
            SetIconAlpha(0.45f);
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
            controller?.DropOnVisible(slotIndex);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            SetIconAlpha(1f);
            dragGhost?.Hide();
            // Released over nothing in the UI (the game world): drop it there.
            if (eventData != null && eventData.pointerCurrentRaycast.gameObject == null) controller?.DropDraggedIntoWorld();
            controller?.EndDrag();
        }

        private void SetIconAlpha(float alpha)
        {
            if (itemIcon != null)
            {
                itemIcon.canvasRenderer.SetAlpha(alpha);
            }
        }

        private CanvasGroup pickGroup;

        /// <summary>Pick mode: an item that can't be chosen is faded (it still says why when pointed at).</summary>
        public void SetPickable(bool pickable)
        {
            if (pickGroup == null)
            {
                if (pickable) return;
                pickGroup = GetComponent<CanvasGroup>();
                if (pickGroup == null) pickGroup = gameObject.AddComponent<CanvasGroup>();
            }
            pickGroup.alpha = pickable ? 1f : 0.28f;
        }

        public void SetPointerHover(bool hovered, bool anySlotHovered)
        {
            pointerHovered = hovered;
            RefreshSelectionVisual(anySlotHovered);
        }

        private void RefreshSelectionVisual(bool? anySlotHovered = null)
        {
            if (kitVisual != null)
            {
                bool hovering = anySlotHovered ?? (controller != null && controller.HasVisibleSlotHover);
                kitVisual.SetHovered(pointerHovered);
                kitVisual.SetSelected(pointerHovered || (!hovering && selected));
                return;
            }

            if (selectionCorners == null)
            {
                return;
            }

            bool hasHover = anySlotHovered ?? (controller != null && controller.HasVisibleSlotHover);
            bool visible = pointerHovered || (!hasHover && selected);
            if (selectionUsesLineFrame)
            {
                selectionCorners.enabled = false;
                selectionCorners.gameObject.SetActive(visible);
            }
            else
            {
                selectionCorners.gameObject.SetActive(true);
                selectionCorners.enabled = visible;
            }
            if (background != null && currentTheme != null)
                background.color = currentTheme.GetSlotColor(selected && !hasHover, pointerHovered);
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            int index,
            Button button,
            Image slotBackground,
            Image icon,
            Text quantity,
            Text indexLabel,
            Image selection,
            Image rarity,
            Image equipped = null)
        {
            slotIndex = index;
            selectable = button;
            background = slotBackground;
            itemIcon = icon;
            quantityText = quantity;
            indexText = indexLabel;
            selectionCorners = selection;
            rarityEdge = rarity;
            equippedIndicator = equipped;
        }
#endif
    }
}
