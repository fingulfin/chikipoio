using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Finds what loot needs at runtime (the player, the Loot screen, the modification catalog), so a Loot Drop, a
    /// spawner or a bag works from a prefab with nothing assigned. Anything assigned by hand still wins.
    /// </summary>
    public static class InventoryLootRuntime
    {
        private static InventoryFeatureShowcaseController showcase;
        private static InventoryModificationCatalog catalog;
        private static InventoryInteractionPresenter presenter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            showcase = null;
            catalog = null;
            presenter = null;
        }

        public static InventoryLootSettings Settings => InventoryLootSettings.Active;

        /// <summary>The player's inventory.</summary>
        public static InventoryV3Controller Inventory => InventoryV3Controller.Player;

        /// <summary>The screens that show the Loot screen.</summary>
        public static InventoryFeatureShowcaseController Showcase
        {
            get
            {
                if (showcase == null) showcase = Object.FindAnyObjectByType<InventoryFeatureShowcaseController>();
                return showcase;
            }
        }

        /// <summary>Where gems and enchantments for random upgrades come from.</summary>
        public static InventoryModificationCatalog ModificationCatalog
        {
            get
            {
                InventoryLootSettings settings = InventoryLootSettings.Active;
                if (settings != null && settings.ModificationCatalog != null) return settings.ModificationCatalog;
                if (catalog == null && Application.isPlaying)
                {
                    InventoryInstanceStats stats = Object.FindAnyObjectByType<InventoryInstanceStats>();
                    if (stats != null && stats.Service != null) catalog = stats.Service.Rules as InventoryModificationCatalog;
                }
                return catalog;
            }
        }

        /// <summary>The player character's transform: its status receiver, else the interaction prompt's player, else the camera.</summary>
        public static Transform PlayerTransform
        {
            get
            {
                InventoryStatusReceiver receiver = InventoryStatusReceiver.Player;
                if (receiver != null) return receiver.transform;
                if (presenter == null) presenter = Object.FindAnyObjectByType<InventoryInteractionPresenter>();
                if (presenter != null && presenter.PlayerTransform != null) return presenter.PlayerTransform;
                return Camera.main != null ? Camera.main.transform : null;
            }
        }

        /// <summary>The drop service on the player's inventory, used for scattered loot.</summary>
        public static InventoryWorldDropService DropService
        {
            get
            {
                InventoryV3Controller inventory = Inventory;
                InventoryWorldDropService service = inventory != null ? inventory.GetComponent<InventoryWorldDropService>() : null;
                return service != null ? service : Object.FindAnyObjectByType<InventoryWorldDropService>();
            }
        }
    }
}
