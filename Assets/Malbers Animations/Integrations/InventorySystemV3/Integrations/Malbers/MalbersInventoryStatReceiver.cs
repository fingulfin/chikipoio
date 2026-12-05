using System.Collections.Generic;
using MalbersAnimations.Controller;
using MalbersAnimations.Items;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// Receives item stat and combat bonuses for a Malbers character. Named stats go to the character's Stats. Combat
    /// bonuses (damage, critical chance, critical multiplier) are kept as character totals and applied to every weapon
    /// the character holds: each Super Item's Attack stat and critical damager processors, and any legacy Malbers
    /// damagers. A Super Item that arrives later (equipped, drawn, or swapped) gets the current totals, and one that
    /// leaves is forgotten, so the bonuses always match what the character carries.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MalbersInventoryStatReceiver : MonoBehaviour, IInventoryStatReceiver, IInventoryCombatModifierReceiver
    {
        [SerializeField] private Stats stats;
        [SerializeField] private float damageModifier;
        [SerializeField] private float criticalChanceModifier;
        [SerializeField] private float criticalMultiplierModifier;
        [Tooltip("The Super Item stat that damage bonuses raise (the Malbers Super Items deal damage from Attack).")]
        [SerializeField] private string superItemDamageStat = "Attack";
        [Tooltip("How often held Super Items are checked for the current bonuses.")]
        [SerializeField, Min(0.05f)] private float superItemCheckSeconds = 0.25f;

        private sealed class Applied
        {
            /// <summary>The item's own Attack before anything was added.</summary>
            public float BaseAttack;
            public float Damage;
            public float CriticalChance;
            public float CriticalMultiplier;
        }

        private readonly Dictionary<SuperItem, Applied> superItems = new Dictionary<SuperItem, Applied>();
        private readonly List<SuperItem> held = new List<SuperItem>();
        private readonly List<SuperItem> gone = new List<SuperItem>();
        private SuperItemManager manager;
        private float damageDealtMultiplier = 1f;
        private InventorySystem.V3.Malbers.MalbersSuperItemBridge bridge;
        private float nextCheck;

        public float DamageModifier => damageModifier;
        public float CriticalChanceModifier => criticalChanceModifier;
        public float CriticalMultiplierModifier => criticalMultiplierModifier;
        /// <summary>Damage dealt multiplier from status effects such as Weakened (1 is normal).</summary>
        public float DamageDealtMultiplier => damageDealtMultiplier;

        /// <summary>Scales the damage of every held Super Item (its own Attack plus inventory bonuses). Used by status effects.</summary>
        public void SetDamageDealtMultiplier(float multiplier)
        {
            multiplier = Mathf.Max(0f, multiplier);
            if (Mathf.Approximately(multiplier, damageDealtMultiplier)) return;
            damageDealtMultiplier = multiplier;
            SyncSuperItems();
        }

        private void Reset() => stats = GetComponentInParent<Stats>();

        public bool CanModifyStat(string statId, InventoryStatOperation operation, float value, out string reason)
        {
            if (stats == null) stats = GetComponentInParent<Stats>();
            if (stats == null || string.IsNullOrWhiteSpace(statId) || stats.Stat_Get(statId) == null)
            {
                reason = $"Stat '{statId}' was not found on the action actor.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        public void ModifyStat(string statId, InventoryStatOperation operation, float value)
        {
            IMStat stat = stats != null ? stats.Stat_Get(statId) : null;
            if (stat == null) return;
            switch (operation)
            {
                case InventoryStatOperation.Set: stat.SetValue(value); break;
                case InventoryStatOperation.RestoreToMaximum: stat.Reset_to_Max(); break;
                default:
                    // Healing from items (potions, food) scales with Healing Received (Festering, Blessed).
                    MalbersStatusTarget status = value > 0f ? GetComponentInParent<MalbersStatusTarget>() : null;
                    if (status == null && value > 0f) status = transform.root.GetComponentInChildren<MalbersStatusTarget>();
                    stat.Modify(status != null ? status.ScaleHealing(value) : value);
                    if (status != null) status.GetComponent<InventoryStatusReceiver>()?.NotifyHealed();
                    break;
            }
        }

        public bool CanModifyCombat(InventoryCombatModifier modifier, float value, out string reason)
        {
            reason = string.Empty;
            return true;
        }

        public void ModifyCombat(InventoryCombatModifier modifier, float value)
        {
            switch (modifier)
            {
                case InventoryCombatModifier.CriticalChance: criticalChanceModifier += value; break;
                case InventoryCombatModifier.CriticalMultiplier: criticalMultiplierModifier += value; break;
                default: damageModifier += value; break;
            }

            foreach (MDamager damager in GetComponentsInChildren<MDamager>(true)) ApplyDelta(damager, modifier, value);
            SyncSuperItems();
        }

        /// <summary>Gives a legacy Malbers damager that appeared later (for example a drawn Weapon Manager weapon) the current bonuses.</summary>
        public void ApplyCurrentModifiers(MDamager damager)
        {
            if (damager == null) return;
            ApplyDelta(damager, InventoryCombatModifier.Damage, damageModifier);
            ApplyDelta(damager, InventoryCombatModifier.CriticalChance, criticalChanceModifier);
            ApplyDelta(damager, InventoryCombatModifier.CriticalMultiplier, criticalMultiplierModifier);
        }

        private static void ApplyDelta(MDamager damager, InventoryCombatModifier modifier, float value)
        {
            switch (modifier)
            {
                case InventoryCombatModifier.CriticalChance: damager.CriticalChance += value; break;
                case InventoryCombatModifier.CriticalMultiplier: damager.CriticalMultiplier += value; break;
                default: damager.statModifier.MinValue += value; damager.statModifier.MaxValue += value; break;
            }
        }

        // ─── Super Items ────────────────────────────────────────────────────────────────────────────────────────

        private void LateUpdate()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + superItemCheckSeconds;
            SyncSuperItems();
        }

        /// <summary>The bonuses currently added to a held Super Item (damage, critical chance, critical multiplier).</summary>
        public bool TryGetSuperItemBonus(SuperItem item, out float damage, out float criticalChance, out float criticalMultiplier)
        {
            damage = criticalChance = criticalMultiplier = 0f;
            if (item == null || !superItems.TryGetValue(item, out Applied applied)) return false;
            damage = applied.Damage;
            criticalChance = applied.CriticalChance;
            criticalMultiplier = applied.CriticalMultiplier;
            return true;
        }

        /// <summary>Brings every held Super Item to the current bonuses. Runs on its own; call it after swapping items for an immediate update.</summary>
        public void SyncSuperItems()
        {
            if (manager == null) manager = GetComponentInChildren<SuperItemManager>(true);
            held.Clear();
            GetComponentsInChildren(true, held);
            // Items the inventory equipped count at once, even while they are still being drawn to the hand.
            if (bridge == null) bridge = GetComponentInChildren<InventorySystem.V3.Malbers.MalbersSuperItemBridge>(true);
            if (bridge != null)
                foreach (SuperItem equipped in bridge.EquippedSuperItems)
                    if (equipped != null && !held.Contains(equipped)) held.Add(equipped);
            // Weapon bonuses belong to weapons: the unarmed Default Item (fists) keeps its own values.
            if (manager != null && manager.DefaultItem != null) held.Remove(manager.DefaultItem);

            foreach (SuperItem item in held)
            {
                if (item == null) continue;
                if (!superItems.TryGetValue(item, out Applied applied)) superItems[item] = applied = new Applied { BaseAttack = CurrentAttack(item) };
                float desired = (applied.BaseAttack + damageModifier) * damageDealtMultiplier - applied.BaseAttack;
                AddDamage(item, desired - applied.Damage);
                AddCritical(item, criticalChanceModifier - applied.CriticalChance, criticalMultiplierModifier - applied.CriticalMultiplier);
                applied.Damage = desired;
                applied.CriticalChance = criticalChanceModifier;
                applied.CriticalMultiplier = criticalMultiplierModifier;
            }

            gone.Clear();
            foreach (KeyValuePair<SuperItem, Applied> pair in superItems)
                if (pair.Key == null || !held.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (SuperItem item in gone)
            {
                // An item that left the character (dropped, sold, handed back) returns to its own values.
                if (item != null && superItems.TryGetValue(item, out Applied applied))
                {
                    AddDamage(item, -applied.Damage);
                    AddCritical(item, -applied.CriticalChance, -applied.CriticalMultiplier);
                }
                superItems.Remove(item);
            }
        }

        private float CurrentAttack(SuperItem item)
        {
            Stats itemStats = item != null ? item.GetComponent<Stats>() : null;
            if (itemStats == null) return 0f;
            foreach (Stat stat in itemStats.stats)
                if (stat?.ID != null && stat.ID.name == superItemDamageStat) return stat.Value;
            return 0f;
        }

        private void AddDamage(SuperItem item, float delta)
        {
            if (Mathf.Approximately(delta, 0f)) return;
            Stats itemStats = item.GetComponent<Stats>();
            if (itemStats == null) return;
            foreach (Stat stat in itemStats.stats)
            {
                if (stat == null || stat.ID == null || stat.ID.name != superItemDamageStat) continue;
                // Raise the ceiling first so the value is not clamped; lower the value first for the same reason.
                if (delta > 0f) { stat.MaxValue += delta; stat.Value += delta; }
                else { stat.Value += delta; stat.MaxValue += delta; }
            }
        }

        private static void AddCritical(SuperItem item, float chance, float multiplier)
        {
            if (Mathf.Approximately(chance, 0f) && Mathf.Approximately(multiplier, 0f)) return;
            if (item.actionSets == null) return;
            foreach (ItemActionSet set in item.actionSets)
            {
                if (set?.actions == null) continue;
                foreach (ItemAction action in set.actions)
                {
                    if (action?.processors == null) continue;
                    foreach (ItemProcessor processor in action.processors)
                    {
                        if (processor is not ItemProcessorDamagerCritical critical) continue;
                        // Only local values: a shared variable asset would change every item that uses it.
                        if (critical.criticalChance.UseConstant) critical.criticalChance.Value += chance;
                        if (critical.criticalMult.UseConstant) critical.criticalMult.Value += multiplier;
                    }
                }
            }
        }

#if UNITY_EDITOR
        public void EditorConfigure(Stats target) => stats = target;
#endif
    }
}
