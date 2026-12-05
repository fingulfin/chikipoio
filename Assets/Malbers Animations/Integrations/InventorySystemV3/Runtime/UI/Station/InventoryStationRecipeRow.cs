using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// One selectable recipe row in the station list. Focus (gamepad) and a moving pointer both select the row, so
    /// mouse and controller share one selection; a pointer resting over a row that appears under it does not.
    /// </summary>
    [InventoryDescription("Recipe or item row in the station list", PrefabWiring = true)]
    public sealed class InventoryStationRecipeRow : MonoBehaviour, ISelectHandler, IPointerEnterHandler
    {
        public Button button;
        public Image background;
        public Image stripe;
        public Image icon;
        public TMP_Text title;
        public TMP_Text detail;
        public Image pin;
        public Image newMarker;
        [HideInInspector] public InventoryRecipeDefinition recipe;
        /// <summary>Backpack slot shown by an item tab row; -1 for recipe rows.</summary>
        [HideInInspector] public int slotIndex = -1;

        /// <summary>Raised when the row gains focus.</summary>
        public event Action<InventoryStationRecipeRow> Focused;

        public void OnSelect(BaseEventData eventData) => Focused?.Invoke(this);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData == null || eventData.delta.sqrMagnitude < 0.01f || EventSystem.current == null) return;
            if (button != null && button.IsInteractable()) EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
}
