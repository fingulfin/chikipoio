using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Workbench tabs a station can offer.</summary>
    [Flags]
    public enum InventoryStationTabs
    {
        None = 0,
        Craft = 1,
        Enhance = 2,
        Socket = 4,
        Enchant = 8,
        Salvage = 16,
        Repair = 32
    }

    /// <summary>
    /// A kind of crafting station (campfire, forge, smelter, enchanting table). Recipes name the station types they
    /// can be made at; a station's type also decides which workbench tabs it offers.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory Station Type", menuName = "Malbers/Inventory V3/Station Type")]
    public sealed class InventoryStationType : ScriptableObject
    {
        [SerializeField] private string stationTypeId;
        [SerializeField] private string displayName = "New Station";
        [SerializeField] private Sprite icon;
        [SerializeField] private InventoryStationTabs tabs = InventoryStationTabs.Craft;
        [Tooltip("Timed recipes queue at stations of this type instead of completing while the window is open.")]
        [SerializeField] private bool supportsQueue;
        [InventoryShowIf(nameof(supportsQueue))]
        [SerializeField, Min(1)] private int queueSlots = 4;

        public string StationTypeId => stationTypeId;
        public string DisplayName => displayName;
        public Sprite Icon => icon;
        public InventoryStationTabs Tabs => tabs;
        public bool SupportsQueue => supportsQueue;
        public int QueueSlots => Mathf.Max(1, queueSlots);

        public bool Offers(InventoryStationTabs tab) => tab != InventoryStationTabs.None && (tabs & tab) == tab;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(stationTypeId)) stationTypeId = Guid.NewGuid().ToString("N");
        }

#if UNITY_EDITOR
        public void EditorSetData(string stableId, string name, InventoryStationTabs offeredTabs,
            bool queue = false, int slots = 4, Sprite stationIcon = null)
        {
            stationTypeId = stableId;
            displayName = name;
            tabs = offeredTabs;
            supportsQueue = queue;
            queueSlots = Mathf.Max(1, slots);
            icon = stationIcon;
        }
#endif
    }
}
