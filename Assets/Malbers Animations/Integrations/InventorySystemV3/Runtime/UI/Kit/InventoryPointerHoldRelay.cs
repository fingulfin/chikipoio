using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Reports a left-button press and its release (or the pointer leaving) so a screen can run a hold-to-confirm.</summary>
    [InventoryDescription("Passes pointer press and release on for hold-to-buy", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryPointerHoldRelay : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public event Action Pressed;
        public event Action Released;
        private bool down;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            down = true;
            Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData) => Release();
        public void OnPointerExit(PointerEventData eventData) => Release();

        private void OnDisable() => Release();

        private void Release()
        {
            if (!down) return;
            down = false;
            Released?.Invoke();
        }
    }
}
