using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>One queued order in the station window's queue panel. Built by <see cref="InventoryStationWindowBuilder"/>.</summary>
    [InventoryDescription("Crafting queue row with progress and cancel", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryStationQueueRow : MonoBehaviour
    {
        public TMP_Text title;
        public TMP_Text detail;
        public RectTransform fill;
        public Button cancelButton;
        [System.NonSerialized] public string jobId;
    }
}
