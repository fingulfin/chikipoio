using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Compatibility wrapper for campfires built before crafting stations: it opens the <see cref="InventoryCraftingStation"/>
    /// on the same object (or the one assigned). Cooking itself happens in that station's window.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryCookingStation : MonoBehaviour
    {
        [Tooltip("The crafting station that replaces the legacy cooking screen. Empty uses one on this object.")]
        [SerializeField] private InventoryCraftingStation station;
        [SerializeField] private UnityEvent onOpened = new UnityEvent();
        [SerializeField] private UnityEvent onClosed = new UnityEvent();

        /// <summary>The crafting station this campfire opens, or null when it still uses the legacy screen.</summary>
        public InventoryCraftingStation Station => station != null ? station : station = GetComponent<InventoryCraftingStation>();

        public void Open()
        {
            if (Station == null)
            {
                Debug.LogWarning("[Inventory V3] This campfire has no crafting station to open.", this);
                return;
            }
            Station.Open();
            onOpened.Invoke();
        }

        public void Close()
        {
            if (Station != null) Station.Close();
            onClosed.Invoke();
        }

#if UNITY_EDITOR
        public void EditorConfigureStation(InventoryCraftingStation craftingStation) => station = craftingStation;

        /// <summary>Kept for the original demo configurator; the campfire no longer talks to the feature showcase.</summary>
        public void EditorConfigure(InventoryFeatureShowcaseController controller, float perfectChance) { }
#endif
    }
}
