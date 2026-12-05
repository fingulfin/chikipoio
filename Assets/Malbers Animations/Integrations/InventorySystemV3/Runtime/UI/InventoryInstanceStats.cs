using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Applies what each equipped instance contributes (base stats, enhancement, gems, runes, rune words, enchantment)
    /// to the actor's stat and combat receivers. It works in deltas: equipping applies, unequipping reverts, and a
    /// change to an equipped item's modifications or durability reverts the old contribution and applies the new one,
    /// so stats always return exactly to baseline. Authored equip and unequip actions are separate and unchanged.
    /// </summary>
    [InventoryDescription("Applies the stat bonuses of upgraded equipment to a character")]
    [DisallowMultipleComponent]
    public sealed class InventoryInstanceStats : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryLoadoutController loadout;
        [Tooltip("Object whose stat and combat receivers get the bonuses, usually the player.")]
        [SerializeField] private GameObject actor;
        [Tooltip("Component implementing IInventoryModificationRules, usually the workbench's modification catalog. " +
                 "Empty applies base stats only.")]
        [SerializeField] private Object rulesProvider;

        private readonly Dictionary<string, InventoryStatTotals> applied = new Dictionary<string, InventoryStatTotals>(System.StringComparer.Ordinal);
        private readonly InventoryInstanceStatService service = new InventoryInstanceStatService();
        private EquipmentLoadout boundEquipment;
        private InventoryContainer boundContainer;

        public InventoryInstanceStatService Service => service;
        public GameObject Actor => actor;

        /// <summary>Everything currently applied, summed over all equipped instances.</summary>
        public InventoryStatTotals TotalApplied
        {
            get
            {
                var total = new InventoryStatTotals();
                foreach (InventoryStatTotals value in applied.Values) total.Add(value);
                return total;
            }
        }

        public InventoryStatTotals GetApplied(string instanceId) =>
            instanceId != null && applied.TryGetValue(instanceId, out InventoryStatTotals value) ? value : new InventoryStatTotals();

        public void Configure(InventoryV3Controller controller, InventoryLoadoutController loadoutController, GameObject statActor,
            Object rules = null)
        {
            RevertAll();
            Unbind();
            inventory = controller;
            loadout = loadoutController;
            actor = statActor;
            rulesProvider = rules;
            if (isActiveAndEnabled && Application.isPlaying) Bind();
        }

        public void SetRules(IInventoryModificationRules rules)
        {
            service.Rules = rules;
            Refresh();
        }

        private void OnEnable()
        {
            if (service.Rules == null) service.Rules = rulesProvider as IInventoryModificationRules;
            Bind();
        }

        private void Start() => Bind();

        private void OnDisable()
        {
            Unbind();
            RevertAll();
        }

        private void Bind()
        {
            EquipmentLoadout equipment = loadout != null ? loadout.Equipment : null;
            InventoryContainer container = inventory != null ? inventory.Container : null;
            if (!ReferenceEquals(equipment, boundEquipment))
            {
                if (boundEquipment != null) boundEquipment.Changed -= Refresh;
                boundEquipment = equipment;
                if (boundEquipment != null) boundEquipment.Changed += Refresh;
            }

            if (!ReferenceEquals(container, boundContainer))
            {
                if (boundContainer != null) boundContainer.Changed -= Refresh;
                boundContainer = container;
                if (boundContainer != null) boundContainer.Changed += Refresh;
            }

            Refresh();
        }

        private void Unbind()
        {
            if (boundEquipment != null) boundEquipment.Changed -= Refresh;
            if (boundContainer != null) boundContainer.Changed -= Refresh;
            boundEquipment = null;
            boundContainer = null;
        }

        /// <summary>Brings the applied bonuses in line with what is equipped now.</summary>
        public void Refresh()
        {
            if (boundEquipment == null || boundContainer == null) return;
            var desired = new Dictionary<string, InventoryStatTotals>(System.StringComparer.Ordinal);
            foreach (EquipmentSlotSnapshot equipped in boundEquipment.Capture())
            {
                if (string.IsNullOrEmpty(equipped.InstanceId) ||
                    !boundContainer.TryGetByInstanceId(equipped.InstanceId, out _, out InventorySlotState slot)) continue;
                InventoryStatTotals totals = service.Compute(slot);
                if (!totals.IsEmpty) desired[equipped.InstanceId] = totals;
            }

            foreach (string instanceId in applied.Keys.Union(desired.Keys).ToList())
            {
                applied.TryGetValue(instanceId, out InventoryStatTotals before);
                desired.TryGetValue(instanceId, out InventoryStatTotals after);
                Send(InventoryStatTotals.Difference(before ?? new InventoryStatTotals(), after ?? new InventoryStatTotals()));
                if (after != null) applied[instanceId] = after;
                else applied.Remove(instanceId);
            }
        }

        private void RevertAll()
        {
            foreach (InventoryStatTotals value in applied.Values)
            {
                var negative = new InventoryStatTotals();
                negative.Add(value, -1f);
                Send(negative);
            }

            applied.Clear();
        }

        private void Send(InventoryStatTotals delta)
        {
            if (delta == null || actor == null) return;
            var stats = InventoryActionReceiverUtility.Find<IInventoryStatReceiver>(actor);
            var combat = InventoryActionReceiverUtility.Find<IInventoryCombatModifierReceiver>(actor);
            foreach (KeyValuePair<string, float> pair in delta.Stats)
                if (!Mathf.Approximately(pair.Value, 0f)) stats?.ModifyStat(pair.Key, InventoryStatOperation.Add, pair.Value);
            foreach (KeyValuePair<InventoryCombatModifier, float> pair in delta.Combat)
                if (!Mathf.Approximately(pair.Value, 0f)) combat?.ModifyCombat(pair.Key, pair.Value);
        }
    }
}
