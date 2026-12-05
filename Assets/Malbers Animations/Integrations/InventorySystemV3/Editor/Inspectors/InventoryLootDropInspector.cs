using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryLootDrop)), CanEditMultipleObjects]
    public sealed class InventoryLootDropEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };
        private string lastRoll;

        protected override string Description => "Rolls a loot table when this creature dies";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Field("onDropped")); return; }

            Group(() => Field("lootTable"));
            Group(DrawDelivery);

            if (Foldout("spawnPoint", "Advanced"))
            {
                Group(() =>
                {
                    Field("spawnPoint");
                    Field("healthStat");
                });
            }

            if (serializedObject.isEditingMultipleObjects) return;
            var drop = (InventoryLootDrop)target;
            Tools(
                ("Test roll", drop.LootTable != null, () => lastRoll = TestRoll(drop.LootTable)),
                ("Open table", drop.LootTable != null, () => Selection.activeObject = drop.LootTable),
                ("Drop now", Application.isPlaying, () => drop.Drop()));
            if (!string.IsNullOrEmpty(lastRoll)) EditorGUILayout.HelpBox(lastRoll, MessageType.None);
        }

        private void DrawDelivery()
        {
            Field("delivery");

            // Only the setting for the delivery this object resolves to is shown (Automatic resolves per object).
            var resolved = new HashSet<InventoryLootDelivery>(targets.Cast<InventoryLootDrop>().Select(drop => drop.ResolvedDelivery));
            Field("scatterRadius", show: resolved.Contains(InventoryLootDelivery.ScatteredWorldDrops));
            Field("bagPrefab", show: resolved.Contains(InventoryLootDelivery.SingularLootBag));
            Field("removeBodyWhenLooted", show: resolved.Contains(InventoryLootDelivery.LootableBody));

            if (serializedObject.isEditingMultipleObjects) return;
            string info = DeliveryInfo((InventoryLootDrop)target);
            if (info != null) EditorGUILayout.HelpBox(info, MessageType.Info);
        }

        private static string DeliveryInfo(InventoryLootDrop drop)
        {
            InventoryLootDeathInfo death = drop.DeathInfo;
            var lines = new List<string>();
            if (death.Found) lines.Add($"Drops when {death.Description}.");
            if (drop.Delivery == InventoryLootDelivery.Automatic)
                lines.Add($"Automatic → {Describe(drop.ResolvedDelivery)}" +
                    (death.KeepsBody ? " (this creature keeps its body)." : " (this object leaves no body)."));
            else if (drop.Delivery == InventoryLootDelivery.DirectAutoLoot)
                lines.Add("Anything that doesn't fit in the inventory is scattered.");
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        private static string TestRoll(InventoryLootTable table)
        {
            IReadOnlyList<InventoryLootRoll> rolls = table.Roll(Random.Range(1, int.MaxValue));
            return rolls.Count == 0 ? "Nothing dropped." : string.Join("\n", rolls.Select(LootSimulation.Label));
        }

        private static string Describe(InventoryLootDelivery delivery)
        {
            switch (delivery)
            {
                case InventoryLootDelivery.LootableBody: return "lootable body";
                case InventoryLootDelivery.SingularLootBag: return "loot bag";
                case InventoryLootDelivery.DirectAutoLoot: return "straight into the inventory";
                default: return "scattered on the ground";
            }
        }
    }
}
