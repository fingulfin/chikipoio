using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What a death detector found on an object.</summary>
    public readonly struct InventoryLootDeathInfo
    {
        public InventoryLootDeathInfo(bool found, string description, bool keepsBody)
        {
            Found = found;
            Description = description ?? string.Empty;
            KeepsBody = keepsBody;
        }

        public static readonly InventoryLootDeathInfo None = new InventoryLootDeathInfo(false, string.Empty, false);

        /// <summary>True when the detector can tell when this object dies.</summary>
        public bool Found { get; }
        /// <summary>How it dies, for the inspector: "the Death state starts (Malbers Animal)".</summary>
        public string Description { get; }
        /// <summary>True when the body stays after death (a creature), so Automatic makes it lootable.</summary>
        public bool KeepsBody { get; }
    }

    /// <summary>
    /// Tells a Loot Drop when its owner dies (and comes back). The Malbers integration registers one for the Death state and
    /// the Health stat; add your own with <see cref="InventoryLootDrop.RegisterDetector"/> for other character systems.
    /// </summary>
    public interface IInventoryLootDeathDetector
    {
        InventoryLootDeathInfo Detect(GameObject target, string healthStat);
        /// <summary>Starts listening. Call <see cref="InventoryLootDrop.HandleDeath"/> on death and <see cref="InventoryLootDrop.HandleRevive"/> on respawn.</summary>
        IDisposable Listen(InventoryLootDrop drop, string healthStat);
    }

    /// <summary>
    /// Drops loot when this dies. Give it a loot table and it works: a Malbers creature's Death state or Health stat is found
    /// on its own, and so are the player's inventory and the Loot screen. A creature's body becomes lootable; anything else
    /// bursts its loot onto the ground. For traps, quests and breakables, call <see cref="Drop"/> from an event.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Loot Drop")]
    public sealed class InventoryLootDrop : MonoBehaviour
    {
        [Tooltip("What drops.")]
        [SerializeField] private InventoryLootTable lootTable;
        [Tooltip("Automatic: a lootable body for a creature with a Death state, else the loot bursts onto the ground.")]
        [SerializeField] private InventoryLootDelivery delivery = InventoryLootDelivery.Automatic;
        [Tooltip("How far scattered loot spreads. 0: Loot Settings.")]
        [SerializeField, Min(0f)] private float scatterRadius;
        [Tooltip("Where the loot comes from. Empty: this object.")]
        [SerializeField] private Transform spawnPoint;
        [Tooltip("The stat that means death when it is empty, for objects without a Death state.")]
        [SerializeField] private string healthStat = "Health";
        [Tooltip("Remove the body once everything on it has been taken.")]
        [SerializeField] private bool removeBodyWhenLooted;
        [Tooltip("The bag for Singular Loot Bag. Empty: the shipped bag.")]
        [SerializeField] private InventoryLootBag bagPrefab;
        [SerializeField] private UnityEvent onDropped = new UnityEvent();

        private static readonly List<IInventoryLootDeathDetector> detectors = new List<IInventoryLootDeathDetector>();
        private IDisposable listening;
        private bool droppedThisLife;
        private InventoryLootBag body;
        private readonly List<InventoryLootRoll> recovered = new List<InventoryLootRoll>();

        public InventoryLootTable LootTable => lootTable;
        public InventoryLootDelivery Delivery => delivery;
        public bool DroppedThisLife => droppedThisLife;
        public string HealthStat => string.IsNullOrWhiteSpace(healthStat) ? "Health" : healthStat;
        /// <summary>The lootable body made by the last drop, if any.</summary>
        public InventoryLootBag Body => body;
        /// <summary>Raised after loot is dropped, with what happened.</summary>
        public event Action<InventoryLootDeliveryResult> Dropped;

        /// <summary>Adds a way to tell when things die (the Malbers integration adds its own).</summary>
        public static void RegisterDetector(IInventoryLootDeathDetector detector)
        {
            if (detector != null && !detectors.Exists(value => value.GetType() == detector.GetType())) detectors.Add(detector);
        }

        /// <summary>How <paramref name="target"/> would be detected dying, from the first detector that recognises it.</summary>
        public static InventoryLootDeathInfo Describe(GameObject target, string stat = "Health")
        {
            if (target == null) return InventoryLootDeathInfo.None;
            foreach (IInventoryLootDeathDetector detector in detectors)
            {
                InventoryLootDeathInfo info = detector.Detect(target, stat);
                if (info.Found) return info;
            }
            return InventoryLootDeathInfo.None;
        }

        /// <summary>How this object's death is detected (the inspector shows it).</summary>
        public InventoryLootDeathInfo DeathInfo => Describe(gameObject, HealthStat);

        /// <summary>The delivery Automatic resolves to on this object.</summary>
        public InventoryLootDelivery ResolvedDelivery =>
            delivery != InventoryLootDelivery.Automatic ? delivery
            : DeathInfo.KeepsBody ? InventoryLootDelivery.LootableBody : InventoryLootDelivery.ScatteredWorldDrops;

        private void OnEnable()
        {
            if (listening != null) return;
            foreach (IInventoryLootDeathDetector detector in detectors)
            {
                if (!detector.Detect(gameObject, HealthStat).Found) continue;
                listening = detector.Listen(this, HealthStat);
                if (listening != null) break;
            }
        }

        private void OnDisable()
        {
            listening?.Dispose();
            listening = null;
        }

        /// <summary>Items that will join this life's loot, such as arrows shot into it.</summary>
        public int RecoveredCount => recovered.Count;

        /// <summary>
        /// Adds items to the loot this drops when it dies this life (arrows shot into a creature join its body's loot).
        /// False when there's no loot to join: no loot table, or it already dropped and has no body left to hold them.
        /// </summary>
        public bool AddRecovered(InventoryItemDefinition item, int quantity = 1)
        {
            if (item == null || quantity <= 0 || lootTable == null) return false;
            if (droppedThisLife)
            {
                if (body == null) return false;
                var entries = new List<InventoryLootEntry>(body.Collection.Entries) { new InventoryLootEntry(item, quantity) };
                body.Collection.SetEntries(entries);
                return true;
            }
            for (int i = 0; i < recovered.Count; i++)
            {
                if (recovered[i].Item != item) continue;
                recovered[i] = new InventoryLootRoll(item, recovered[i].Quantity + quantity);
                return true;
            }
            recovered.Add(new InventoryLootRoll(item, quantity));
            return true;
        }

        /// <summary>Called by a detector when this dies. Drops once per life.</summary>
        public void HandleDeath() => Drop();

        /// <summary>Called by a detector when this comes back to life, so the next death drops again.</summary>
        public void HandleRevive()
        {
            droppedThisLife = false;
            recovered.Clear();
            // Loot still on the old body is kept: it becomes a bag where the body lay.
            if (body != null && !body.Collection.IsEmpty) DetachBody();
            else if (body != null) Destroy(body.gameObject);
            body = null;
        }

        /// <summary>Rolls the table and drops the loot. Does nothing if it already dropped this life.</summary>
        public void Drop()
        {
            if (droppedThisLife || lootTable == null) return;
            droppedThisLife = true;
            Transform origin = spawnPoint != null ? spawnPoint : transform;
            int seed = unchecked(Environment.TickCount ^ GetEntityId().GetHashCode());
            var rolls = new List<InventoryLootRoll>(lootTable.RollForPlayer(seed));
            rolls.AddRange(recovered);
            recovered.Clear();
            InventoryLootDeliveryResult result = InventoryLootDeliveryService.Deliver(new InventoryLootDeliveryRequest
            {
                Rolls = rolls,
                Delivery = ResolvedDelivery,
                Origin = origin.position,
                Rotation = origin.rotation,
                Source = gameObject,
                DisplayName = CleanName(gameObject.name),
                BagPrefab = bagPrefab,
                ScatterRadius = scatterRadius > 0f ? scatterRadius : -1f,
                Seed = seed
            });
            body = result.Bag != null && result.Bag.IsBody ? result.Bag : null;
            if (body != null) body.Emptied += HandleBodyEmptied;
            onDropped.Invoke();
            Dropped?.Invoke(result);
        }

        private void HandleBodyEmptied()
        {
            InventoryLootBag emptied = body;
            body = null;
            if (removeBodyWhenLooted) { Destroy(gameObject); return; }
            // The body stays; its glow and prompt go.
            if (emptied != null) Destroy(emptied.gameObject);
        }

        // The creature is coming back while loot is still on it: move the loot into a bag where it lay.
        private void DetachBody()
        {
            var rolls = new List<InventoryLootRoll>();
            foreach (InventoryLootEntry entry in body.Collection.Entries)
            {
                if (entry.IsEmpty) continue;
                if (entry.Kind == InventoryLootEntryKind.Currency)
                {
                    InventoryCurrencyDefinition currency = entry.CurrencyDefinition != null ? entry.CurrencyDefinition : InventoryLootCollection.FindCurrency(entry.CurrencyId);
                    if (currency != null) rolls.Add(new InventoryLootRoll(currency, entry.Quantity));
                }
                else if (entry.Item != null) rolls.Add(new InventoryLootRoll(entry.Item, entry.Quantity, entry.Modifications));
            }
            Vector3 position = body.transform.position;
            string title = body.DisplayName;
            body.Collection.DiscardAll();
            Destroy(body.gameObject);
            InventoryLootDeliveryService.Deliver(new InventoryLootDeliveryRequest
            {
                Rolls = rolls, Delivery = InventoryLootDelivery.SingularLootBag, Origin = position, DisplayName = title
            });
        }

        private void OnDestroy()
        {
            if (body != null) body.Emptied -= HandleBodyEmptied;
        }

        private static string CleanName(string value) => string.IsNullOrEmpty(value) ? value : value.Replace("(Clone)", string.Empty).Trim();

#if UNITY_EDITOR
        public void EditorConfigure(InventoryLootTable table, InventoryLootDelivery drop = InventoryLootDelivery.Automatic)
        {
            lootTable = table;
            delivery = drop;
        }
#endif
    }
}
