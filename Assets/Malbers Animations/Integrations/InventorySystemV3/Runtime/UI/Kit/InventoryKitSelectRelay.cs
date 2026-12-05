using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Runs a callback when a pooled kit control gains focus, so controller navigation through a list updates the
    /// screen the same way a click does. Set <see cref="Selected"/> from code; it is not serialized.
    /// </summary>
    [InventoryDescription("Passes a control's selection on to the kit code", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitSelectRelay : MonoBehaviour, ISelectHandler
    {
        public Action Selected;

        public void OnSelect(BaseEventData eventData) => Selected?.Invoke();
    }
}
