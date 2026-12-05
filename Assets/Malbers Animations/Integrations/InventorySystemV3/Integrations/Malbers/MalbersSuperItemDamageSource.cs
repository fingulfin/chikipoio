using MalbersAnimations.Items;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Tells the item screens a Super Item weapon's own damage: the Attack stat on its catalogued prefab (20 on the
    /// Malbers sword, axe and bow). The inventory's bonuses are added on top, as <see cref="Integrations.MalbersInventoryStatReceiver"/>
    /// adds them in play, so the Damage chip shows what a hit really deals. Registered on its own.
    /// </summary>
    public sealed class MalbersSuperItemDamageSource : IInventoryWeaponDamageSource
    {
        /// <summary>The Super Item stat that holds a weapon's damage.</summary>
        public const string DamageStat = "Attack";

        private static MalbersSuperItemDamageSource instance;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            instance ??= new MalbersSuperItemDamageSource();
            InventoryWeaponDamage.Register(instance);
        }

        public bool TryGetBaseDamage(InventoryItemDefinition item, out float damage)
        {
            damage = 0f;
            if (item == null) return false;
            foreach (MalbersSuperItemCatalog catalog in MalbersSuperItemCatalog.Loaded)
            {
                if (catalog == null || !catalog.TryGetByItemId(item.ItemId, out MalbersSuperItemCatalog.Entry entry) || entry.superItemPrefab == null) continue;
                return TryGetAttack(entry.superItemPrefab, out damage);
            }
            return false;
        }

        /// <summary>The Attack stat on a Super Item prefab (its own value, before any bonus).</summary>
        public static bool TryGetAttack(SuperItem prefab, out float damage)
        {
            damage = 0f;
            Stats stats = prefab != null ? prefab.GetComponent<Stats>() : null;
            if (stats == null || stats.stats == null) return false;
            foreach (Stat stat in stats.stats)
            {
                if (stat?.ID == null || stat.ID.name != DamageStat) continue;
                damage = stat.Value;
                return true;
            }
            return false;
        }
    }
}
