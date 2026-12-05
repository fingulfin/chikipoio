using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A place in the world where the player crafts. Its station type decides which recipes and workbench tabs are
    /// available; its tier (base tier plus nearby add-ons) gates higher recipes. Interacting opens the station window.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryCraftingStation : MonoBehaviour
    {
        [SerializeField] private InventoryStationType stationType;
        [Tooltip("Stable, unique ID for this station. It keys the station's queue, held ingredients, and tray in saves.")]
        [SerializeField] private string stationId;
        [Tooltip("Name shown in the window title. Empty uses the station type's name.")]
        [SerializeField] private string displayName;
        [Tooltip("Short line under the title, such as the location.")]
        [SerializeField] private string subtitle;
        [SerializeField, Min(1)] private int baseTier = 1;
        [Tooltip("Add-ons within this distance raise the tier.")]
        [SerializeField, Min(0f)] private float addonRadius = 8f;
        [SerializeField] private InventoryStationWindowController window;
        [SerializeField] private UnityEvent onOpened = new UnityEvent();
        [SerializeField] private UnityEvent onClosed = new UnityEvent();

        public InventoryStationType StationType => stationType;
        /// <summary>Stable ID that keys this station's timed queue in saves.</summary>
        public string StationId => string.IsNullOrWhiteSpace(stationId) ? name : stationId;
        public string DisplayName => !string.IsNullOrWhiteSpace(displayName) ? displayName
            : stationType != null ? stationType.DisplayName : name;
        public string Subtitle => subtitle;
        public int BaseTier => Mathf.Max(1, baseTier);
        public float AddonRadius => addonRadius;
        public InventoryStationWindowController Window => window;

        private static readonly List<InventoryCraftingStation> active = new List<InventoryCraftingStation>();

        /// <summary>Every enabled crafting station.</summary>
        public static IReadOnlyList<InventoryCraftingStation> Active => active;

        /// <summary>True when this station's type offers <paramref name="tab"/>.</summary>
        public bool Offers(InventoryStationTabs tab) => stationType != null && stationType.Offers(tab);

        /// <summary>The nearest enabled station within <paramref name="range"/> that offers <paramref name="tab"/>, or null.</summary>
        public static InventoryCraftingStation FindNearest(Vector3 position, InventoryStationTabs tab, float range)
        {
            InventoryCraftingStation best = null;
            float bestDistance = range * range;
            foreach (InventoryCraftingStation station in active)
            {
                if (station == null || !station.Offers(tab)) continue;
                float distance = (station.transform.position - position).sqrMagnitude;
                if (distance > bestDistance) continue;
                bestDistance = distance;
                best = station;
            }
            return best;
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        private void OnDisable() => active.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();

        /// <summary>Base tier plus the bonus of every enabled add-on in range that serves this station type.</summary>
        public int CurrentTier
        {
            get
            {
                int tier = BaseTier;
                foreach (InventoryStationAddon addon in InventoryStationAddon.Active)
                {
                    if (addon != null && addon.Serves(stationType) &&
                        (addon.transform.position - transform.position).sqrMagnitude <= addonRadius * addonRadius)
                    {
                        tier += addon.TierBonus;
                    }
                }

                return tier;
            }
        }

        public void Open()
        {
            if (window == null) window = FindAnyObjectByType<InventoryStationWindowController>(FindObjectsInactive.Include);
            if (window == null || !window.Open(this)) return;
            onOpened.Invoke();
        }

        public void Close()
        {
            if (window != null && window.CurrentStation == this) window.Close();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(stationId)) stationId = System.Guid.NewGuid().ToString("N");
        }

        /// <summary>Called by the window after it closes this station's session.</summary>
        internal void NotifyClosed() => onClosed.Invoke();

        public void Configure(InventoryStationType type, InventoryStationWindowController stationWindow, int tier = 1,
            string title = null, string detail = null, string id = null)
        {
            if (!string.IsNullOrWhiteSpace(id)) stationId = id;
            stationType = type;
            window = stationWindow;
            baseTier = Mathf.Max(1, tier);
            displayName = title;
            subtitle = detail;
        }
    }
}
