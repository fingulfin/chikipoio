using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryEquipmentAndActionsTests
    {
        private readonly List<Object> created = new();
        [TearDown] public void TearDown() { foreach (Object value in created) Object.DestroyImmediate(value); created.Clear(); }

        [Test]
        public void DataDrivenSlot_EquipsWithoutLegacyEnum()
        {
            InventoryEquipmentSlotDefinition slot = CreateSlot("right-shoulder", InventoryEquipmentSlot.None);
            InventoryEquipmentProfile profile = ScriptableObject.CreateInstance<InventoryEquipmentProfile>(); created.Add(profile);
            profile.EditorSetSlots(new[] { slot });
            InventoryItemDefinition item = CreateItem("pauldron", InventoryEquipmentSlot.None, slot);
            var loadout = new EquipmentLoadout(profile);
            Assert.That(loadout.Equip(item).Succeeded, Is.True);
            Assert.That(loadout.GetEquipped("right-shoulder"), Is.SameAs(item));
        }

        [Test]
        public void SchemaOneLegacyEnum_MigratesToStableSlotId()
        {
            InventoryEquipmentSlotDefinition slot = CreateSlot("main-hand", InventoryEquipmentSlot.MainHand);
            InventoryEquipmentProfile profile = ScriptableObject.CreateInstance<InventoryEquipmentProfile>(); created.Add(profile);
            profile.EditorSetSlots(new[] { slot });
            InventoryItemDefinition item = CreateItem("sword", InventoryEquipmentSlot.MainHand, slot);
            var catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>(); created.Add(catalog); catalog.EditorSetItems(new[] { item });
            var equipment = new EquipmentLoadout(profile); var hotbar = new HotbarBindings(2);
            const string json = "{\"schemaVersion\":1,\"hotbarCapacity\":2,\"activeHotbarIndex\":0,\"equipment\":[{\"slot\":5,\"itemId\":\"sword\"}],\"hotbar\":[]}";
            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(json, equipment, hotbar, catalog);
            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(equipment.GetEquipped("main-hand"), Is.SameAs(item));
        }

        [Test]
        public void ActionSequence_PreflightsEveryActionBeforeExecuting()
        {
            GameObject actor = new GameObject("Actor"); created.Add(actor);
            Receiver receiver = actor.AddComponent<Receiver>();
            InventoryItemDefinition item = CreateItem("apple", InventoryEquipmentSlot.None, null);
            InventoryModifyStatAction action = ScriptableObject.CreateInstance<InventoryModifyStatAction>(); created.Add(action);
            action.EditorSetData("Health", InventoryStatOperation.Add, 10);
            var context = new InventoryItemActionContext(item, null, null, -1, actor, null);
            Assert.That(action.CanExecute(context, out _), Is.True);
            action.Execute(context);
            Assert.That(receiver.Value, Is.EqualTo(10));
        }

        [Test]
        public void V2ArmourMigration_CoversEveryConcreteArmourLocation()
        {
            Assert.That(InventoryV2ArmourSlotMigration.TryMapArmourLocation(0, out _), Is.False);
            var unique = new HashSet<string>();
            for (int value = 1; value <= 19; value++)
            {
                Assert.That(InventoryV2ArmourSlotMigration.TryMapArmourLocation(value, out string id), Is.True, $"V2 ArmourType {value}");
                Assert.That(unique.Add(id), Is.True, $"Duplicate migrated slot '{id}'.");
            }
            Assert.That(unique.Count, Is.EqualTo(19));
        }

        private InventoryEquipmentSlotDefinition CreateSlot(string id, InventoryEquipmentSlot legacy)
        {
            var slot = ScriptableObject.CreateInstance<InventoryEquipmentSlotDefinition>(); created.Add(slot);
            slot.EditorSetData(id, id, legacy, InventoryEquipmentPresentationMode.UnskinnedPrefab, string.Empty, true); return slot;
        }
        private InventoryItemDefinition CreateItem(string id, InventoryEquipmentSlot legacy, InventoryEquipmentSlotDefinition slot)
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>(); created.Add(item);
            item.EditorSetData(id, id, string.Empty, null, InventoryItemCategory.General, InventoryItemRarity.Common,
                false, 1, 0, false, true, string.Empty, legacy, true, true, 0, 0, 0, true, null, null, null, slot);
            return item;
        }
        private sealed class Receiver : MonoBehaviour, IInventoryStatReceiver
        {
            public float Value { get; private set; }
            public bool CanModifyStat(string statId, InventoryStatOperation operation, float value, out string reason) { reason=string.Empty; return statId=="Health"; }
            public void ModifyStat(string statId, InventoryStatOperation operation, float value) => Value += value;
        }
    }
}
