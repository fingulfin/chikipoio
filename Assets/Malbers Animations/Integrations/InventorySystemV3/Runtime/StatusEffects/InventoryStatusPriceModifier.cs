using System;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Vendor prices from the player's status effects (order 150, after the vendor's own rates): each effect with a Vendor
    /// Buy Price or Vendor Sell Price modifier adds its percentage, named after the effect, so the price breakdown shows
    /// "Silver Tongue −15%". Registered for every vendor when play starts.
    /// </summary>
    public sealed class InventoryStatusPriceModifier : IInventoryPriceModifier
    {
        public const string SourcePrefix = "status:";

        /// <summary>The shared modifier, reading the player's effects.</summary>
        public static InventoryStatusPriceModifier Instance { get; } = new InventoryStatusPriceModifier(() => InventoryStatusReceiver.Player);

        private readonly Func<InventoryStatusReceiver> source;

        /// <summary>A modifier reading <paramref name="receiverSource"/>'s effects (tests use their own receiver).</summary>
        public InventoryStatusPriceModifier(Func<InventoryStatusReceiver> receiverSource) => source = receiverSource;

        public int Order => 150;

        public void Apply(in InventoryPriceQuery query, InventoryPriceQuote quote)
        {
            InventoryStatusReceiver receiver = source?.Invoke();
            if (receiver == null || quote == null) return;
            InventoryStatusModifierKind wanted = query.Direction == InventoryPriceDirection.Sell
                ? InventoryStatusModifierKind.VendorSellPrice
                : InventoryStatusModifierKind.VendorBuyPrice;
            foreach (InventoryActiveStatusEffect effect in receiver.ActiveEffects)
            {
                float percent = 0f;
                foreach (InventoryStatusModifier modifier in effect.Definition.Modifiers)
                    if (modifier != null && modifier.kind == wanted) percent += modifier.value * effect.Stacks;
                if (Math.Abs(percent) > 0.0001f)
                    quote.AddPercent(effect.Definition.DisplayName, percent, SourcePrefix + effect.Definition.EffectId);
            }
        }
    }
}
