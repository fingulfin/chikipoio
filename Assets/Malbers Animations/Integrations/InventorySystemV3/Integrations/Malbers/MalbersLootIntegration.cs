using System;
using MalbersAnimations.Controller;
using MalbersAnimations.Utilities;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Connects loot to the Malbers controller: a Loot Drop knows when a Malbers creature dies (its Death state starts, or
    /// its Health stat empties) and when it respawns, and loot bags and bodies created at runtime get the standard Malbers
    /// interaction, so the player's Interactor opens them like a bag placed in the scene.
    /// </summary>
    public static class MalbersLootIntegration
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            InventoryLootDrop.RegisterDetector(new MalbersLootDeathDetector());
            InventoryLootDeliveryService.InteractableCreated -= AddInteraction;
            InventoryLootDeliveryService.InteractableCreated += AddInteraction;
        }

#if UNITY_EDITOR
        // The inspector and the Helper describe death detection in edit mode too.
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterInEditor() => InventoryLootDrop.RegisterDetector(new MalbersLootDeathDetector());
#endif

        /// <summary>Adds the Malbers interaction to a loot interactable created at runtime.</summary>
        public static void AddInteraction(InventoryWorldInteractable interactable)
        {
            if (interactable == null || interactable.GetComponent<MalbersWorldInteractionBridge>() != null) return;
            MalbersWorldInteractionBridge bridge = interactable.gameObject.AddComponent<MalbersWorldInteractionBridge>();
            bridge.Configure(interactable, UnityEngine.Object.FindAnyObjectByType<InventoryInteractionPresenter>());
        }
    }

    /// <summary>Finds death on Malbers creatures: the Death state, else a stat (Health by default) reaching empty.</summary>
    public sealed class MalbersLootDeathDetector : IInventoryLootDeathDetector
    {
        public InventoryLootDeathInfo Detect(GameObject target, string healthStat)
        {
            if (target == null) return InventoryLootDeathInfo.None;
            MAnimal animal = target.GetComponentInParent<MAnimal>();
            if (animal == null) animal = target.GetComponentInChildren<MAnimal>(true);
            if (animal != null && HasDeathState(animal))
                return new InventoryLootDeathInfo(true, "the Death state starts (Malbers Animal)", true);
            Stat stat = FindStat(target, healthStat);
            if (stat != null)
                return new InventoryLootDeathInfo(true, $"the {stat.Name} stat is empty (Stats)", false);
            return InventoryLootDeathInfo.None;
        }

        public IDisposable Listen(InventoryLootDrop drop, string healthStat)
        {
            GameObject target = drop.gameObject;
            MAnimal animal = target.GetComponentInParent<MAnimal>();
            if (animal == null) animal = target.GetComponentInChildren<MAnimal>(true);
            if (animal != null && HasDeathState(animal)) return new StateListener(animal, drop);
            Stat stat = FindStat(target, healthStat);
            return stat != null ? new StatListener(stat, drop) : null;
        }

        private static bool HasDeathState(MAnimal animal)
        {
            // Before the animal initialises its dictionary, look at the serialized list.
            if (animal.states == null) return false;
            foreach (State state in animal.states)
                if (state != null && state.ID != null && state.ID.ID == StateEnum.Death) return true;
            return false;
        }

        private static Stat FindStat(GameObject target, string name)
        {
            Stats stats = target.GetComponentInParent<Stats>();
            if (stats == null) stats = target.GetComponentInChildren<Stats>(true);
            if (stats == null || stats.stats == null) return null;
            string wanted = string.IsNullOrWhiteSpace(name) ? "Health" : name.Trim();
            foreach (Stat stat in stats.stats)
                if (stat != null && stat.ID != null && string.Equals(stat.ID.name, wanted, StringComparison.OrdinalIgnoreCase)) return stat;
            foreach (Stat stat in stats.stats)
                if (stat != null && string.Equals(stat.Name, wanted, StringComparison.OrdinalIgnoreCase)) return stat;
            return null;
        }

        private sealed class StateListener : IDisposable
        {
            private readonly MAnimal animal;
            private readonly InventoryLootDrop drop;
            private bool dead;

            public StateListener(MAnimal target, InventoryLootDrop owner)
            {
                animal = target;
                drop = owner;
                animal.OnStateChange.AddListener(HandleState);
            }

            private void HandleState(int state)
            {
                if (state == StateEnum.Death)
                {
                    dead = true;
                    drop.HandleDeath();
                }
                else if (dead)
                {
                    dead = false;
                    drop.HandleRevive();
                }
            }

            public void Dispose()
            {
                if (animal != null) animal.OnStateChange.RemoveListener(HandleState);
            }
        }

        private sealed class StatListener : IDisposable
        {
            private readonly Stat stat;
            private readonly InventoryLootDrop drop;
            private bool dead;

            public StatListener(Stat target, InventoryLootDrop owner)
            {
                stat = target;
                drop = owner;
                stat.OnStatEmpty.AddListener(HandleEmpty);
                stat.OnValueChange.AddListener(HandleValue);
            }

            private void HandleEmpty()
            {
                if (dead) return;
                dead = true;
                drop.HandleDeath();
            }

            private void HandleValue(float value)
            {
                if (!dead)
                {
                    if (value <= stat.MinValue) HandleEmpty();
                    return;
                }
                if (value > stat.MinValue)
                {
                    dead = false;
                    drop.HandleRevive();
                }
            }

            public void Dispose()
            {
                stat.OnStatEmpty.RemoveListener(HandleEmpty);
                stat.OnValueChange.RemoveListener(HandleValue);
            }
        }
    }
}
