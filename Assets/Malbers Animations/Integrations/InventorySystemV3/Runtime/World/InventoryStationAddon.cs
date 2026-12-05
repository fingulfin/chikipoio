using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A world prop that upgrades nearby crafting stations (for example a quenching trough next to a forge).
    /// Only enabled add-ons count, so disabling one lowers the tier again.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryStationAddon : MonoBehaviour
    {
        private static readonly List<InventoryStationAddon> active = new List<InventoryStationAddon>();

        [Tooltip("Station type this add-on upgrades. Empty upgrades every station type.")]
        [SerializeField] private InventoryStationType stationType;
        [SerializeField, Min(1)] private int tierBonus = 1;

        public static IReadOnlyList<InventoryStationAddon> Active => active;
        public int TierBonus => Mathf.Max(1, tierBonus);

        public bool Serves(InventoryStationType type) => stationType == null || stationType == type;

        public void Configure(InventoryStationType type, int bonus = 1)
        {
            stationType = type;
            tierBonus = Mathf.Max(1, bonus);
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        private void OnDisable() => active.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();
    }
}
