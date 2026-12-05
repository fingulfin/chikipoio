using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Small particle effects in the world: a pop where an item or currency is picked up (in the item's rarity colour),
    /// a puff where dropped loot lands, and a burst for a Legendary drop. The effects come from the Loot Settings
    /// (Effects tab); an empty field plays nothing. They play through the status effect particle pool, so they are reused
    /// rather than created each time and share its most-at-once limit.
    /// </summary>
    public static class InventoryWorldEffects
    {
        private static readonly Color CurrencyColour = new Color(1f, 0.84f, 0.32f);

        /// <summary>The pickup pop for <paramref name="item"/>, tinted with its rarity colour.</summary>
        public static void PickedUp(InventoryItemDefinition item, Vector3 position)
        {
            InventoryLootSettings settings = InventoryLootSettings.Active;
            if (item == null || settings.PickupEffect == null) return;
            Color colour = settings.ColourFor(item.Rarity, InventoryMotion.ActiveTheme);
            Play(settings.PickupEffect, position + Vector3.up * 0.25f, colour);
        }

        /// <summary>The pickup pop for currency, in gold.</summary>
        public static void CurrencyCollected(Vector3 position)
        {
            InventoryLootSettings settings = InventoryLootSettings.Active;
            if (settings.PickupEffect != null) Play(settings.PickupEffect, position + Vector3.up * 0.25f, CurrencyColour);
        }

        /// <summary>A puff where a piece of dropped loot lands.</summary>
        public static void Landed(Vector3 position)
        {
            InventoryLootSettings settings = InventoryLootSettings.Active;
            if (settings.LandingEffect != null) Play(settings.LandingEffect, position, null);
        }

        /// <summary>The Legendary drop burst, in the Legendary colour.</summary>
        public static void LegendaryDropped(Vector3 position)
        {
            InventoryLootSettings settings = InventoryLootSettings.Active;
            if (settings.LegendaryEffect == null) return;
            Color colour = settings.ColourFor(InventoryItemRarity.Legendary, InventoryMotion.ActiveTheme);
            Play(settings.LegendaryEffect, position + Vector3.up * 0.3f, colour);
        }

        private static void Play(GameObject prefab, Vector3 position, Color? tint)
        {
            if (!Application.isPlaying) return;
            InventoryStatusParticles player = InventoryStatusParticles.Instance;
            if (player == null) return;
            if (tint.HasValue)
            {
                Color colour = tint.Value;
                colour.a = 1f;
                tint = colour;
            }
            player.Play(prefab, null, position, 1f, tint, true);
        }
    }
}
