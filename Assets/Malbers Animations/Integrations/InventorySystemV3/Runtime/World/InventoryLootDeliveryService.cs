using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What a Loot Drop or spawner does with what it rolled.</summary>
    public sealed class InventoryLootDeliveryRequest
    {
        public IReadOnlyList<InventoryLootRoll> Rolls;
        public InventoryLootDelivery Delivery = InventoryLootDelivery.ScatteredWorldDrops;
        /// <summary>Where the loot comes from (a crate's centre, the spawn point).</summary>
        public Vector3 Origin;
        public Quaternion Rotation = Quaternion.identity;
        /// <summary>The object the loot comes from. Landing ignores its colliders; a body delivery puts the loot on it.</summary>
        public GameObject Source;
        /// <summary>The name a body or bag shows. Empty: the source's or the bag's name.</summary>
        public string DisplayName;
        /// <summary>The bag to use. Empty: the shipped bag in Loot Settings.</summary>
        public InventoryLootBag BagPrefab;
        /// <summary>The inventory direct loot goes into. Empty: the player's.</summary>
        public InventoryV3Controller Inventory;
        /// <summary>How far scattered loot spreads. 0 or less: Loot Settings.</summary>
        public float ScatterRadius = -1f;
        public int Seed;
    }

    /// <summary>The result of a delivery: how much was delivered, and the bag or body it went into (if any).</summary>
    public readonly struct InventoryLootDeliveryResult
    {
        public InventoryLootDeliveryResult(InventoryOperationResult result, InventoryLootBag bag, IReadOnlyList<Component> spawned)
        {
            Result = result;
            Bag = bag;
            Spawned = spawned ?? Array.Empty<Component>();
        }

        public InventoryOperationResult Result { get; }
        public InventoryLootBag Bag { get; }
        /// <summary>World items and coins scattered on the ground.</summary>
        public IReadOnlyList<Component> Spawned { get; }
    }

    /// <summary>
    /// Puts rolled loot into the world: scattered on the ground with a burst, in a bag, on a body, or straight into the
    /// inventory. Everything it needs is found at runtime (see <see cref="InventoryLootRuntime"/>).
    /// </summary>
    public static class InventoryLootDeliveryService
    {
        /// <summary>Raised for each loot interactable created at runtime, so an integration can add its own interaction (Malbers).</summary>
        public static event Action<InventoryWorldInteractable> InteractableCreated;

        public static InventoryLootDeliveryResult Deliver(InventoryLootDeliveryRequest request)
        {
            var rolls = new List<InventoryLootRoll>();
            if (request?.Rolls != null)
                foreach (InventoryLootRoll roll in request.Rolls)
                    if (roll.IsValid) rolls.Add(roll);
            if (rolls.Count == 0)
                return new InventoryLootDeliveryResult(InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Nothing dropped."), null, null);

            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Loot);
            switch (request.Delivery)
            {
                case InventoryLootDelivery.SingularLootBag:
                {
                    InventoryLootBag bag = CreateBagWith(rolls, request);
                    return new InventoryLootDeliveryResult(bag != null
                        ? InventoryOperationResult.Success(Total(rolls))
                        : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The loot bag could not be created."), bag, null);
                }
                case InventoryLootDelivery.LootableBody:
                {
                    InventoryLootBag body = request.Source != null ? CreateBody(request.Source, rolls, request.DisplayName) : CreateBagWith(rolls, request);
                    return new InventoryLootDeliveryResult(InventoryOperationResult.Success(Total(rolls)), body, null);
                }
                case InventoryLootDelivery.DirectAutoLoot:
                    return DeliverDirect(rolls, request);
                default:
                    return Scatter(rolls, request);
            }
        }

        // ─── Scattered ──────────────────────────────────────────────────────────────────────────────────────────

        private static InventoryLootDeliveryResult Scatter(List<InventoryLootRoll> rolls, InventoryLootDeliveryRequest request)
        {
            InventoryLootSettings settings = InventoryLootSettings.Active;
            float radius = request.ScatterRadius > 0f ? request.ScatterRadius : settings.ScatterRadius;
            var random = new System.Random(request.Seed != 0 ? request.Seed : Environment.TickCount);
            var spawned = new List<Component>();
            int total = 0;
            float turn = (float)(random.NextDouble() * Math.PI * 2d);
            Vector3 start = request.Origin + Vector3.up * 0.6f;
            for (int i = 0; i < rolls.Count; i++)
            {
                // Spread evenly round the source, a little jittered, so the pieces don't pile up.
                float angle = turn + (float)(Math.PI * 2d) * i / rolls.Count + (float)(random.NextDouble() - 0.5d) * 0.5f;
                float distance = rolls.Count == 1 ? radius * 0.5f : radius * (0.55f + 0.45f * (float)random.NextDouble());
                Vector3 target = request.Origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                Component piece = SpawnPiece(rolls[i], start, target, request, i * 0.04f);
                if (piece == null) continue;
                spawned.Add(piece);
                total += rolls[i].Quantity;
            }

            return new InventoryLootDeliveryResult(total > 0
                ? InventoryOperationResult.Success(total)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No world items were spawned."), null, spawned);
        }

        /// <summary>Drops one roll on the ground near <paramref name="origin"/> with a burst. Returns the world item or coin.</summary>
        public static Component DropOne(InventoryLootRoll roll, Vector3 origin, GameObject source = null)
        {
            var request = new InventoryLootDeliveryRequest { Origin = origin, Source = source };
            float angle = UnityEngine.Random.value * Mathf.PI * 2f;
            Vector3 target = origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * InventoryLootSettings.Active.ScatterRadius * 0.6f;
            return SpawnPiece(roll, origin + Vector3.up * 0.6f, target, request, 0f);
        }

        private static Component SpawnPiece(InventoryLootRoll roll, Vector3 start, Vector3 target, InventoryLootDeliveryRequest request, float delay)
        {
            if (roll.IsCurrency)
            {
                Vector3 coinLanding = GroundPoint(target, request.Origin, request.Source, 0.05f);
                InventoryCurrencyPickup coin = CreateCoin(roll.Currency, roll.Quantity, start);
                if (coin == null) return null;
                InventoryLootBurst.Launch(coin, start, coinLanding, delay, null);
                return coin;
            }

            InventoryWorldItem item = InventoryWorldDropService.CreateWorldItem(roll.Item, start, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            if (item == null) return null;
            item.Initialize(roll.Item, roll.Quantity, roll.Item.MaxDurability, null,
                request.Inventory != null ? request.Inventory : InventoryLootRuntime.Inventory);
            if (!roll.Modifications.IsEmpty) item.SetModifications(roll.Modifications);
            item.MarkLoot(false);
            Vector3 landing = GroundPoint(target, request.Origin, request.Source, HalfHeight(item));
            InventoryWorldItem captured = item;
            InventoryLootBurst.Launch(item, start, landing, delay, () =>
            {
                if (captured != null) captured.MarkLoot(true);
            });
            return item;
        }

        /// <summary>
        /// The spot on the ground under <paramref name="target"/>, lifted by <paramref name="lift"/>. Ignores the source's own
        /// colliders and triggers. With no ground under it, the ground under <paramref name="fallback"/>, else the target itself.
        /// </summary>
        public static Vector3 GroundPoint(Vector3 target, Vector3 fallback, GameObject source, float lift)
        {
            LayerMask layers = InventoryLootSettings.Active.GroundLayers;
            if (TryGround(target, layers, source, out Vector3 point) || TryGround(fallback, layers, source, out point))
                return point + Vector3.up * lift;
            return target + Vector3.up * lift;
        }

        private static readonly RaycastHit[] hits = new RaycastHit[16];

        private static bool TryGround(Vector3 at, LayerMask layers, GameObject source, out Vector3 point)
        {
            int count = Physics.RaycastNonAlloc(at + Vector3.up * 2.5f, Vector3.down, hits, 8f, layers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            point = at;
            Transform sourceRoot = source != null ? source.transform.root : null;
            for (int i = 0; i < count; i++)
            {
                Transform hit = hits[i].collider.transform;
                if (sourceRoot != null && hit.root == sourceRoot) continue;
                if (hits[i].collider.attachedRigidbody != null && !hits[i].collider.attachedRigidbody.isKinematic) continue;
                if (hits[i].distance < best) { best = hits[i].distance; point = hits[i].point; }
            }
            return best < float.MaxValue;
        }

        private static float HalfHeight(Component item)
        {
            Collider collider = item.GetComponentInChildren<Collider>();
            if (collider != null && !collider.isTrigger) return Mathf.Clamp(collider.bounds.extents.y, 0.03f, 0.6f);
            Renderer renderer = item.GetComponentInChildren<Renderer>();
            return renderer != null ? Mathf.Clamp(renderer.bounds.extents.y, 0.03f, 0.6f) : 0.1f;
        }

        // ─── Coins ─────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>A coin pile on the ground that goes into the player's wallet when walked over.</summary>
        public static InventoryCurrencyPickup CreateCoin(InventoryCurrencyDefinition currency, long amount, Vector3 position)
        {
            if (currency == null || amount <= 0) return null;
            var root = new GameObject(currency.DisplayName + " ×" + amount);
            root.SetActive(false);
            root.transform.position = position;

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = "Coins";
            UnityEngine.Object.Destroy(visual.GetComponent<Collider>());
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = new Vector3(0.28f, 0.03f, 0.28f);
            Renderer renderer = visual.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material material = renderer.material;
                var tint = new Color(0.96f, 0.76f, 0.26f, 1f);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
                if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.8f);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.7f;
            InventoryCurrencyPickup pickup = root.AddComponent<InventoryCurrencyPickup>();
            pickup.ConfigureDropped(currency, amount);
            root.SetActive(true);
            return pickup;
        }

        // ─── Bags and bodies ───────────────────────────────────────────────────────────────────────────────────

        private static InventoryLootBag CreateBagWith(List<InventoryLootRoll> rolls, InventoryLootDeliveryRequest request)
        {
            InventoryLootSettings settings = InventoryLootSettings.Active;
            InventoryLootBag prefab = request.BagPrefab != null ? request.BagPrefab : settings.LootBagPrefab;
            InventoryLootBag bag = CreateBag(prefab, request.Origin, request.Rotation);
            if (bag == null) return null;
            bag.SetPrefabKey(settings.KeyFor(prefab));
            if (!string.IsNullOrWhiteSpace(request.DisplayName)) bag.SetDisplayName(request.DisplayName);
            bag.Initialize(rolls);
            return bag;
        }

        /// <summary>
        /// A loot bag from <paramref name="prefab"/> (or a plain one when it's empty), created at runtime with its own saved
        /// identity and an interaction, so it opens like one placed in the scene.
        /// </summary>
        public static InventoryLootBag CreateBag(InventoryLootBag prefab, Vector3 position, Quaternion rotation)
        {
            // Built under an inactive holder, so it gets its runtime identity before it is enabled and saved.
            var holder = new GameObject("Loot Spawn");
            holder.SetActive(false);
            InventoryLootBag bag;
            if (prefab != null)
            {
                bag = UnityEngine.Object.Instantiate(prefab, position, rotation, holder.transform);
                bag.name = prefab.name;
            }
            else bag = BuildPlainBag(holder.transform, position, rotation);
            bag.MarkRuntime();
            bag.transform.SetParent(null, true);
            if (Application.isPlaying) UnityEngine.Object.Destroy(holder);
            else UnityEngine.Object.DestroyImmediate(holder);
            EnsureInteraction(bag.gameObject, bag, InventoryLocalization.Get("inventory-v3.prompt.loot-bag", "Loot"));
            return bag;
        }

        /// <summary>Puts <paramref name="rolls"/> on a dead creature: walk up to it to open it, or hold interact to take all.</summary>
        public static InventoryLootBag CreateBody(GameObject creature, IEnumerable<InventoryLootRoll> rolls, string displayName = null)
        {
            if (creature == null) return null;
            var child = new GameObject("Loot");
            child.SetActive(false);
            child.transform.SetParent(creature.transform, false);
            int itemLayer = LayerMask.NameToLayer("Item");
            if (itemLayer >= 0) child.layer = itemLayer;

            Bounds bounds = WorldBounds(creature);
            var box = child.AddComponent<BoxCollider>();
            box.isTrigger = true;
            Vector3 scale = child.transform.lossyScale;
            box.center = child.transform.InverseTransformPoint(bounds.center);
            box.size = new Vector3(
                Mathf.Max(1f, bounds.size.x) / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
                Mathf.Max(0.8f, bounds.size.y) / Mathf.Max(0.0001f, Mathf.Abs(scale.y)),
                Mathf.Max(1f, bounds.size.z) / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));

            InventoryLootBag bag = child.AddComponent<InventoryLootBag>();
            bag.MarkRuntime();
            string title = string.IsNullOrWhiteSpace(displayName) ? creature.name.Replace("(Clone)", string.Empty).Trim() : displayName;
            EnsureInteraction(child, bag, title, activate: false);
            child.SetActive(true);
            bag.InitializeBody(rolls, title);
            RaiseCreated(child.GetComponent<InventoryWorldInteractable>());
            return bag;
        }

        private static void EnsureInteraction(GameObject target, InventoryLootBag bag, string title, bool activate = true)
        {
            InventoryWorldInteractable interactable = target.GetComponent<InventoryWorldInteractable>();
            bool created = interactable == null;
            if (created) interactable = target.AddComponent<InventoryWorldInteractable>();
            interactable.Configure(InventoryInteractionKind.Loot, title, string.Empty, bag);
            if (target.GetComponent<Collider>() == null)
            {
                var sphere = target.AddComponent<SphereCollider>();
                sphere.isTrigger = true;
                sphere.radius = 0.6f;
            }
            if (activate) RaiseCreated(interactable);
        }

        private static void RaiseCreated(InventoryWorldInteractable interactable)
        {
            if (interactable == null) return;
            try { InteractableCreated?.Invoke(interactable); }
            catch (Exception exception) { Debug.LogException(exception); }
        }

        private static InventoryLootBag BuildPlainBag(Transform parent, Vector3 position, Quaternion rotation)
        {
            GameObject root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            root.name = "Loot Bag";
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position + Vector3.up * 0.3f, rotation);
            root.transform.localScale = new Vector3(0.55f, 0.3f, 0.55f);
            int itemLayer = LayerMask.NameToLayer("Item");
            if (itemLayer >= 0) root.layer = itemLayer;
            Renderer renderer = root.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material material = renderer.material;
                var tint = new Color(0.47f, 0.35f, 0.22f, 1f);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
                if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            }
            return root.AddComponent<InventoryLootBag>();
        }

        private static Bounds WorldBounds(GameObject target)
        {
            bool found = false;
            var bounds = new Bounds(target.transform.position + Vector3.up * 0.5f, Vector3.one);
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
            {
                if (renderer is ParticleSystemRenderer || renderer is LineRenderer || !renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        // ─── Direct ────────────────────────────────────────────────────────────────────────────────────────────

        private static InventoryLootDeliveryResult DeliverDirect(List<InventoryLootRoll> rolls, InventoryLootDeliveryRequest request)
        {
            InventoryV3Controller inventory = request.Inventory != null ? request.Inventory : InventoryLootRuntime.Inventory;
            if (inventory == null)
                return new InventoryLootDeliveryResult(InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "A target inventory is required."), null, null);
            InventoryCurrencyAccount wallet = InventoryCurrencyAccount.Player;
            int collected = 0;
            var overflow = new List<InventoryLootRoll>();
            foreach (InventoryLootRoll roll in rolls)
            {
                if (roll.IsCurrency)
                {
                    if (wallet != null && wallet.Ledger != null && wallet.Ledger.Add(roll.Currency.CurrencyId, roll.Quantity, "Loot collected"))
                    {
                        collected += roll.Quantity;
                        InventoryLootRuntime.Showcase?.ReportCurrencyCollected(roll.Currency, roll.Quantity);
                    }
                    else overflow.Add(roll);
                    continue;
                }

                int added = AddItem(inventory, roll);
                collected += added;
                if (added < roll.Quantity) overflow.Add(new InventoryLootRoll(roll.Item, roll.Quantity - added, roll.Modifications));
            }

            // What didn't fit lands next to the player instead of vanishing.
            List<Component> spawned = null;
            if (overflow.Count > 0)
            {
                Transform player = InventoryLootRuntime.PlayerTransform;
                var spill = new InventoryLootDeliveryRequest
                {
                    Rolls = overflow, Origin = player != null ? player.position : request.Origin, Source = player != null ? player.gameObject : null,
                    Inventory = inventory, ScatterRadius = 1.2f, Seed = request.Seed
                };
                spawned = new List<Component>(Scatter(overflow, spill).Spawned);
            }

            return new InventoryLootDeliveryResult(collected > 0
                ? InventoryOperationResult.Success(collected)
                : InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "No generated loot fit in the inventory."), null, spawned);
        }

        private static int AddItem(InventoryV3Controller inventory, InventoryLootRoll roll)
        {
            if (roll.Modifications.IsEmpty || roll.Item.Stackable)
            {
                InventoryOperationResult result = inventory.AddItem(roll.Item, roll.Quantity);
                return result.Succeeded ? result.QuantityChanged : 0;
            }

            int added = 0;
            for (int i = 0; i < roll.Quantity; i++)
            {
                InventoryOperationResult result = inventory.AddExistingItem(new InventoryItemState(roll.Item, 1, roll.Item.MaxDurability, 0,
                    Guid.NewGuid().ToString("N"), roll.Modifications));
                if (!result.Succeeded) break;
                added++;
            }
            return added;
        }

        private static int Total(List<InventoryLootRoll> rolls)
        {
            int total = 0;
            foreach (InventoryLootRoll roll in rolls) total += roll.Quantity;
            return total;
        }
    }
}
