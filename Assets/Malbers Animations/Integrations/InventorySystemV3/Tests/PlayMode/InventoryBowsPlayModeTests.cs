using System;
using System.Collections;
using System.IO;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using MalbersAnimations.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Bows and arrows in the demo: the Pouch fires the chosen arrows with their own projectile, every shot comes out of the
    /// bag, arrows carry their damage and are picked up again, and the HUD counts them.
    /// </summary>
    public sealed class InventoryBowsPlayModeTests
    {
        private IDisposable storageScope;

        private static InventoryV3Controller Inventory => InventoryV3Controller.Player;
        private static InventoryLoadoutController Loadout => Inventory.GetComponent<InventoryLoadoutController>();
        private static InventoryItemDefinition Item(string id) => Inventory.Catalog.Items.First(item => item != null && item.ItemId == id);
        private static InventoryItemDefinition Hunting => Item("malbers.v3.demo.hunting-arrows");
        private static InventoryItemDefinition Broadhead => Item("malbers.v3.demo.broadhead-arrows");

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
            yield return InventorySceneChangePlayModeTests.LeaveEmptyScene();
            storageScope?.Dispose();
        }

        private static (MalbersPouchBridge bridge, PouchManager pouch, ProjectileID arrow) Pouch()
        {
            MalbersPouchBridge bridge = Object.FindAnyObjectByType<MalbersPouchBridge>();
            PouchManager pouch = bridge.GetComponent<PouchManager>();
            ProjectileID arrow = pouch.D_Ammo.Keys.First(id => id != null && id.name == "Arrow");
            return (bridge, pouch, arrow);
        }

        // The spike (BA-D4): the one Arrow reserve an unedited Malbers bow fires is fed by the chosen arrows, count and projectile.
        [UnityTest]
        public IEnumerator ChoosingArrows_FeedsTheReserve_WithTheirOwnProjectileAndPool()
        {
            (MalbersPouchBridge bridge, PouchManager pouch, ProjectileID arrow) = Pouch();
            Assert.That(Inventory.AddItem(Broadhead.ItemId, 10).Succeeded, Is.True);
            yield return null;
            Ammo entry = pouch.GetProjectile(arrow);
            Loadout.Ammo.SetActive(Hunting);
            yield return null;
            Assert.That(entry.Total, Is.EqualTo(Inventory.Container.GetTotalQuantity(Hunting.ItemId)));
            Assert.That(entry.projectile.name, Does.Contain("Hunting Arrow"));

            Assert.That(Loadout.Ammo.SetActive(Broadhead), Is.True);
            yield return null;
            Assert.That(bridge.ActiveAmmo(arrow), Is.EqualTo(Broadhead));
            Assert.That(entry.Total, Is.EqualTo(10));
            Assert.That(entry.projectile.name, Does.Contain("Broadhead Arrow"));
            GameObject pooled = entry.Pool.Get();
            Assert.That(pooled.GetComponent<MProjectile>().name, Does.Contain("Broadhead Arrow"), "The pool hands out the chosen arrow's projectile.");
            entry.Pool.Release(pooled);
        }

        [UnityTest]
        public IEnumerator Shots_ComeOutOfTheChosenArrows_AndTheNextKindTakesOver()
        {
            (MalbersPouchBridge _, PouchManager pouch, ProjectileID arrow) = Pouch();
            int hunting = Inventory.Container.GetTotalQuantity(Hunting.ItemId);
            Assert.That(Inventory.AddItem(Broadhead.ItemId, 2).Succeeded, Is.True);
            Loadout.Ammo.SetActive(Broadhead);
            yield return null;

            pouch.Ammo_Reduce(arrow, 1);
            yield return null;
            Assert.That(Inventory.Container.GetTotalQuantity(Broadhead.ItemId), Is.EqualTo(1));
            pouch.Ammo_Reduce(arrow, 1);
            yield return null;
            yield return null;
            Assert.That(Inventory.Container.GetTotalQuantity(Broadhead.ItemId), Is.EqualTo(0));
            Assert.That(Inventory.Container.GetTotalQuantity(Hunting.ItemId), Is.EqualTo(hunting), "The hunting arrows were not touched.");
            Assert.That(Loadout.Ammo.GetActive(Hunting.AmmoType), Is.EqualTo(Hunting));
            Assert.That(pouch.GetProjectile(arrow).Total, Is.EqualTo(hunting), "The reserve now holds the hunting arrows.");
        }

        [UnityTest]
        public IEnumerator Arrow_AddsItsDamage_AndAPooledArrowStartsFreshEveryShot()
        {
            (MalbersPouchBridge bridge, PouchManager pouch, ProjectileID arrow) = Pouch();
            Assert.That(Inventory.AddItem(Broadhead.ItemId, 5).Succeeded, Is.True);
            Loadout.Ammo.SetActive(Broadhead);
            yield return null;
            Ammo entry = pouch.GetProjectile(arrow);
            MalbersInventoryStatReceiver receiver = bridge.GetComponentInChildren<MalbersInventoryStatReceiver>();
            float weaponBonus = receiver != null ? receiver.DamageModifier : 0f;

            pouch.Ammo_Reduce(arrow, 1); // the shot is paid for...
            GameObject shot = entry.Pool.Get(); // ...then the processor takes a projectile and fires it, in the same frame
            var projectile = shot.GetComponent<MProjectile>();
            var arrowBridge = shot.GetComponent<MalbersArrowBridge>();
            float authored = projectile.statModifier.MinValue.Value;
            projectile.UserGo = bridge.gameObject;
            projectile.OnFire.Invoke();
            Assert.That(arrowBridge.Ammo, Is.EqualTo(Broadhead));
            Assert.That(arrowBridge.TookWeaponAttack, Is.False);
            Assert.That(arrowBridge.AddedDamage, Is.EqualTo(5f + weaponBonus).Within(0.001f));
            Assert.That(projectile.statModifier.MinValue.Value, Is.EqualTo(authored + 5f + weaponBonus).Within(0.001f));

            entry.Pool.Release(shot);
            GameObject again = entry.Pool.Get();
            Assert.That(again, Is.SameAs(shot), "The pool reuses the arrow.");
            Assert.That(again.GetComponent<MProjectile>().statModifier.MinValue.Value, Is.EqualTo(authored).Within(0.001f),
                "A pooled arrow never keeps an earlier shot's damage.");
            entry.Pool.Release(again);
        }

        [UnityTest]
        public IEnumerator StuckArrow_IsPickedUp_AndOneInTheLootDummyJoinsItsLoot()
        {
            (MalbersPouchBridge bridge, PouchManager pouch, ProjectileID arrow) = Pouch();
            Loadout.Ammo.SetActive(Hunting);
            yield return null;
            Ammo entry = pouch.GetProjectile(arrow);
            Hunting.SetAmmo(Hunting.AmmoType, null, 1f, Hunting.BrokenResult); // always comes back, for the test
            try
            {
                int before = Inventory.Container.GetTotalQuantity(Hunting.ItemId);
                pouch.Ammo_Reduce(arrow, 1);
                GameObject shot = entry.Pool.Get();
                var projectile = shot.GetComponent<MProjectile>();
                projectile.UserGo = bridge.gameObject;
                projectile.OnFire.Invoke();
                var ground = new GameObject("Ground");
                projectile.OnHit.Invoke(ground.transform);
                var arrowBridge = shot.GetComponent<MalbersArrowBridge>();
                Assert.That(arrowBridge.WaitingForPickup, Is.True);
                Assert.That(arrowBridge.TryPickUp(), Is.True);
                Assert.That(Inventory.Container.GetTotalQuantity(Hunting.ItemId), Is.EqualTo(before), "Fired, then picked up again.");
                Object.Destroy(ground);

                InventoryLootDrop dummy = Object.FindObjectsByType<InventoryLootDrop>().First(drop => drop.LootTable != null);
                int recovered = dummy.RecoveredCount;
                pouch.Ammo_Reduce(arrow, 1);
                GameObject second = entry.Pool.Get();
                var secondProjectile = second.GetComponent<MProjectile>();
                secondProjectile.UserGo = bridge.gameObject;
                secondProjectile.OnFire.Invoke();
                secondProjectile.OnHit.Invoke(dummy.transform);
                Assert.That(dummy.RecoveredCount, Is.EqualTo(recovered + 1), "It waits in the dummy's loot.");
                Assert.That(second.GetComponent<MalbersArrowBridge>().WaitingForPickup, Is.False);
            }
            finally { Hunting.SetAmmo(Hunting.AmmoType, null, 0.5f, Hunting.BrokenResult); }
        }

        [UnityTest]
        public IEnumerator EmberBow_ArrowsSetWhatTheyHitBurning_WhateverArrowsAreLoaded()
        {
            (MalbersPouchBridge bridge, PouchManager pouch, ProjectileID arrow) = Pouch();
            MalbersEnchantmentEffects effects = bridge.GetComponentInChildren<MalbersEnchantmentEffects>();
            Assert.That(effects, Is.Not.Null);
            InventoryItemDefinition bow = Item("malbers.v3.demo.hunter-bow");
            Inventory.Container.Add(bow, 1);
            string instance = Inventory.Container.Slots.Last(slot => !slot.IsEmpty && slot.Definition == bow).InstanceId;
            Assert.That(Inventory.Container.SetModifications(instance,
                new InventoryItemModifications(0, null, null, "malbers.v3.demo.enchantment.ember", 0)).Succeeded, Is.True);
            Assert.That(Inventory.TrySelectInstance(instance) && Loadout.TryEquipSelectedItem(), Is.True);
            Assert.That(Inventory.AddItem(Broadhead.ItemId, 3).Succeeded, Is.True);
            Loadout.Ammo.SetActive(Broadhead);
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until && !bridge.TryGetDrawnWeapon(out _, out _, out _)) yield return null;
            effects.Refresh();

            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            Assert.That(bag, Is.Not.Null, "The demo has a dummy bag to hit.");
            Ammo entry = pouch.GetProjectile(arrow);
            pouch.Ammo_Reduce(arrow, 1);
            GameObject shot = entry.Pool.Get();
            var projectile = shot.GetComponent<MProjectile>();
            projectile.UserGo = bridge.gameObject;
            projectile.OnFire.Invoke();
            projectile.OnHit.Invoke(bag.transform);
            var status = InventoryStatusEffects.ResolveRoot(bag).GetComponent<InventoryStatusReceiver>();
            Assert.That(status, Is.Not.Null);
            Assert.That(status.ActiveEffects.Any(effect => effect.Definition.DisplayName == "Burning"), Is.True,
                "The bow's Ember rides on a Broadhead arrow.");
            entry.Pool.Release(shot);
        }

        [UnityTest]
        public IEnumerator DetailsPanel_LeadsWithTheWeaponsFullDamage()
        {
            InventoryMainWindowScreen screen = Inventory.GetComponentInChildren<InventoryMainWindowScreen>(true);
            InventoryWindowController window = Inventory.GetComponentInChildren<InventoryWindowController>(true);
            Assert.That(screen, Is.Not.Null);
            window.Open();
            yield return null;
            InventoryItemDefinition sword = Item("malbers.v3.demo.iron-sword");
            if (Inventory.Container.GetTotalQuantity(sword.ItemId) == 0) Inventory.Container.Add(sword, 1);
            string instance = Inventory.Container.Slots.First(slot => !slot.IsEmpty && slot.Definition == sword).InstanceId;
            Assert.That(Inventory.TrySelectInstance(instance), Is.True);
            screen.Refresh();
            yield return null;
            Assert.That(screen.Detail.chips.Any(chip => chip.gameObject.activeInHierarchy && chip.text.StartsWith("Damage")), Is.False,
                "Damage is in the breakdown, so there's no chip repeating it.");
            InventoryKitFacts facts = screen.Detail.breakdown;
            Assert.That(facts.labels[0].text, Is.EqualTo("Damage"), "Damage leads the breakdown.");
            Assert.That(facts.values[0].text, Does.StartWith("30"), "Sword (SI) Attack 20 plus the demo's +10.");
            Assert.That(screen.Detail.breakdown.transform.GetSiblingIndex(), Is.EqualTo(screen.Detail.chipsRoot.GetSiblingIndex() + 1),
                "The breakdown sits right under the chips.");
            Assert.That(screen.Detail.GetComponentInParent<UnityEngine.UI.ScrollRect>().verticalScrollbar, Is.Not.Null);
            window.Close();
        }

        [UnityTest]
        public IEnumerator Bow_IsHeldInTheLeftHand_AndTheDemoPlayerMatchesTheSuperItemTemplate()
        {
            (MalbersPouchBridge bridge, PouchManager _, ProjectileID _) = Pouch();
            GameObject player = bridge.gameObject;
            Assert.That(player.GetComponent<Animator>().runtimeAnimatorController.name, Is.EqualTo("AC Human v6"),
                "The Super Item controller, with its bow arm and mode layers.");
            var animal = player.GetComponent<MalbersAnimations.Controller.MAnimal>();
            var bowMode = animal.modes.First(mode => mode.ID != null && mode.ID.name == "Bow");
            Assert.That(bowMode.Active, Is.True, "The Bow mode the bow's actions play.");

            InventoryItemDefinition bow = Item("malbers.v3.demo.hunter-bow");
            Inventory.Container.Add(bow, 1);
            string instance = Inventory.Container.Slots.Last(slot => !slot.IsEmpty && slot.Definition == bow).InstanceId;
            Assert.That(Inventory.TrySelectInstance(instance) && Loadout.TryEquipSelectedItem(), Is.True);
            MalbersSuperItemBridge superItems = player.GetComponent<MalbersSuperItemBridge>();
            SuperItem live = null;
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until && !bridge.TryGetDrawnWeapon(out live, out _, out _)) yield return null;
            Assert.That(live, Is.Not.Null, "The bow is drawn.");
            Assert.That(live.EquipPoint.name, Is.EqualTo("Left Hand"), "A bow is held in the left hand; the right draws the string.");
            Assert.That(live.CurrentEquipPoint.Side, Is.EqualTo(WeaponSide.Left));
        }

        // Malbers' own Super Item Steve, loaded next to the demo player, holds its hand points in the same grip on the bones.
        [UnityTest]
        public IEnumerator HandPoints_HoldTheSameGripOnTheBones_AsMalbersSuperItemSteve()
        {
            GameObject player = Object.FindAnyObjectByType<MalbersPouchBridge>().gameObject;
#if UNITY_EDITOR
            var template = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Malbers Animations/Animal Controller/Human/Steve Player (Super Item).prefab");
#else
            GameObject template = null;
#endif
            Assert.That(template, Is.Not.Null);
            yield return null;
            // Once play starts each point hangs from its hand bone; the grip it should have is its pose relative to that
            // bone in Malbers' prefab.
            foreach (string name in new[] { "Equip Point L-Hand", "Equip Point R-Hand" })
            {
                // The Super Item Manager's own points (the Weapon Manager's old ones share their names, under the hand bones).
                Transform own = player.GetComponent<SuperItemManager>().EquipPoints.Select(point => point.Point.Value)
                    .FirstOrDefault(point => point != null && point.name == name);
                Transform theirs = template.GetComponent<SuperItemManager>().EquipPoints.Select(point => point.Point.Value)
                    .FirstOrDefault(point => point != null && point.name == name);
                Assert.That(own, Is.Not.Null, name);
                Assert.That(theirs, Is.Not.Null, name);
                Transform bone = FindDeep(template.transform, own.parent.name);
                Assert.That(bone, Is.Not.Null, name + " hangs from a hand bone.");
                Quaternion grip = Quaternion.Inverse(bone.rotation) * theirs.rotation;
                Vector3 offset = bone.InverseTransformPoint(theirs.position);
                Assert.That(Quaternion.Angle(own.localRotation, grip), Is.LessThan(2f), name + " grips like Malbers' Super Item Steve. Own " +
                    own.localEulerAngles.ToString("F1") + " on " + own.parent.name + ", expected " + grip.eulerAngles.ToString("F1") +
                    ", root-relative " + (Quaternion.Inverse(player.transform.rotation) * own.rotation).eulerAngles.ToString("F1"));
                Assert.That(Vector3.Distance(own.localPosition, offset), Is.LessThan(0.02f), name);
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) if (child.name == name) return child;
            return null;
        }

        // The drawn bow points where the arrow flies: the bow's runtime IK turns the spine through the IK Manager's bone
        // targets, and the camera rig switches to its over-the-shoulder aim camera.
        [UnityTest]
        public IEnumerator AimingTheBow_PointsItAtTheCrosshair_WithTheAimCamera()
        {
            (MalbersPouchBridge bridge, PouchManager _, ProjectileID _) = Pouch();
            GameObject player = bridge.gameObject;
            InventoryItemDefinition bow = Item("malbers.v3.demo.hunter-bow");
            Inventory.Container.Add(bow, 1);
            string instance = Inventory.Container.Slots.Last(slot => !slot.IsEmpty && slot.Definition == bow).InstanceId;
            Assert.That(Inventory.TrySelectInstance(instance) && Loadout.TryEquipSelectedItem(), Is.True);
            float until = Time.realtimeSinceStartup + 5f;
            SuperItem live = null;
            while (Time.realtimeSinceStartup < until && !(bridge.TryGetDrawnWeapon(out live, out _, out _) && live.IsEquipped)) yield return null;
            Assert.That(live, Is.Not.Null, "The bow is drawn.");
            SuperItemManager manager = player.GetComponent<SuperItemManager>();
            manager.Action_Press(manager.ActionsInput.First(entry => entry.ID != null && entry.ID.name == "Aim").ID);
            yield return new WaitForSeconds(1.2f);

            Transform arrowPoint = live.GetComponentsInChildren<Transform>().First(t => t.name == "ArrowPoint");
            float off = Vector3.SignedAngle(player.transform.forward, Vector3.ProjectOnPlane(arrowPoint.forward, Vector3.up), Vector3.up);
            Assert.That(Mathf.Abs(off), Is.LessThan(20f), $"The nocked arrow points where the character aims ({off:0}° off).");
            Assert.That(Object.FindObjectsByType<MonoBehaviour>()
                .Any(value => value.GetType().Name == "CinemachineCamera" && value.isActiveAndEnabled && value.name == "CM Third Person Aim"), Is.True,
                "The rig's aim camera is live while aiming.");
            manager.Action_Release(manager.ActionsInput.First(entry => entry.ID != null && entry.ID.name == "Aim").ID);
        }

        [UnityTest]
        public IEnumerator OffHand_IsStillPinnedLeft_AndAMainHandSwordKeepsTheRight()
        {
            (MalbersPouchBridge bridge, PouchManager _, ProjectileID _) = Pouch();
            MalbersSuperItemBridge superItems = bridge.GetComponent<MalbersSuperItemBridge>();
            MalbersSuperItemCatalog catalog = superItems.Catalog;
            catalog.TryGetByItemId("malbers.v3.demo.iron-sword", out MalbersSuperItemCatalog.Entry sword);
            InventoryEquipmentProfile profile = Loadout.EquipmentProfile;
            InventoryEquipmentSlotDefinition main = profile.Slots.First(slot => slot.LegacySlot == InventoryEquipmentSlot.MainHand);
            InventoryEquipmentSlotDefinition off = profile.Slots.First(slot => slot.LegacySlot == InventoryEquipmentSlot.OffHand);
            Assert.That(superItems.ChooseEquipPoint(sword, off, sword.superItemPrefab).name, Is.EqualTo("Left Hand"), "Dual wielding: the off hand is the left.");
            Assert.That(superItems.ChooseEquipPoint(sword, main, sword.superItemPrefab).name, Is.EqualTo("Right Hand"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator AmmoCounter_ShowsWhileTheBowIsDrawn()
        {
            InventoryAmmoCounter counter = Object.FindAnyObjectByType<InventoryAmmoCounter>(FindObjectsInactive.Include);
            Assert.That(counter, Is.Not.Null, "The HUD has an ammo counter.");
            counter.Refresh();
            Assert.That(counter.Visible, Is.False, "No bow drawn.");

            InventoryItemDefinition bow = Item("malbers.v3.demo.hunter-bow");
            if (Inventory.Container.GetTotalQuantity(bow.ItemId) == 0) Assert.That(Inventory.AddItem(bow.ItemId, 1).Succeeded, Is.True);
            int slot = Enumerable.Range(0, Inventory.Container.Capacity).First(i => Inventory.Container.GetSlot(i)?.Definition == bow);
            Inventory.SelectSlot(slot);
            Assert.That(Loadout.TryEquipSelectedItem(), Is.True);
            Loadout.Ammo.SetActive(Hunting);
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until)
            {
                counter.Refresh();
                if (counter.Visible) break;
                yield return null;
            }
            Assert.That(counter.Visible, Is.True, "The bow is drawn.");
            Assert.That(counter.CountText, Is.EqualTo(Inventory.Container.GetTotalQuantity(Hunting.ItemId).ToString()));
            Assert.That(counter.LabelText, Is.EqualTo(Hunting.DisplayName));
        }

        // Multishot: the drawn bow fires 3 arrows a shot for one, the extras hit for 60% and never come back, and taking the
        // bow off puts its fire processor back exactly.
        [UnityTest]
        public IEnumerator Multishot_FiresThreeForOne_ExtrasHitForLessAndCantBePickedUp_AndTheBowIsRestored()
        {
            (MalbersPouchBridge bridge, PouchManager pouch, ProjectileID arrow) = Pouch();
            InventoryItemDefinition bow = Item("malbers.v3.demo.hunter-bow");
            Inventory.Container.Add(bow, 1);
            string instance = Inventory.Container.Slots.Last(slot => !slot.IsEmpty && slot.Definition == bow).InstanceId;
            Assert.That(Inventory.Container.SetModifications(instance,
                new InventoryItemModifications(0, null, null, "malbers.v3.demo.enchantment.multishot", 0)).Succeeded, Is.True);
            Assert.That(Inventory.TrySelectInstance(instance) && Loadout.TryEquipSelectedItem(), Is.True);
            Loadout.Ammo.SetActive(Hunting);
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until && !bridge.MultishotActive) yield return null;
            Assert.That(bridge.MultishotActive, Is.True, "The drawn bow's Multishot is on.");
            Assert.That(bridge.TryGetDrawnWeapon(out SuperItem live, out _, out _), Is.True);
            ItemProcessorProjectile fire = live.actionSets.SelectMany(set => set.actions).SelectMany(action => action.processors)
                .OfType<ItemProcessorProjectile>().First();
            Assert.That(fire.fireAmount.Value, Is.EqualTo(3), "Three projectiles a shot.");
            Assert.That(live.actionSets.SelectMany(set => set.actions).SelectMany(action => action.processors).OfType<ItemProcessorProjectile>()
                .Where(value => value != fire && value.fireAmount.Value > 3).All(value => value.fireAmount.Value == 10), Is.True,
                "The bow's own 10-arrow specials stay as authored.");
            Assert.That(fire.spreadProjectile && fire.spreadEvenly, Is.True, "Fanned out evenly.");
            Assert.That(fire.AmmoCost.Value, Is.EqualTo(1), "Still one arrow a shot.");

            int before = Inventory.Container.GetTotalQuantity(Hunting.ItemId);
            Ammo entry = pouch.GetProjectile(arrow);
            pouch.Ammo_Reduce(arrow, 1); // the shot is paid once...
            var shots = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < 3; i++) // ...and the burst fires three in the same frame, the centre one first
            {
                GameObject shot = entry.Pool.Get();
                shot.GetComponent<MProjectile>().UserGo = bridge.gameObject;
                shot.GetComponent<MProjectile>().OnFire.Invoke();
                shots.Add(shot);
            }
            yield return null; // a burst is sized at the end of its frame
            MalbersArrowBridge centre = shots[0].GetComponent<MalbersArrowBridge>();
            Assert.That(centre.IsExtra, Is.False);
            Assert.That(shots.Skip(1).All(shot => shot.GetComponent<MalbersArrowBridge>().IsExtra), Is.True);
            Assert.That(shots.Skip(1).All(shot => shot.GetComponent<MalbersArrowBridge>().RecoverAs == null), Is.True, "The extras can't be picked up.");
            Assert.That(Inventory.Container.GetTotalQuantity(Hunting.ItemId), Is.EqualTo(before - 1), "One arrow for the whole burst.");
            foreach (GameObject shot in shots) entry.Pool.Release(shot);

            Assert.That(Inventory.TrySelectInstance(instance) && Loadout.TryUnequipSelectedItem(), Is.True);
            until = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < until && bridge.MultishotActive) yield return null;
            Assert.That(fire.fireAmount.Value, Is.EqualTo(1), "The bow fires one again.");
            Assert.That(fire.spreadProjectile, Is.False);
        }
    }
}
