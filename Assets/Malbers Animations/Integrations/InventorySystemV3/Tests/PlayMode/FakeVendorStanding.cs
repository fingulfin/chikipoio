using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Stands in for a reputation system in PlayMode tests: a standing, a refusal, and one locked entry.</summary>
    [AddComponentMenu("")]
    public sealed class FakeVendorStanding : MonoBehaviour, IInventoryVendorAccessGate, IInventoryVendorEntryGate, IInventoryVendorStandingSource
    {
        public string standingName = "Friendly";
        public string towards = "Merchants";
        public Color color = Color.green;
        public float buyPercent = -10f;
        public float sellPercent = 10f;
        public string refusal;
        public int lockedEntry = -1;
        public string lockReason = "Requires Allied";

        public bool CanTrade(InventoryVendor vendor, out string reason)
        {
            reason = refusal;
            return string.IsNullOrEmpty(refusal);
        }

        public bool IsAvailable(InventoryVendor vendor, int entryIndex, out string reason)
        {
            reason = entryIndex == lockedEntry ? lockReason : null;
            return entryIndex != lockedEntry;
        }

        public bool TryGetStanding(InventoryVendor vendor, out InventoryVendorStanding standing)
        {
            standing = new InventoryVendorStanding(standingName, towards, color, buyPercent, sellPercent, !string.IsNullOrEmpty(refusal));
            return !string.IsNullOrEmpty(standingName);
        }
    }
}
