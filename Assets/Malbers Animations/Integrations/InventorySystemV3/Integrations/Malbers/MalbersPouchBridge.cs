using System;
using System.Collections.Generic;
using MalbersAnimations.Items;
using MalbersAnimations.Scriptables;
using StringComparer = System.StringComparer;
using MalbersAnimations.Weapons;
using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Keeps a Malbers <see cref="PouchManager"/> reserve in sync with the Inventory V3 ammo in the bag, in both
    /// directions, so a Super Item bow or gun fires the arrows the player owns, and every shot comes out of the bag.
    ///
    /// Inventory V3 is the canonical ledger. Each Pouch reserve (a <see cref="ProjectileID"/>, the one the weapons' Fire
    /// actions use) is fed by the ammo items that the Super Item catalog maps to it:
    /// <list type="bullet">
    /// <item>The reserve always holds exactly the bag quantity of the <b>active</b> ammo item: the one the player chose
    /// (Nock, Next ammo), or the first of its kind in the bag. Its projectile prefab (and pool) is swapped to that item's,
    /// so Hunting and Broadhead Arrows both fire from an unedited Malbers bow.</item>
    /// <item>Reserve changes the weapon makes (firing, reload) are written back to that item in the bag.</item>
    /// </list>
    /// The older per-character <see cref="AmmoBinding"/> list still works exactly as before, for setups made without the
    /// catalog's ammo list. A single <see cref="syncing"/> guard stops the mirror from looping back on itself, and the bridge
    /// is inert when nothing is configured, so it is safe on a character with no ammo.
    ///
    /// It also tells the HUD what ranged weapon is drawn (<see cref="IInventoryRangedWeaponState"/>), wears a weapon with
    /// Durability per shot, and says "No arrows" when the attack button is pressed with an empty reserve.
    /// </summary>
    [DefaultExecutionOrder(520), DisallowMultipleComponent]
    public sealed class MalbersPouchBridge : MonoBehaviour, IInventoryRangedWeaponState
    {
        [Serializable]
        public sealed class AmmoBinding
        {
            [Tooltip("Stable Inventory V3 item id that represents this ammo in the bag (the canonical ledger).")]
            public string inventoryItemId;
            [Tooltip("Malbers Projectile ID this ammo feeds in the Pouch Manager.")]
            public ProjectileID projectileId;
        }

        [Tooltip("The Inventory V3 controller that owns the ammo items. This bag is the canonical ammo ledger.")]
        [SerializeField] private InventoryV3Controller inventory;
        [Tooltip("The character's Pouch Manager. Auto-resolved from this GameObject when empty.")]
        [SerializeField] private PouchManager pouch;
        [Tooltip("Where ammo items are mapped to Pouch reserves (the Super Item catalog's Ammo list). Auto-resolved from the Super Item bridge.")]
        [SerializeField] private MalbersSuperItemCatalog catalog;
        [Tooltip("The loadout that remembers which ammo the player chose. Auto-resolved from the inventory.")]
        [SerializeField] private InventoryLoadoutController loadout;
        [Tooltip("The Super Item bridge, to know which ranged weapon is drawn. Auto-resolved from this GameObject.")]
        [SerializeField] private MalbersSuperItemBridge superItems;
        [Tooltip("Older setups: maps one Inventory V3 ammo item to one Pouch Projectile ID. Leave empty to use the catalog.")]
        [SerializeField] private List<AmmoBinding> bindings = new();

        /// <summary>One Pouch reserve and the ammo items that feed it.</summary>
        private sealed class Feed
        {
            public ProjectileID Id;
            public Ammo Entry;
            /// <summary>Ammo items mapped to this reserve, with the projectile each one fires (null keeps the Pouch's).</summary>
            public readonly List<(string ItemId, MProjectile Prefab)> Items = new();
            public InventoryItemDefinition Active;
            public int LastTotal;
            public UnityAction<int> Handler;
            public bool Legacy;
        }

        /// <summary>A projectile prefab's own pool, so switching ammo never mixes pooled arrows.</summary>
        private sealed class PoolSet
        {
            public MProjectile Prefab;
            public UnityEngine.Pool.IObjectPool<GameObject> Pool;
            public GameObject Parent;
        }

        private readonly Dictionary<ProjectileID, Feed> feeds = new();
        private readonly Dictionary<MProjectile, PoolSet> pools = new();
        private readonly List<(ItemAction Action, ProjectileID Id)> fireActions = new();
        private readonly List<bool> wasPressed = new();
        private SuperItem watchedItem;
        private float nextNoAmmoNotice;
        private InventoryItemDefinition lastShotAmmo;
        private string lastShotWeapon;
        private int lastShotFrame = -1;

        // True while the bridge is itself writing to one side of the sync, so the change it causes on the other
        // side does not bounce back through the mirror and loop.
        private bool syncing;
        private bool subscribed;
        private bool mirrorPending;

        public InventoryV3Controller Inventory => inventory;
        /// <summary>How many Pouch reserves this bridge feeds.</summary>
        public int FeedCount => feeds.Count;

        /// <summary>The ammo item that feeds a reserve now, or null.</summary>
        public InventoryItemDefinition ActiveAmmo(ProjectileID id) => id != null && feeds.TryGetValue(id, out Feed feed) ? feed.Active : null;

        /// <summary>Raised when a shot is written back to the bag: the ammo item, and the ranged weapon's exact copy (may be empty).</summary>
        public event Action<InventoryItemDefinition, string> Fired;

        private void Awake()
        {
            if (pouch == null) pouch = GetComponent<PouchManager>();
            if (superItems == null) superItems = GetComponent<MalbersSuperItemBridge>();
            if (catalog == null && superItems != null) catalog = superItems.Catalog;
            if (loadout == null && inventory != null) loadout = inventory.GetComponent<InventoryLoadoutController>();
        }

        private void OnEnable()
        {
            if (inventory?.Container == null || pouch == null) return;
            BuildFeeds();
            inventory.Container.Changed += MirrorInventoryToPouch;
            if (loadout != null && loadout.Ammo != null) loadout.Ammo.ActiveChanged += HandleActiveChanged;
            subscribed = true;
            InventoryRangedWeapons.Register(this);
            MirrorInventoryToPouch(); // seed the reserves from the canonical bag quantities
        }

        private void OnDisable()
        {
            RestoreMultishot();
            InventoryRangedWeapons.Unregister(this);
            if (subscribed)
            {
                if (inventory?.Container != null) inventory.Container.Changed -= MirrorInventoryToPouch;
                if (loadout != null && loadout.Ammo != null) loadout.Ammo.ActiveChanged -= HandleActiveChanged;
            }
            subscribed = false;
            foreach (Feed feed in feeds.Values)
                if (feed.Entry != null && feed.Handler != null) feed.Entry.OnAmmoAddedOrRemoved.RemoveListener(feed.Handler);
            feeds.Clear();
            watchedItem = null;
            fireActions.Clear();
        }

        private void HandleActiveChanged(InventoryAmmoType type, InventoryItemDefinition item, InventoryAmmoSwitchReason reason) => MirrorInventoryToPouch();

        // ─── Feeds ──────────────────────────────────────────────────────────────────────────────────────────────

        private void BuildFeeds()
        {
            feeds.Clear();
            var itemIds = new HashSet<string>(StringComparer.Ordinal);
            // Older setups: one item per reserve, as authored on the character.
            foreach (AmmoBinding binding in bindings)
            {
                if (binding == null || binding.projectileId == null || string.IsNullOrWhiteSpace(binding.inventoryItemId)) continue;
                if (!itemIds.Add(binding.inventoryItemId) || feeds.ContainsKey(binding.projectileId))
                {
                    Debug.LogError($"[Inventory V3] Duplicate Pouch binding for item '{binding.inventoryItemId}' " +
                        $"or projectile '{binding.projectileId.name}'. Each side may be mapped only once.", this);
                    continue;
                }
                var feed = new Feed { Id = binding.projectileId, Legacy = true };
                feed.Items.Add((binding.inventoryItemId, null));
                feeds[binding.projectileId] = feed;
            }
            // The catalog's ammo list: several items may feed one reserve.
            if (catalog != null)
            {
                foreach (MalbersSuperItemCatalog.AmmoEntry entry in catalog.Ammo)
                {
                    if (entry == null || entry.projectileId == null || string.IsNullOrWhiteSpace(entry.inventoryItemId)) continue;
                    if (!itemIds.Add(entry.inventoryItemId)) continue; // a manual binding already maps it
                    if (!feeds.TryGetValue(entry.projectileId, out Feed feed))
                        feeds[entry.projectileId] = feed = new Feed { Id = entry.projectileId };
                    else if (feed.Legacy) continue; // a manual binding owns this reserve
                    feed.Items.Add((entry.inventoryItemId, entry.projectilePrefab));
                }
            }

            foreach (Feed feed in feeds.Values)
            {
                feed.Entry = EnsureEntry(feed);
                if (feed.Entry == null) continue;
                // Remember the Pouch's own prefab and pool, so a feed can switch back to it.
                if (feed.Entry.projectile != null && !pools.ContainsKey(feed.Entry.projectile) && feed.Entry.Pool != null)
                    pools[feed.Entry.projectile] = new PoolSet { Prefab = feed.Entry.projectile, Pool = feed.Entry.Pool, Parent = feed.Entry.AmmoPool };
                feed.LastTotal = feed.Entry.Total;
                Feed captured = feed;
                feed.Handler = _ => OnPouchAmmoChanged(captured);
                feed.Entry.OnAmmoAddedOrRemoved.AddListener(feed.Handler);
            }
        }

        /// <summary>
        /// The reserve for a feed. One the character doesn't have yet is created with a projectile and a pool, so a
        /// weapon firing it spawns an arrow (Malbers' own Ammo_Add creates entries with neither, and a shot then spends
        /// the ammo without firing anything).
        /// </summary>
        private Ammo EnsureEntry(Feed feed)
        {
            Ammo entry = pouch.GetProjectile(feed.Id);
            MProjectile prefab = null;
            foreach ((string _, MProjectile itemPrefab) in feed.Items) if (itemPrefab != null) { prefab = itemPrefab; break; }
            if (entry == null)
            {
                entry = new Ammo { ID = feed.Id, projectile = prefab, total = new IntReference(0) };
                if (pouch.PouchPool == null) { pouch.PouchPool = new GameObject("Pouch Pool"); pouch.PouchPool.transform.SetParent(pouch.transform, false); }
                entry.Initialize(pouch);
                pouch.ammo.Add(entry);
                pouch.D_Ammo[feed.Id] = entry;
            }
            else if (entry.projectile == null && prefab != null)
            {
                entry.projectile = prefab;
                entry.Initialize(pouch);
            }
            return entry;
        }

        private PoolSet PoolFor(MProjectile prefab)
        {
            if (prefab == null) return null;
            if (pools.TryGetValue(prefab, out PoolSet set)) return set;
            // A pool of its own, made the way the Pouch makes one, so pooled arrows always return to the right pool.
            var shadow = new Ammo { ID = null, projectile = prefab, total = new IntReference(0) };
            foreach (Feed feed in feeds.Values) if (feed.Entry != null) { shadow.ID = feed.Id; break; }
            if (pouch.PouchPool == null) { pouch.PouchPool = new GameObject("Pouch Pool"); pouch.PouchPool.transform.SetParent(pouch.transform, false); }
            shadow.Initialize(pouch);
            if (shadow.AmmoPool != null) shadow.AmmoPool.name = prefab.name + " Pool";
            set = new PoolSet { Prefab = prefab, Pool = shadow.Pool, Parent = shadow.AmmoPool };
            pools[prefab] = set;
            return set;
        }

        /// <summary>The ammo item that feeds a reserve now: the player's choice for its kind, else the first in the bag, else the first mapped.</summary>
        private InventoryItemDefinition ResolveActive(Feed feed)
        {
            InventoryItemCatalog items = inventory.Catalog;
            if (feed.Legacy)
                return items != null && items.TryGet(feed.Items[0].ItemId, out InventoryItemDefinition fixedItem) ? fixedItem : null;

            InventoryItemDefinition first = null;
            foreach ((string itemId, MProjectile _) in feed.Items)
            {
                if (items == null || !items.TryGet(itemId, out InventoryItemDefinition item)) continue;
                first ??= item;
                // The player's choice (or the first of its kind) wins when it feeds this reserve.
                InventoryItemDefinition chosen = loadout != null && loadout.Ammo != null && item.AmmoType != null ? loadout.Ammo.GetActive(item.AmmoType) : null;
                if (chosen != null && FeedsReserve(feed, chosen)) return chosen;
            }
            // Nothing chosen fits: the first mapped item in the bag, in bag order.
            InventoryContainer bag = inventory.Container;
            for (int i = 0; i < bag.Capacity; i++)
            {
                InventorySlotState slot = bag.GetSlot(i);
                if (slot != null && !slot.IsEmpty && FeedsReserve(feed, slot.Definition)) return slot.Definition;
            }
            return first;
        }

        private static bool FeedsReserve(Feed feed, InventoryItemDefinition item)
        {
            foreach ((string itemId, MProjectile _) in feed.Items)
                if (string.Equals(itemId, item.ItemId, StringComparison.Ordinal)) return true;
            return false;
        }

        private MProjectile PrefabFor(Feed feed, InventoryItemDefinition item)
        {
            if (item == null) return null;
            foreach ((string itemId, MProjectile prefab) in feed.Items)
                if (string.Equals(itemId, item.ItemId, StringComparison.Ordinal)) return prefab;
            return null;
        }

        // ─── Sync ───────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Mirrors every reserve to its active ammo item's bag quantity (V3 is authoritative), and fires that item's projectile.</summary>
        private void MirrorInventoryToPouch()
        {
            if (syncing || inventory?.Container == null || pouch == null) return;
            syncing = true;
            try
            {
                foreach (Feed feed in feeds.Values)
                {
                    if (feed.Entry == null) continue;
                    feed.Active = ResolveActive(feed);
                    // The projectile that flies is the active item's own (with its own pool).
                    PoolSet set = PoolFor(PrefabFor(feed, feed.Active));
                    if (set != null && feed.Entry.projectile != set.Prefab)
                    {
                        feed.Entry.projectile = set.Prefab;
                        feed.Entry.Pool = set.Pool;
                        feed.Entry.AmmoPool = set.Parent;
                    }
                    int target = feed.Active != null ? inventory.Container.GetTotalQuantity(feed.Active.ItemId) : 0;
                    int delta = target - feed.Entry.Total;
                    if (delta > 0) pouch.Ammo_Add(feed.Id, delta);
                    else if (delta < 0) pouch.Ammo_Reduce(feed.Id, -delta);
                    feed.LastTotal = feed.Entry.Total;
                }
            }
            finally { syncing = false; }
        }

        /// <summary>
        /// A weapon changed a reserve (fired, reloaded, or a Malbers ammo pickup added some). The real change is read from
        /// the reserve itself (Malbers' own InvokeAmmoAddOrRemoved passes the total, not the change) and written back to
        /// the active ammo item in the bag.
        /// </summary>
        private void OnPouchAmmoChanged(Feed feed)
        {
            if (feed.Entry == null) return;
            int delta = feed.Entry.Total - feed.LastTotal;
            if (syncing || delta == 0 || inventory == null)
            {
                if (!syncing) feed.LastTotal = feed.Entry.Total;
                return;
            }
            syncing = true;
            try
            {
                InventoryItemDefinition item = feed.Active ?? ResolveActive(feed);
                if (item == null)
                {
                    Debug.LogWarning($"[Inventory V3] The Pouch reserve '{feed.Id.name}' changed, but no inventory item is mapped to it.", this);
                    return;
                }
                InventoryOperationResult result = delta < 0
                    ? inventory.RemoveItem(item.ItemId, -delta)
                    : inventory.AddItem(item.ItemId, delta);

                // Capacity/protection rules can make the bag accept only part (or none) of the Pouch delta.
                // Inventory is authoritative, so immediately reconcile the reserve back to the committed total.
                int target = inventory.Container.GetTotalQuantity(item.ItemId);
                int correction = target - feed.Entry.Total;
                if (correction > 0) pouch.Ammo_Add(feed.Id, correction);
                else if (correction < 0) pouch.Ammo_Reduce(feed.Id, -correction);
                feed.LastTotal = feed.Entry.Total;

                if (!result.Succeeded || result.QuantityChanged != Math.Abs(delta))
                    Debug.LogWarning($"[Inventory V3] Pouch delta for '{item.ItemId}' was only partly " +
                        "accepted by the inventory; the Pouch reserve was reconciled to the committed bag total.", this);
                if (delta < 0 && result.Succeeded) Shot(item, -delta);
            }
            finally { syncing = false; }

            // The last arrow of the active kind may have gone: feed the next one once this shot has spawned its projectile.
            if (delta < 0) mirrorPending = true;
        }

        private void LateUpdate()
        {
            if (!mirrorPending) return;
            mirrorPending = false;
            MirrorInventoryToPouch();
        }

        // A shot spent ammo: wear the weapon that fired it, and tell listeners.
        private void Shot(InventoryItemDefinition ammo, int count)
        {
            string weaponInstance = null;
            if (TryGetDrawnWeapon(out _, out InventoryItemDefinition weapon, out string instanceId))
            {
                weaponInstance = instanceId;
                if (weapon.DurabilityPerShot > 0 && !string.IsNullOrEmpty(instanceId))
                    inventory.DamageInstance(instanceId, weapon.DurabilityPerShot * count);
            }
            lastShotAmmo = ammo;
            lastShotWeapon = weaponInstance ?? string.Empty;
            lastShotFrame = Time.frameCount;
            Fired?.Invoke(ammo, weaponInstance ?? string.Empty);
        }

        /// <summary>
        /// The ammo item a projectile fired this frame came from, and the weapon copy that fired it. A weapon with a chamber
        /// paid for its rounds at reload, so for it this is the drawn weapon's active ammo.
        /// </summary>
        public bool TryGetLastShot(out InventoryItemDefinition ammo, out string weaponInstance)
        {
            if (lastShotFrame == Time.frameCount && lastShotAmmo != null)
            {
                ammo = lastShotAmmo;
                weaponInstance = lastShotWeapon;
                return true;
            }
            ammo = null;
            weaponInstance = null;
            if (!TryGetDrawnWeapon(out _, out InventoryItemDefinition weapon, out string instanceId)) return false;
            weaponInstance = instanceId;
            ammo = loadout != null && loadout.Ammo != null ? loadout.Ammo.GetActive(weapon.FiresAmmo) : null;
            if (ammo == null)
                foreach (Feed feed in feeds.Values)
                    if (feed.Active != null && feed.Active.AmmoType == weapon.FiresAmmo) { ammo = feed.Active; break; }
            return ammo != null;
        }

        // ─── The drawn ranged weapon ─────────────────────────────────────────────────────────────────────────────

        /// <summary>The ranged weapon in the character's hands: its live Super Item, inventory item and exact copy.</summary>
        public bool TryGetDrawnWeapon(out SuperItem live, out InventoryItemDefinition weapon, out string instanceId)
        {
            live = null;
            weapon = null;
            instanceId = null;
            if (superItems == null || inventory?.Catalog == null) return false;
            isRanged ??= itemId => inventory.Catalog.TryGet(itemId, out InventoryItemDefinition definition) && definition.IsRangedWeapon;
            if (!superItems.TryGetDrawn(isRanged, out live, out string drawnId, out instanceId)) return false;
            inventory.Catalog.TryGet(drawnId, out weapon);
            return weapon != null;
        }

        private Func<string, bool> isRanged;

        bool IInventoryRangedWeaponState.TryGetDrawn(out InventoryItemDefinition weapon, out int loaded, out int chamberSize)
        {
            loaded = chamberSize = 0;
            if (!TryGetDrawnWeapon(out SuperItem live, out weapon, out _)) return false;
            // A weapon with a chamber (a crossbow, a gun) holds loaded rounds in a stat on the item.
            if (live != chamberItem)
            {
                chamberItem = live;
                chamberStat = null;
                foreach (ItemProcessorProjectile fire in FireProcessors(live))
                    if (fire.UseChamber && fire.ChamberStat != null) { chamberStat = fire.ChamberStat; break; }
            }
            IMStat chamber = chamberStat != null ? live.Stat_Get(chamberStat) : null;
            if (chamber != null)
            {
                loaded = Mathf.RoundToInt(chamber.Value);
                chamberSize = Mathf.RoundToInt(chamber.MaxValue);
            }
            return true;
        }

        private SuperItem chamberItem;
        private StatID chamberStat;

        // ─── Multishot ──────────────────────────────────────────────────────────────────────────────────────────
        // A Multishot enchantment on the drawn weapon raises its fire processors' projectile count (Malbers fires them in
        // one burst for one ammo) and fans them out evenly; everything is put back when the weapon or enchantment changes.

        private sealed class FireOriginal
        {
            public int Amount;
            public bool Spread;
            public float Angle;
            public bool Evenly;
            public Vector3 Direction;
        }

        private readonly Dictionary<ItemProcessorProjectile, FireOriginal> multishotOriginals = new Dictionary<ItemProcessorProjectile, FireOriginal>();
        private SuperItem multishotItem;
        private int multishotCount = 1;
        private float multishotSpread;

        /// <summary>Projectiles the drawn weapon's Multishot adds up to a shot (1 when none).</summary>
        public int MultishotProjectiles => multishotItem != null ? multishotCount : 1;
        /// <summary>True while a Multishot enchantment is fanning the drawn weapon's shots.</summary>
        public bool MultishotActive => multishotItem != null && multishotCount > 1 && multishotOriginals.Count > 0;
        /// <summary>Damage of each extra projectile (0–1).</summary>
        public float ExtraProjectileDamage { get; private set; } = 1f;

        private void ApplyMultishot(SuperItem live, string instanceId)
        {
            InventoryEnchantmentDefinition enchantment = null;
            if (live != null && inventory?.Container != null && !string.IsNullOrEmpty(instanceId) &&
                inventory.Container.TryGetByInstanceId(instanceId, out _, out InventorySlotState state) && !state.IsEmpty && state.Modifications.HasEnchantment)
                enchantment = InventoryLootRuntime.ModificationCatalog?.GetEnchantment(state.Modifications.EnchantmentId);
            int count = enchantment != null ? enchantment.ProjectilesPerShot : 1;
            float spread = enchantment != null ? enchantment.ProjectileSpread : 0f;
            ExtraProjectileDamage = enchantment != null ? enchantment.ExtraProjectileDamage : 1f;
            if (live == multishotItem && count == multishotCount && Mathf.Approximately(spread, multishotSpread)) return;

            RestoreMultishot();
            multishotItem = live;
            multishotCount = count;
            multishotSpread = spread;
            if (live == null || count <= 1) return;
            foreach (ItemProcessorProjectile fire in FireProcessors(live))
            {
                if (fire.fireAmount == null || !fire.fireAmount.UseConstant) continue; // a shared variable is the game's to change
                // Only a normal one-projectile shot is multiplied: a weapon's own bursts (a special volley, a shotgun) stay as authored.
                if (fire.fireAmount.Value > 1) continue;
                var original = new FireOriginal
                {
                    Amount = Mathf.Max(1, fire.fireAmount.Value),
                    Spread = fire.spreadProjectile,
                    Angle = fire.spreadAngle != null ? fire.spreadAngle.Value : 0f,
                    Evenly = fire.spreadEvenly,
                    Direction = fire.spreadDirection != null ? fire.spreadDirection.Value : Vector3.one
                };
                multishotOriginals[fire] = original;
                int total = count;
                fire.fireAmount.Value = total;
                // Fans out flat and evenly, the first straight.
                if (fire.spreadAngle == null || !fire.spreadAngle.UseConstant || fire.spreadDirection == null || !fire.spreadDirection.UseConstant) continue;
                fire.spreadProjectile = true;
                fire.spreadEvenly = true;
                fire.spreadDirection.Value = new Vector3(0f, 1f, 0f);
                fire.spreadAngle.Value = spread / OuterReach(total);
            }
        }

        // Malbers places an even spread round a ring: the outermost of n projectiles reaches sin of its ring angle.
        private static float OuterReach(int total)
        {
            float reach = 0f;
            for (int i = 1; i < total; i++) reach = Mathf.Max(reach, Mathf.Abs(Mathf.Sin(2f * Mathf.PI * i / total)));
            return reach > 0.01f ? reach : 1f;
        }

        private void RestoreMultishot()
        {
            foreach (KeyValuePair<ItemProcessorProjectile, FireOriginal> pair in multishotOriginals)
            {
                ItemProcessorProjectile fire = pair.Key;
                FireOriginal original = pair.Value;
                if (fire == null) continue;
                fire.fireAmount.Value = original.Amount;
                fire.spreadProjectile = original.Spread;
                fire.spreadEvenly = original.Evenly;
                if (fire.spreadAngle != null && fire.spreadAngle.UseConstant) fire.spreadAngle.Value = original.Angle;
                if (fire.spreadDirection != null && fire.spreadDirection.UseConstant) fire.spreadDirection.Value = original.Direction;
            }
            multishotOriginals.Clear();
            multishotItem = null;
            multishotCount = 1;
        }

        private static IEnumerable<ItemProcessorProjectile> FireProcessors(SuperItem item)
        {
            if (item == null || item.actionSets == null) yield break;
            foreach (ItemActionSet set in item.actionSets)
            {
                if (set?.actions == null) continue;
                foreach (ItemAction action in set.actions)
                {
                    if (action?.processors == null) continue;
                    foreach (ItemProcessor processor in action.processors)
                        if (processor is ItemProcessorProjectile fire) yield return fire;
                }
            }
        }

        // "No arrows": the bow's own conditions refuse an empty shot silently, so the player is told here, once per press.
        private void Update()
        {
            TryGetDrawnWeapon(out SuperItem live, out InventoryItemDefinition weapon, out string drawnInstance);
            ApplyMultishot(live, drawnInstance);
            if (live != watchedItem) Watch(live);
            if (live == null || weapon == null) return;
            for (int i = 0; i < fireActions.Count; i++)
            {
                (ItemAction action, ProjectileID id) = fireActions[i];
                bool pressed = action != null && action.InputValue;
                bool edge = pressed && !wasPressed[i];
                wasPressed[i] = pressed;
                if (!edge || Time.unscaledTime < nextNoAmmoNotice) continue;
                Ammo entry = pouch != null ? pouch.GetProjectile(id) : null;
                if (entry == null || entry.EffectiveTotal > 0) continue;
                if (((IInventoryRangedWeaponState)this).TryGetDrawn(out _, out int loaded, out int size) && size > 0 && loaded > 0) continue;
                nextNoAmmoNotice = Time.unscaledTime + 1f;
                string kind = weapon.FiresAmmo != null ? weapon.FiresAmmo.PluralName.ToLowerInvariant() : "ammo";
                InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Warning,
                    InventoryLocalization.Format("inventory-v3.ammo.none.title", "No {0}", kind),
                    InventoryLocalization.Format("inventory-v3.ammo.empty.body", "The {0} has nothing to fire.", weapon.DisplayName));
            }
        }

        private void Watch(SuperItem live)
        {
            watchedItem = live;
            fireActions.Clear();
            wasPressed.Clear();
            if (live == null || live.actionSets == null) return;
            foreach (ItemActionSet set in live.actionSets)
            {
                if (set?.actions == null) continue;
                foreach (ItemAction action in set.actions)
                {
                    if (action?.processors == null) continue;
                    foreach (ItemProcessor processor in action.processors)
                    {
                        if (processor is not ItemProcessorProjectile fire || fire.projectileID == null) continue;
                        fireActions.Add((action, fire.projectileID));
                        wasPressed.Add(action.InputValue);
                        break;
                    }
                }
            }
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller controller, PouchManager pouchManager,
            IEnumerable<AmmoBinding> ammoBindings)
        {
            inventory = controller;
            pouch = pouchManager;
            bindings = new List<AmmoBinding>(ammoBindings ?? Array.Empty<AmmoBinding>());
        }

        /// <summary>Catalog setup: the reserves come from the catalog's Ammo list; no per-character bindings.</summary>
        public void EditorConfigure(InventoryV3Controller controller, PouchManager pouchManager, MalbersSuperItemCatalog itemCatalog,
            InventoryLoadoutController inventoryLoadout, MalbersSuperItemBridge superItemBridge)
        {
            inventory = controller;
            pouch = pouchManager;
            catalog = itemCatalog;
            loadout = inventoryLoadout;
            superItems = superItemBridge;
            bindings = new List<AmmoBinding>();
        }
#endif
    }
}
