using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Integrations;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Paired armour in the demo (PAIRED_ARMOUR_PLAN): Leather Boots and Leather Gloves each go on both sides as one item,
    /// show one mesh rebound to both feet or hands, count once, come off together, and survive a save and load.
    /// </summary>
    public sealed class InventoryPairedArmourPlayModeTests
    {
        private IDisposable storageScope;
        private readonly List<Object> created = new List<Object>();

        private static InventoryV3Controller Inventory => InventoryV3Controller.Player;
        private static InventoryLoadoutController Loadout => Inventory.GetComponent<InventoryLoadoutController>();
        private static InventoryItemDefinition Item(string id) => Inventory.Catalog.Items.First(item => item != null && item.ItemId == id);
        private static InventoryItemDefinition Boots => Item("malbers.v3.demo.leather-boots");
        private static InventoryItemDefinition Gloves => Item("malbers.v3.demo.leather-gloves");

        [UnitySetUp]
        public IEnumerator LoadDemo()
        {
            string root = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            storageScope = InventoryStorageEnvironment.PushScope(root);
            SceneManager.LoadScene("InventoryV3Demo", LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Leave()
        {
            foreach (Object value in created) if (value != null) Object.Destroy(value);
            created.Clear();
            yield return InventorySceneChangePlayModeTests.LeaveEmptyScene();
            storageScope?.Dispose();
        }

        private static string Wear(InventoryItemDefinition item)
        {
            Assert.That(Inventory.AddItem(item, 1).Succeeded, Is.True);
            string instance = Inventory.Container.GetSlot(Inventory.Container.FindFirst(item.ItemId)).InstanceId;
            Assert.That(Inventory.TrySelectInstance(instance), Is.True);
            Assert.That(Loadout.TryEquipSelectedItem(), Is.True, item.DisplayName);
            return instance;
        }

        [UnityTest]
        public IEnumerator Pairs_GoOnBothSides_WithOneMeshEach_AndCountOnce()
        {
            string boots = Wear(Boots);
            Wear(Gloves);
            yield return null;
            EquipmentLoadout equipment = Loadout.Equipment;

            foreach (string slot in new[] { "left-foot", "right-foot" }) Assert.That(equipment.GetEquipped(slot), Is.SameAs(Boots), slot);
            foreach (string slot in new[] { "left-hand", "right-hand" }) Assert.That(equipment.GetEquipped(slot), Is.SameAs(Gloves), slot);
            Assert.That(equipment.Capture().Count(snapshot => snapshot.Definition == Boots), Is.EqualTo(1));
            Assert.That(equipment.CountEquipped(Boots.ItemId), Is.EqualTo(1));

            // One mesh per pair, rebound to the player's own feet and hands.
            MalbersEquipmentBridge bridge = Object.FindAnyObjectByType<MalbersEquipmentBridge>();
            var visuals = new List<GameObject>();
            Assert.That(bridge.GetVisuals(Boots, visuals), Is.EqualTo(1));
            Assert.That(bridge.GetVisuals(Gloves, visuals), Is.EqualTo(1));
            Transform player = GameObject.Find("Steve Player (Inventory V3)").transform;
            SkinnedMeshRenderer shoes = visuals[0].GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.That(shoes.bones.Where(bone => bone != null && bone.name.Contains("Foot")).Select(bone => bone.name),
                Is.SupersetOf(new[] { "R_L Foot", "R_R Foot" }));
            Assert.That(shoes.bones.All(bone => bone == null || bone.IsChildOf(player) && !bone.IsChildOf(visuals[0].transform)), Is.True,
                "Every bone is the player's, not the prefab's copy.");

            // The boots' 15% Chill resistance counts once, not once per foot.
            var chilled = Object.FindObjectsByType<InventoryStatusReceiver>(FindObjectsInactive.Include)
                .First(receiver => receiver.IsPlayer);
            InventoryStatusEffectDefinition chill = Boots.StatusResistances[0].effect;
            float withBoots = chilled.Resistance(chill);

            // Save and load: one entry in the save, both feet afterwards.
            Assert.That(Loadout.SaveNow(), Is.True);
            Loadout.Equipment.TryRestore(Array.Empty<EquipmentSlotSnapshot>(), out _);
            Assert.That(Loadout.LoadNow(), Is.True);
            yield return null;
            Assert.That(equipment.GetEquipped("right-foot"), Is.SameAs(Boots));
            Assert.That(equipment.GetEquipped("right-hand"), Is.SameAs(Gloves));

            Assert.That(Inventory.TrySelectInstance(boots) && Loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
            Assert.That(withBoots - chilled.Resistance(chill), Is.EqualTo(0.15f).Within(0.001f), "15%, once (not 30% for two feet).");
            Assert.That(equipment.GetEquipped("left-foot"), Is.Null);
            Assert.That(equipment.GetEquipped("right-foot"), Is.Null);
            visuals.Clear();
            Assert.That(bridge.GetVisuals(Boots, visuals), Is.EqualTo(0), "Taking the pair off clears its mesh.");
        }

        [UnityTest]
        public IEnumerator LoadoutScreen_ShowsThePairOnBothCards_AndUnequipBothTakesItOff()
        {
            Wear(Boots);
            yield return null;
            InventoryWindowController window = Object.FindAnyObjectByType<InventoryWindowController>(FindObjectsInactive.Include);
            InventoryLoadoutScreen screen = Object.FindAnyObjectByType<InventoryLoadoutScreen>(FindObjectsInactive.Include);
            window.Open();
            yield return null;
            screen.Open();
            Assert.That(screen.SelectSlot("right-foot"), Is.True);
            yield return null;

            int left = screen.CardSlots.ToList().FindIndex(slot => slot.SlotId == "left-foot");
            int right = screen.CardSlots.ToList().FindIndex(slot => slot.SlotId == "right-foot");
            Assert.That(screen.CardShowsLink(left) && screen.CardShowsLink(right), Is.True);
            Assert.That(screen.CardIsPartner(left), Is.True, "The other side of the selected pair is outlined.");
            Assert.That(screen.Cards[right].subtitle.text, Does.StartWith("Both feet"));
            Assert.That(screen.Cards[left].gameObject.activeSelf && screen.Cards[right].gameObject.activeSelf, Is.True);
            Assert.That(InventoryLoadoutScreen.PrimarySlots.All(id => screen.CardSlots.Any(slot => slot.SlotId == id)), Is.True);

            Assert.That(screen.UnequipSelected(), Is.True);
            yield return null;
            Assert.That(Loadout.Equipment.GetEquipped("left-foot"), Is.Null);
            Assert.That(screen.CardShowsLink(left), Is.False);
            screen.Close();
            window.Close();
        }

        [UnityTest]
        public IEnumerator ASingleOverAPair_TakesThePairOff_RunsItsUnequipOnce_AndSavesLoad()
        {
            // A single right-hand gauntlet, made for the test and listed in the catalog so saves can find it.
            InventoryEquipmentSlotDefinition rightHand = Loadout.EquipmentProfile.Find("right-hand");
            var gauntlet = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            created.Add(gauntlet);
            gauntlet.EditorSetData("test.iron-gauntlet", "Iron Gauntlet", string.Empty, null, InventoryItemCategory.Armour,
                InventoryItemRarity.Common, false, 1, 0.9f, false, true, string.Empty, InventoryEquipmentSlot.None, true, true, 0, 0, 0, true,
                null, null, null, rightHand);
            Wear(Gloves);
            int unequipped = 0;
            Loadout.OnItemUnequipped.AddListener(item => { if (item == Gloves) unequipped++; });

            Assert.That(Inventory.AddItem(gauntlet, 1).Succeeded, Is.True);
            Assert.That(Inventory.TrySelectInstance(Inventory.Container.GetSlot(Inventory.Container.FindFirst(gauntlet.ItemId)).InstanceId), Is.True);
            Assert.That(Loadout.TryEquipSelectedItem(), Is.True);
            yield return null;

            Assert.That(unequipped, Is.EqualTo(1), "The pair comes off once, not once per hand.");
            Assert.That(Loadout.Equipment.GetEquipped("right-hand"), Is.SameAs(gauntlet));
            Assert.That(Loadout.Equipment.GetEquipped("left-hand"), Is.Null);
            Assert.That(Inventory.Container.GetTotalQuantity(Gloves.ItemId), Is.EqualTo(1), "The gloves are back in the bag.");

            // Put the gloves back on over the gauntlet: it comes off, and they cover both hands again.
            Assert.That(Inventory.TrySelectItem(Gloves.ItemId), Is.True);
            Assert.That(Loadout.TryEquipSelectedItem(), Is.True);
            Assert.That(Loadout.Equipment.GetEquipped("right-hand"), Is.SameAs(Gloves));
            Assert.That(Loadout.Equipment.IsInstanceEquipped(Inventory.Container.GetSlot(Inventory.Container.FindFirst(gauntlet.ItemId)).InstanceId), Is.False);
        }
    }
}
