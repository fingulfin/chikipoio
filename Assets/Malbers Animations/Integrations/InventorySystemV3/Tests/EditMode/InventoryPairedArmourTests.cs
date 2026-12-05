using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Armour that covers two slots (PAIRED_ARMOUR_PLAN, rows PI01–PI12): one item, one binding, counted once.</summary>
    public sealed class InventoryPairedArmourTests
    {
        private readonly List<Object> created = new List<Object>();
        private InventoryEquipmentProfile profile;
        private InventoryEquipmentSlotDefinition leftFoot, rightFoot, leftHand, rightHand, cape, head, mainHand;

        [SetUp]
        public void SetUp()
        {
            leftFoot = Slot("left-foot", "Left Foot");
            rightFoot = Slot("right-foot", "Right Foot", InventoryEquipmentSlot.Feet);
            leftHand = Slot("left-hand", "Left Hand");
            rightHand = Slot("right-hand", "Right Hand");
            cape = Slot("cape", "Cape");
            head = Slot("head", "Head", InventoryEquipmentSlot.Head);
            mainHand = Slot("main-hand", "Main Hand", InventoryEquipmentSlot.MainHand, false, InventoryEquipmentPresentationMode.WeaponManager);
            profile = ScriptableObject.CreateInstance<InventoryEquipmentProfile>();
            created.Add(profile);
            profile.EditorSetSlots(new[] { leftFoot, rightFoot, leftHand, rightHand, cape, head, mainHand });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        // ─── Core (PI01–PI04, PI07) ─────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Pair_CoversBothSlots_ButIsOneBinding()
        {
            InventoryItemDefinition boots = Item("boots", "Leather Boots", leftFoot, rightFoot);
            var loadout = new EquipmentLoadout(profile);

            Assert.That(loadout.Equip(boots, "boots-1", "left-foot").Succeeded, Is.True);

            Assert.That(boots.IsMultiSlot, Is.True);
            Assert.That(boots.CoveredSlotIds, Is.EqualTo(new[] { "left-foot", "right-foot" }));
            Assert.That(loadout.GetEquipped("left-foot"), Is.SameAs(boots));
            Assert.That(loadout.GetEquipped("right-foot"), Is.SameAs(boots));
            Assert.That(loadout.GetEquippedInstanceId("right-foot"), Is.EqualTo("boots-1"));
            Assert.That(loadout.IsCovered("right-foot"), Is.True);
            Assert.That(loadout.IsCovered("left-foot"), Is.False);
            Assert.That(loadout.GetSlotsTaken("right-foot"), Is.EqualTo(new[] { "left-foot", "right-foot" }));
            // Counted once: one snapshot (saves, stats, effects), one bag copy lit, one slot for the instance.
            Assert.That(loadout.Capture().Count(), Is.EqualTo(1));
            Assert.That(loadout.CountEquipped("boots"), Is.EqualTo(1));
            Assert.That(loadout.TryGetSlotForInstance("boots-1", out string slot) && slot == "left-foot", Is.True);
        }

        [Test]
        public void PairOverTwoSingles_TakesBothOff_OncePerCopy()
        {
            InventoryItemDefinition leftBoot = Item("left-boot", "Iron Sabaton (Left)", leftFoot);
            InventoryItemDefinition rightBoot = Item("right-boot", "Iron Sabaton (Right)", rightFoot);
            InventoryItemDefinition boots = Item("boots", "Leather Boots", leftFoot, rightFoot);
            var loadout = new EquipmentLoadout(profile);
            loadout.Equip(leftBoot, "l-1", "left-foot");
            loadout.Equip(rightBoot, "r-1", "right-foot");

            Assert.That(loadout.PreviewDisplaced(boots, "boots-1", "left-foot").Count, Is.EqualTo(2));
            InventoryLoadoutOperationResult result = loadout.Equip(boots, "boots-1", "left-foot");

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.Displaced.Select(value => value.InstanceId), Is.EquivalentTo(new[] { "l-1", "r-1" }));
            Assert.That(result.ReplacedItem, Is.SameAs(leftBoot));
            Assert.That(loadout.IsInstanceEquipped("l-1") || loadout.IsInstanceEquipped("r-1"), Is.False);
            Assert.That(loadout.Capture().Single().InstanceId, Is.EqualTo("boots-1"));
        }

        [Test]
        public void SingleOverOneSideOfAPair_TakesTheWholePairOff()
        {
            InventoryItemDefinition gloves = Item("gloves", "Leather Gloves", leftHand, rightHand);
            InventoryItemDefinition gauntlet = Item("gauntlet", "Iron Gauntlet", rightHand);
            var loadout = new EquipmentLoadout(profile);
            loadout.Equip(gloves, "g-1", "left-hand");

            InventoryLoadoutOperationResult result = loadout.Equip(gauntlet, "x-1", "right-hand");

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.Displaced.Single().Definition, Is.SameAs(gloves));
            Assert.That(loadout.GetEquipped("right-hand"), Is.SameAs(gauntlet));
            Assert.That(loadout.GetEquipped("left-hand"), Is.Null, "The other hand is left bare.");
        }

        [Test]
        public void UnequippingEitherSide_TakesThePairOff()
        {
            InventoryItemDefinition boots = Item("boots", "Leather Boots", leftFoot, rightFoot);
            var loadout = new EquipmentLoadout(profile);
            loadout.Equip(boots, "boots-1", "left-foot");

            InventoryLoadoutOperationResult result = loadout.Unequip("right-foot");

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.Item, Is.SameAs(boots));
            Assert.That(loadout.GetEquipped("left-foot"), Is.Null);
            Assert.That(loadout.GetEquipped("right-foot"), Is.Null);
            Assert.That(loadout.Capture(), Is.Empty);
        }

        [Test]
        public void PairWornOutOfItsOwnSlot_CoversOnlyThatSlot_AndWeaponsAreUnchanged()
        {
            InventoryItemDefinition boots = Item("boots", "Leather Boots", leftFoot, rightFoot);
            var loadout = new EquipmentLoadout(profile);
            Assert.That(loadout.SlotsTakenBy(boots, "right-foot"), Is.EqualTo(new[] { "right-foot" }));

            // The same copy still moves between hands instead of duplicating (unchanged behaviour).
            InventoryItemDefinition axe = Item("axe", "Axe", mainHand);
            loadout.Equip(axe, "axe-X", "main-hand");
            Assert.That(loadout.PreviewDisplaced(axe, "axe-X", "main-hand"), Is.Empty);
            Assert.That(loadout.Equip(axe, "axe-X", "main-hand").Code, Is.EqualTo(InventoryLoadoutOperationCode.NoChange));
        }

        [Test]
        public void TryRestore_RejectsAPairOverATakenSlot_AndConflictsNameTheSingle()
        {
            InventoryItemDefinition boots = Item("boots", "Leather Boots", leftFoot, rightFoot);
            InventoryItemDefinition rightBoot = Item("right-boot", "Iron Sabaton (Right)", rightFoot);
            var loadout = new EquipmentLoadout(profile);
            var snapshots = new[]
            {
                new EquipmentSlotSnapshot("left-foot", boots, "boots-1"),
                new EquipmentSlotSnapshot("right-foot", rightBoot, "r-1")
            };

            Assert.That(loadout.TryRestore(snapshots, out string error), Is.False);
            Assert.That(error, Does.Contain("right-foot"));
            var bindings = snapshots.ToDictionary(s => s.SlotId, s => new EquippedItemReference(s.Definition, s.InstanceId));
            Assert.That(loadout.FindCoverageConflicts(bindings), Is.EqualTo(new[] { "right-foot" }));
        }

        // ─── Saves (PI06) ───────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void LoadoutJson_RoundTripsAPair_WithOneEntry_AndTheSchemaUnchanged()
        {
            InventoryItemDefinition boots = Item("boots", "Leather Boots", leftFoot, rightFoot);
            InventoryItemCatalog catalog = Catalog(boots);
            var source = new EquipmentLoadout(profile);
            source.Equip(boots, "boots-1", "left-foot");
            InventoryLoadoutSaveData data = InventoryLoadoutSaveService.CreateData(source, new HotbarBindings(4));
            Assert.That(data.schemaVersion, Is.EqualTo(4));
            Assert.That(data.equipment.Count, Is.EqualTo(1));

            var restored = new EquipmentLoadout(profile);
            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(JsonUtility.ToJson(data), restored, new HotbarBindings(4), catalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(restored.GetEquipped("right-foot"), Is.SameAs(boots));
            Assert.That(restored.IsCovered("right-foot"), Is.True);
        }

        [Test]
        public void LoadoutJson_WithASingleUnderAPair_LoadsAndLeavesTheSingleInTheBag()
        {
            // An older save: Iron Sabaton on the right foot, and boots that (now) cover both feet.
            InventoryItemDefinition boots = Item("boots", "Leather Boots", leftFoot, rightFoot);
            InventoryItemDefinition rightBoot = Item("right-boot", "Iron Sabaton (Right)", rightFoot);
            InventoryItemCatalog catalog = Catalog(boots, rightBoot);
            const string json = "{\"schemaVersion\":4,\"hotbarCapacity\":4,\"activeHotbarIndex\":0,\"equipment\":[" +
                                "{\"slotId\":\"left-foot\",\"slot\":0,\"itemId\":\"boots\",\"instanceId\":\"boots-1\"}," +
                                "{\"slotId\":\"right-foot\",\"slot\":4,\"itemId\":\"right-boot\",\"instanceId\":\"r-1\"}],\"hotbar\":[]}";
            var loadout = new EquipmentLoadout(profile);

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(json, loadout, new HotbarBindings(4), catalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(result.Message, Does.Contain("unequipped"));
            Assert.That(loadout.GetEquipped("right-foot"), Is.SameAs(boots));
            Assert.That(loadout.IsInstanceEquipped("r-1"), Is.False);
        }

        // ─── Names (PI09, PI10) ─────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Coverage_NamesPairsAndOtherCombinations()
        {
            InventoryItemDefinition boots = Item("boots", "Leather Boots", leftFoot, rightFoot);
            InventoryItemDefinition gloves = Item("gloves", "Leather Gloves", leftHand, rightHand);
            InventoryItemDefinition hood = Item("hood", "Hooded Cape", cape, head);
            InventoryItemDefinition single = Item("cap", "Cap", head);

            Assert.That(InventoryEquipmentCoverage.Describe(boots, profile), Is.EqualTo("Both feet"));
            Assert.That(InventoryEquipmentCoverage.Describe(gloves, profile), Is.EqualTo("Both hands"));
            Assert.That(InventoryEquipmentCoverage.Describe(hood, profile), Is.EqualTo("Cape + Head"));
            Assert.That(InventoryEquipmentCoverage.Describe(new[] { "left-lower-leg", "right-lower-leg" }, null), Is.EqualTo("Both lower legs"));
            Assert.That(InventoryEquipmentCoverage.NameWithCoverage(gloves, profile), Is.EqualTo("Leather Gloves (both hands)"));
            Assert.That(InventoryEquipmentCoverage.NameWithCoverage(single, profile), Is.EqualTo("Cap"));
            Assert.That(InventoryLoadoutScreen.FigurePart("right-foot"), Is.EqualTo("Right Leg"));
            Assert.That(InventoryLoadoutScreen.FigurePart("left-hand"), Is.EqualTo("Left Arm"));
            Assert.That(InventoryLoadoutScreen.PrimarySlots.Length, Is.EqualTo(14));
            Assert.That(InventoryLoadoutScreen.PrimarySlots, Does.Contain("left-hand").And.Contain("right-hand"));
        }

        // ─── Editor (PI11, PI12) ────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void CoverageProblem_FlagsWeaponSlotsRepeatsAndItsOwnSlot()
        {
            Assert.That(InventoryV3ArmourPairs.CoverageProblem(Item("boots", "Boots", leftFoot, rightFoot), profile), Is.Null);
            Assert.That(InventoryV3ArmourPairs.CoverageProblem(Item("a", "A", leftHand, mainHand), profile), Does.Contain("weapon slot"));
            Assert.That(InventoryV3ArmourPairs.CoverageProblem(Item("b", "B", leftFoot, leftFoot), profile), Does.Contain("own slot"));
            Assert.That(InventoryV3ArmourPairs.CoverageProblem(Item("c", "C", leftFoot, rightFoot, rightFoot), profile), Does.Contain("twice"));
            InventoryEquipmentSlotDefinition stray = Slot("left-lower-leg", "Left Lower Leg");
            Assert.That(InventoryV3ArmourPairs.CoverageProblem(Item("d", "D", leftFoot, stray), profile), Does.Contain("profile"));
        }

        [Test]
        public void MirroredPairs_AreFoundByMatchingNames_AndPairsAreSkipped()
        {
            InventoryItemDefinition left = Item("l", "Left Iron Boot", leftFoot);
            InventoryItemDefinition right = Item("r", "Iron Boot (Right)", rightFoot);
            InventoryItemDefinition otherRight = Item("o", "Right Leather Boot", rightFoot);
            InventoryItemDefinition gloveL = Item("gl", "Glove_L", leftHand);
            InventoryItemDefinition gloveR = Item("gr", "Glove_R", rightHand);
            InventoryItemDefinition pair = Item("p", "Left Boots", leftFoot, rightFoot);

            List<InventoryV3ArmourPairs.MirroredPair> found = InventoryV3ArmourPairs.FindMirroredPairs(
                new[] { left, right, otherRight, gloveL, gloveR, pair });

            Assert.That(found.Count, Is.EqualTo(2));
            Assert.That(found.Any(p => p.Left == left && p.Right == right && p.Name == "Iron Boots"), Is.True);
            Assert.That(found.Any(p => p.Left == gloveL && p.Right == gloveR && p.Name == "Gloves"), Is.True);
        }

        [Test]
        public void Presets_SetSlotAndAlsoCovers_AndLegacyFeetIsSpotted()
        {
            InventoryItemDefinition item = Item("feet", "Old Boots", null);
            item.EditorSetData("feet", "Old Boots", string.Empty, null, InventoryItemCategory.Armour, InventoryItemRarity.Common,
                false, 1, 1f, false, true, string.Empty, InventoryEquipmentSlot.Feet);
            Assert.That(InventoryV3ArmourPairs.IsLegacyFeetSingle(item, profile), Is.True);

            // FindSlot reads the project; use the test profile's slots through a preset-free path instead.
            item.EditorSetAlsoCovers(new[] { rightFoot });
            var serialized = new UnityEditor.SerializedObject(item);
            serialized.FindProperty("equipmentSlotDefinition").objectReferenceValue = leftFoot;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(InventoryV3ArmourPairs.Match(item).Id, Is.EqualTo("boots"));
            Assert.That(InventoryV3ArmourPairs.IsLegacyFeetSingle(item, profile), Is.False);

            Assert.That(InventoryV3ArmourPairs.Apply(item, InventoryV3ArmourPairs.Presets[0], out _), Is.True);
            Assert.That(item.IsMultiSlot, Is.False, "Single piece clears Also covers.");
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────────────────────────────────

        private InventoryEquipmentSlotDefinition Slot(string id, string label, InventoryEquipmentSlot legacy = InventoryEquipmentSlot.None,
            bool armour = true, InventoryEquipmentPresentationMode mode = InventoryEquipmentPresentationMode.SkinnedMesh)
        {
            var slot = ScriptableObject.CreateInstance<InventoryEquipmentSlotDefinition>();
            created.Add(slot);
            slot.EditorSetData(id, label, legacy, mode, string.Empty, armour);
            return slot;
        }

        private InventoryItemDefinition Item(string id, string name, InventoryEquipmentSlotDefinition slot, params InventoryEquipmentSlotDefinition[] alsoCovers)
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            created.Add(item);
            item.EditorSetData(id, name, string.Empty, null, InventoryItemCategory.Armour, InventoryItemRarity.Common,
                false, 1, 1f, false, true, string.Empty, InventoryEquipmentSlot.None, true, true, 0, 0, 0, true, null, null, null, slot);
            item.EditorSetAlsoCovers(alsoCovers);
            return item;
        }

        private InventoryItemCatalog Catalog(params InventoryItemDefinition[] items)
        {
            var catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            created.Add(catalog);
            catalog.EditorSetItems(items);
            return catalog;
        }
    }
}
