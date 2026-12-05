using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Decides whether the player may trade with a vendor at all (for example, a faction that is hostile). Put it on the
    /// vendor's GameObject. While it refuses, the vendor dialogue shows the reason instead of Buy and Sell, and every
    /// trade (buy, sell, buy back) fails with that reason.
    /// </summary>
    public interface IInventoryVendorAccessGate
    {
        bool CanTrade(InventoryVendor vendor, out string reason);
    }

    /// <summary>
    /// Locks individual stock entries (for example "Requires Friendly"). Put it on the vendor's GameObject. A locked
    /// entry still shows in the shop, dimmed, with the reason; buying it fails with that reason.
    /// </summary>
    public interface IInventoryVendorEntryGate
    {
        bool IsAvailable(InventoryVendor vendor, int entryIndex, out string reason);
    }

    /// <summary>
    /// A vendor add-on's own saved state (for example a reputation counter). Saved with the vendor under
    /// <see cref="StateKey"/>, as JSON; unknown or missing keys are ignored, so add-ons can come and go.
    /// </summary>
    public interface IInventoryVendorExtensionState
    {
        string StateKey { get; }
        string CaptureState();
        void RestoreState(string json);
    }

    /// <summary>How the player stands with a vendor, for the shop header and the vendor dialogue.</summary>
    public readonly struct InventoryVendorStanding
    {
        public InventoryVendorStanding(string standingName, string towards, Color color, float buyPercent, float sellPercent, bool refuses)
        {
            Name = standingName ?? string.Empty;
            Towards = towards ?? string.Empty;
            Color = color;
            BuyPercent = buyPercent;
            SellPercent = sellPercent;
            Refuses = refuses;
        }

        /// <summary>The standing's display name, for example "Friendly".</summary>
        public string Name { get; }
        /// <summary>Who it's with, for example "Merchants".</summary>
        public string Towards { get; }
        public Color Color { get; }
        public float BuyPercent { get; }
        public float SellPercent { get; }
        public bool Refuses { get; }

        /// <summary>What the standing does to prices, for example "10% off · pays 10% more", or empty when nothing changes.</summary>
        public string EffectText
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>(2);
                if (BuyPercent < -0.001f) parts.Add(InventoryLocalization.Format("inventory-v3.standing.buy-off", "{0:0.#}% off", -BuyPercent));
                else if (BuyPercent > 0.001f) parts.Add(InventoryLocalization.Format("inventory-v3.standing.buy-more", "{0:0.#}% dearer", BuyPercent));
                if (SellPercent > 0.001f) parts.Add(InventoryLocalization.Format("inventory-v3.standing.sell-more", "pays {0:0.#}% more", SellPercent));
                else if (SellPercent < -0.001f) parts.Add(InventoryLocalization.Format("inventory-v3.standing.sell-less", "pays {0:0.#}% less", -SellPercent));
                return string.Join(" · ", parts);
            }
        }
    }

    /// <summary>Tells the UI how the player stands with a vendor. Put it on the vendor's GameObject.</summary>
    public interface IInventoryVendorStandingSource
    {
        bool TryGetStanding(InventoryVendor vendor, out InventoryVendorStanding standing);
    }
}
