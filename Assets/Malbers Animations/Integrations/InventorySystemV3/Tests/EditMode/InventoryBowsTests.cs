using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using MalbersAnimations.InventorySystem.V3.Malbers;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Bows and arrows: the ammo choice, saving it, the Ammo category, weapon damage, and arrows in bodies.</summary>
    public sealed class InventoryBowsTests
    {
        private readonly List<Object> made = new List<Object>();
        private InventoryAmmoType arrow;
        private InventoryAmmoType bolt;
        private InventoryItemDefinition hunting;
        private InventoryItemDefinition broadhead;
        private InventoryItemDefinition bolts;
        private InventoryItemDefinition stone;

        [SetUp]
        public void Make()
        {
            arrow = Type("arrow", "Arrow");
            bolt = Type("bolt", "Bolt");
            hunting = Ammo("test.hunting", "Hunting Arrows", arrow);
            broadhead = Ammo("test.broadhead", "Broadhead Arrows", arrow);
            bolts = Ammo("test.bolts", "Bolts", bolt);
            stone = Make<InventoryItemDefinition>();
            stone.EditorSetData("test.stone", "Stone", string.Empty, null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 99, 1f, false, true, string.Empty);
        }

        [TearDown]
        public void Clean()
        {
            foreach (Object value in made) if (value != null) Object.DestroyImmediate(value);
            made.Clear();
        }

        private T Make<T>() where T : ScriptableObject
        {
            var value = ScriptableObject.CreateInstance<T>();
            made.Add(value);
            return value;
        }

        private InventoryAmmoType Type(string id, string name)
        {
            var type = Make<InventoryAmmoType>();
            type.SetData(id, name, name + "s");
            return type;
        }

        private InventoryItemDefinition Ammo(string id, string name, InventoryAmmoType type)
        {
            var item = Make<InventoryItemDefinition>();
            item.EditorSetData(id, name, string.Empty, null, InventoryItemCategory.Ammo, InventoryItemRarity.Common, true, 99, 0.05f, false, true, string.Empty);
            item.SetAmmo(type, null);
            return item;
        }

        private InventoryItemCatalog Catalog()
        {
            var catalog = Make<InventoryItemCatalog>();
            catalog.EditorSetItems(new List<InventoryItemDefinition> { hunting, broadhead, bolts, stone });
            return catalog;
        }

        // ─── The ammo choice ────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Active_IsTheFirstOfItsKindInBagOrder_UntilOneIsChosen()
        {
            var bag = new InventoryContainer(8);
            bag.Add(stone, 1);
            bag.Add(broadhead, 5);
            bag.Add(hunting, 20);
            var ammo = new InventoryAmmoSelection(bag);
            Assert.That(ammo.Matching(arrow), Is.EqualTo(new[] { broadhead, hunting }));
            Assert.That(ammo.GetActive(arrow), Is.EqualTo(broadhead));
            Assert.That(ammo.SetActive(hunting), Is.True);
            Assert.That(ammo.GetActive(arrow), Is.EqualTo(hunting));
            Assert.That(ammo.GetActive(bolt), Is.Null, "Nothing of that kind in the bag.");
            Assert.That(ammo.SetActive(bolts), Is.False, "Can't choose ammo the bag doesn't hold.");
            Assert.That(ammo.CountAll(arrow), Is.EqualTo(25));
            ammo.Dispose();
        }

        [Test]
        public void Next_CyclesThroughTheKind_AndNeverChangesTheBag()
        {
            var bag = new InventoryContainer(8);
            bag.Add(hunting, 20);
            bag.Add(broadhead, 5);
            bag.Add(bolts, 7);
            var ammo = new InventoryAmmoSelection(bag);
            Assert.That(ammo.Next(arrow), Is.EqualTo(broadhead));
            Assert.That(ammo.Next(arrow), Is.EqualTo(hunting));
            Assert.That(bag.GetTotalQuantity(hunting.ItemId), Is.EqualTo(20));
            Assert.That(bag.GetTotalQuantity(broadhead.ItemId), Is.EqualTo(5));
            Assert.That(bag.GetTotalQuantity(bolts.ItemId), Is.EqualTo(7));
            ammo.Dispose();
        }

        [Test]
        public void RunningOut_SwitchesToTheNext_AndPickingMoreUpDoesNotStealItBack()
        {
            var bag = new InventoryContainer(8);
            bag.Add(hunting, 3);
            bag.Add(broadhead, 2);
            var ammo = new InventoryAmmoSelection(bag);
            ammo.SetActive(broadhead);
            var reasons = new List<InventoryAmmoSwitchReason>();
            ammo.ActiveChanged += (type, item, reason) => reasons.Add(reason);

            bag.Remove(broadhead.ItemId, 2);
            Assert.That(ammo.GetActive(arrow), Is.EqualTo(hunting));
            Assert.That(reasons, Does.Contain(InventoryAmmoSwitchReason.RanOut));

            bag.Add(broadhead, 10);
            Assert.That(ammo.GetActive(arrow), Is.EqualTo(hunting), "Arrows picked up later don't take the choice back.");
            ammo.Dispose();
        }

        [Test]
        public void Choice_IsSavedByItemId_AndRestored()
        {
            var bag = new InventoryContainer(8);
            bag.Add(hunting, 3);
            bag.Add(broadhead, 2);
            bag.Add(bolts, 4);
            var ammo = new InventoryAmmoSelection(bag);
            ammo.SetActive(broadhead);
            ammo.SetActive(bolts);
            List<string> saved = ammo.Capture();
            Assert.That(saved, Is.EquivalentTo(new[] { broadhead.ItemId, bolts.ItemId }));

            var loaded = new InventoryAmmoSelection(bag);
            loaded.Restore(saved.Concat(new[] { "unknown", stone.ItemId }), Catalog());
            Assert.That(loaded.GetActive(arrow), Is.EqualTo(broadhead));
            Assert.That(loaded.GetActive(bolt), Is.EqualTo(bolts));
            ammo.Dispose();
            loaded.Dispose();
        }

        [Test]
        public void LoadoutSave_CarriesTheChoice_AndOlderSavesLoadWithout()
        {
            var equipment = new EquipmentLoadout();
            var hotbar = new HotbarBindings(8);
            InventoryLoadoutSaveData data = InventoryLoadoutSaveService.CreateData(equipment, hotbar, new[] { broadhead.ItemId });
            Assert.That(data.schemaVersion, Is.EqualTo(4));
            InventoryLoadoutSaveData read = JsonUtility.FromJson<InventoryLoadoutSaveData>(JsonUtility.ToJson(data));
            Assert.That(read.activeAmmo, Is.EqualTo(new[] { broadhead.ItemId }));

            data.schemaVersion = 3;
            data.activeAmmo = null;
            string old = JsonUtility.ToJson(data).Replace(",\"activeAmmo\":null", string.Empty);
            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(old, new EquipmentLoadout(), new HotbarBindings(8), Catalog());
            Assert.That(result.Succeeded, Is.True, result.Message);
        }

        // ─── Category, tab and item data ────────────────────────────────────────────────────────────────────────

        [Test]
        public void AmmoCategory_IsAppended_AndShownInTheWeaponsTab()
        {
            Assert.That((int)InventoryItemCategory.Recipe, Is.EqualTo(6), "Existing category values must never move.");
            Assert.That((int)InventoryItemCategory.Ammo, Is.EqualTo(7));
            Assert.That(InventoryTabCategoryRules.FromItem(hunting), Is.EqualTo(InventoryTabCategory.Weapons));
        }

        [Test]
        public void AmmoFields_ReadBack()
        {
            var bow = Make<InventoryItemDefinition>();
            bow.EditorSetData("test.bow", "Bow", string.Empty, null, InventoryItemCategory.Weapon, InventoryItemRarity.Rare, false, 1, 2f, false, true, string.Empty);
            bow.SetAmmo(null, arrow, 0.5f, null, 2);
            broadhead.SetAmmo(arrow, null, 1.5f, stone);
            Assert.That(bow.IsRangedWeapon && !bow.IsAmmo, Is.True);
            Assert.That(bow.DurabilityPerShot, Is.EqualTo(2));
            Assert.That(broadhead.RecoverChance, Is.EqualTo(1f), "Clamped to 0–1.");
            Assert.That(broadhead.BrokenResult, Is.EqualTo(stone));
        }

        // ─── Weapon damage ──────────────────────────────────────────────────────────────────────────────────────

        private sealed class FixedDamage : IInventoryWeaponDamageSource
        {
            public InventoryItemDefinition Item;
            public bool TryGetBaseDamage(InventoryItemDefinition item, out float damage)
            {
                damage = item == Item ? 20f : 0f;
                return item == Item;
            }
        }

        [Test]
        public void WeaponDamage_IsItsOwnDamagePlusTheInventoryBonus()
        {
            var sword = Make<InventoryItemDefinition>();
            sword.EditorSetData("test.sword", "Sword", string.Empty, null, InventoryItemCategory.Weapon, InventoryItemRarity.Common, false, 1, 2f, false, true, string.Empty);
            var totals = new InventoryStatTotals();
            totals.Add(new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.Damage, 10f) }));
            Assert.That(InventoryWeaponDamage.Total(sword, totals, out float own, out float bonus), Is.EqualTo(10f), "No source: the bonus is the whole number.");

            var source = new FixedDamage { Item = sword };
            InventoryWeaponDamage.Register(source);
            try
            {
                Assert.That(InventoryWeaponDamage.Total(sword, totals, out own, out bonus), Is.EqualTo(30f));
                Assert.That(own, Is.EqualTo(20f));
                Assert.That(bonus, Is.EqualTo(10f));
                Assert.That(InventoryWeaponDamage.HasDamage(stone, new InventoryStatTotals()), Is.False);
            }
            finally { InventoryWeaponDamage.Unregister(source); }
        }

        [Test]
        public void DemoIronSword_ShowsTheSuperItemAttackPlusItsBonus()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MalbersSuperItemCatalog>(InventoryV3PackagePaths.Root + "/Data/InventoryV3SuperItemCatalog.asset");
            var sword = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(InventoryV3PackagePaths.Root + "/Data/Items/IronSword.asset");
            Assert.That(catalog, Is.Not.Null);
            Assert.That(sword, Is.Not.Null);
            var totals = new InventoryInstanceStatService().Compute(sword, sword.MaxDurability, InventoryItemModifications.None);
            Assert.That(InventoryWeaponDamage.Total(sword, totals, out float own, out _), Is.EqualTo(30f),
                "Malbers' Sword (SI) Attack 20 plus the demo's +10.");
            Assert.That(own, Is.EqualTo(20f));
        }

        // ─── Arrows in bodies ───────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void ArrowsShotIntoACreature_JoinItsLoot_GroupedByItem()
        {
            var table = Make<InventoryLootTable>();
            table.EditorSetData(new[] { new InventoryLootTableEntry(stone, 1f, 1, 1) }, 1, 1, false);
            var go = new GameObject("Target");
            try
            {
                var drop = go.AddComponent<InventoryLootDrop>();
                Assert.That(drop.AddRecovered(hunting), Is.False, "No loot table: nothing to join.");
                drop.EditorConfigure(table);
                Assert.That(drop.AddRecovered(hunting), Is.True);
                Assert.That(drop.AddRecovered(hunting, 2), Is.True);
                Assert.That(drop.AddRecovered(broadhead), Is.True);
                Assert.That(drop.RecoveredCount, Is.EqualTo(2), "Hunting Arrows ×3 and Broadhead Arrows ×1.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ─── Health checks ──────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void AmmoWithoutAType_IsFlagged()
        {
            var loose = Make<InventoryItemDefinition>();
            loose.EditorSetData("test.loose", "Loose Arrows", string.Empty, null, InventoryItemCategory.Ammo, InventoryItemRarity.Common, true, 99, 0.05f, false, true, string.Empty);
            InventoryV3ValidationResult result = InventoryV3ContentValidationService.Validate(loose);
            Assert.That(result.Issues.Any(issue => issue.Id == InventoryV3ContentValidationService.AmmoWithoutType), Is.True);
            Assert.That(InventoryV3ContentValidationService.Validate(hunting).Issues.Any(issue => issue.Id == InventoryV3ContentValidationService.AmmoWithoutType), Is.False);
        }
    }
}
