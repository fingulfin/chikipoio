#if MALBERS_QUESTFORGE
using System;
using System.Collections.Generic;
using MalbersAnimations.QuestForge;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// QuestForge reputation for an Inventory V3 vendor: prices by the player's standing, refusal when hostile, stock
    /// locked behind a standing, and (optionally) reputation earned by trading. Add it to the vendor's GameObject.
    /// It reads QuestForge's standing and changes reputation only through QuestForge's own <c>ApplyChange</c>;
    /// QuestForge itself is never modified.
    /// <para>Who the vendor answers to, first found: a <see cref="FactionMember"/> on this GameObject (its blended
    /// standing), else <see cref="character"/> (the character's blended standing), else <see cref="faction"/>.</para>
    /// Prices follow the five <see cref="FactionDisposition"/> values, as QuestForge asks trading code to; a tier can
    /// override its disposition by stable tier ID. Without QuestForge's managers in the scene the vendor trades at
    /// Neutral.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InventoryVendor))]
    [AddComponentMenu("Malbers/Inventory V3/Integrations/QuestForge Vendor Reputation")]
    public sealed class InventoryQuestForgeVendorReputation : MonoBehaviour, IInventoryPriceModifier, IInventoryVendorAccessGate,
        IInventoryVendorEntryGate, IInventoryVendorStandingSource, IInventoryVendorExtensionState
    {
        [Serializable]
        public sealed class DispositionPricing
        {
            public FactionDisposition disposition;
            [Tooltip("Percent added to buy prices. −10 is 10% off.")]
            [InventoryShowIf(nameof(refuseService), false)]
            [Range(-90f, 500f)] public float buyPercent;
            [Tooltip("Percent added to what the vendor pays. 10 pays 10% more.")]
            [InventoryShowIf(nameof(refuseService), false)]
            [Range(-100f, 500f)] public float sellPercent;
            [Tooltip("The vendor won't trade at all at this standing.")]
            public bool refuseService;

            public DispositionPricing(FactionDisposition value, float buy, float sell, bool refuse)
            {
                disposition = value;
                buyPercent = buy;
                sellPercent = sell;
                refuseService = refuse;
            }
        }

        [Serializable]
        public sealed class TierPricing
        {
            [Tooltip("The QuestForge tier's stable Tier ID (not its display name).")]
            public string tierId;
            [InventoryShowIf(nameof(refuseService), false)]
            [Range(-90f, 500f)] public float buyPercent;
            [InventoryShowIf(nameof(refuseService), false)]
            [Range(-100f, 500f)] public float sellPercent;
            public bool refuseService;
        }

        [Serializable]
        public sealed class StockRequirement
        {
            [Tooltip("The stock entry's item.")]
            public InventoryItemDefinition item;
            [Tooltip("The lowest standing that can buy it.")]
            [InventoryShowIf(nameof(tierId), InventoryShowWhen.NotSet)]
            public FactionDisposition minimum = FactionDisposition.Friendly;
            [Tooltip("Optional: a specific tier ID instead. The player's reputation must be at or above that tier's threshold.")]
            public string tierId;
        }

        [Header("Who the vendor answers to")]
        [Tooltip("Used when there's no Faction Member on this GameObject. A character's standing blends with their faction's.")]
        [SerializeField] private CharacterRelationshipProfile character;
        [Tooltip("Used when there's no Faction Member and no character.")]
        [InventoryShowIf(nameof(character), InventoryShowWhen.NotSet)]
        [SerializeField] private Faction faction;

        [Header("Prices by standing")]
        [SerializeField] private List<DispositionPricing> dispositions = DefaultDispositions();
        [Tooltip("Optional: a tier here wins over its disposition row. For factions with several tiers of the same disposition.")]
        [SerializeField] private List<TierPricing> tierOverrides = new List<TierPricing>();

        [Header("Locked stock")]
        [SerializeField] private List<StockRequirement> requirements = new List<StockRequirement>();

        [Header("Reputation from trading")]
        [Tooltip("Buying here raises the player's reputation. Off by default.")]
        [SerializeField] private bool reputationFromTrading;
        [Tooltip("Reputation points per step of spending.")]
        [InventoryShowIf(nameof(reputationFromTrading))]
        [SerializeField, Min(1)] private int pointsPerStep = 1;
        [Tooltip("How much must be spent (in the counted currency) for one step.")]
        [InventoryShowIf(nameof(reputationFromTrading))]
        [SerializeField, Min(1)] private long spendPerStep = 100;
        [Tooltip("The currency that counts. Empty counts every currency spent.")]
        [InventoryShowIf(nameof(reputationFromTrading))]
        [SerializeField] private InventoryCurrencyDefinition countedCurrency;
        [Tooltip("The most points trading can earn in one window.")]
        [InventoryShowIf(nameof(reputationFromTrading))]
        [SerializeField, Min(1)] private int capPoints = 10;
        [Tooltip("The cap window, in seconds of the vendor's restock clock (play time by default). 3600 is one hour.")]
        [InventoryShowIf(nameof(reputationFromTrading))]
        [SerializeField, Min(1f)] private float capWindowSeconds = 3600f;
        [Tooltip("Let the change spread to allied and opposed factions (QuestForge propagation). Off keeps shopping from moving other factions.")]
        [InventoryShowIf(nameof(reputationFromTrading))]
        [SerializeField] private bool allowPropagation;
        [Tooltip("Show a notification when trading raises the player's standing.")]
        [InventoryShowIf(nameof(reputationFromTrading))]
        [SerializeField] private bool showNotification = true;

        private InventoryVendor vendor;
        private FactionMember member;
        private FactionManager subscribedFactions;
        private CharacterRelationshipManager subscribedRelationships;
        private bool warnedNoManager;
        private long spentTowardsNextStep;
        private double windowStart = double.NaN;
        private int pointsInWindow;

        public const string ExtensionKey = "questforge-reputation";
        public const int ModifierOrder = 200;

        public int Order => ModifierOrder;
        public string StateKey => ExtensionKey;
        public CharacterRelationshipProfile Character => character;
        public Faction Faction => faction;
        public bool ReputationFromTrading => reputationFromTrading;

        public static List<DispositionPricing> DefaultDispositions() => new List<DispositionPricing>
        {
            new DispositionPricing(FactionDisposition.Hostile, 0f, 0f, true),
            new DispositionPricing(FactionDisposition.Unfriendly, 25f, -25f, false),
            new DispositionPricing(FactionDisposition.Neutral, 0f, 0f, false),
            new DispositionPricing(FactionDisposition.Friendly, -10f, 10f, false),
            new DispositionPricing(FactionDisposition.Allied, -20f, 20f, false)
        };

        private void Awake()
        {
            vendor = GetComponent<InventoryVendor>();
            member = GetComponent<FactionMember>();
        }

        private void OnEnable()
        {
            if (vendor == null) vendor = GetComponent<InventoryVendor>();
            if (member == null) member = GetComponent<FactionMember>();
            if (vendor != null) vendor.Transaction += HandleTransaction;
            FactionManager.OnInstanceReady += HandleFactionManagerReady;
            CharacterRelationshipManager.OnInstanceReady += HandleRelationshipManagerReady;
            Subscribe();
        }

        private void OnDisable()
        {
            if (vendor != null) vendor.Transaction -= HandleTransaction;
            FactionManager.OnInstanceReady -= HandleFactionManagerReady;
            CharacterRelationshipManager.OnInstanceReady -= HandleRelationshipManagerReady;
            Unsubscribe();
        }

        // ─── Standing ────────────────────────────────────────────────────────────────────────────────────────────

        private FactionMember Member => member != null ? member : member = GetComponent<FactionMember>();
        private Faction TargetFaction => Member != null ? Member.PrimaryFaction : character != null ? character.Faction : faction;
        private CharacterRelationshipProfile TargetCharacter => Member != null ? Member.profile : character;

        /// <summary>The player's current standing with whoever this vendor answers to, or false without QuestForge's managers.</summary>
        public bool TryResolve(out FactionDisposition disposition, out ReputationTier tier, out string towards)
        {
            disposition = FactionDisposition.Neutral;
            tier = null;
            CharacterRelationshipProfile person = TargetCharacter;
            Faction group = TargetFaction;
            towards = person != null ? person.DisplayName : group != null ? group.DisplayName : string.Empty;
            if (person != null && CharacterRelationshipManager.Instance != null)
            {
                tier = CharacterRelationshipManager.Instance.GetEffectiveTier(person);
                disposition = CharacterRelationshipManager.Instance.GetEffectiveDisposition(person);
                return true;
            }
            if (Member != null && (FactionManager.Instance != null || CharacterRelationshipManager.Instance != null))
            {
                disposition = Member.EffectiveDisposition;
                tier = Member.FactionTier;
                return true;
            }
            if (group != null && FactionManager.Instance != null)
            {
                tier = FactionManager.Instance.GetTier(group);
                disposition = FactionManager.Instance.GetDisposition(group);
                towards = group.DisplayName;
                return true;
            }
            if (!warnedNoManager && (person != null || group != null || Member != null))
            {
                warnedNoManager = true;
                Debug.LogWarning($"[Inventory V3] '{name}' has QuestForge reputation, but the scene has no QuestForge FactionManager or " +
                                 "CharacterRelationshipManager (add the QuestForgeManagers prefab). The vendor trades at Neutral.", this);
            }
            return false;
        }

        /// <summary>The pricing row for the current standing: a tier override when one matches, else the disposition's row.</summary>
        public bool TryGetPricing(out float buyPercent, out float sellPercent, out bool refuse, out string label)
        {
            buyPercent = sellPercent = 0f;
            refuse = false;
            label = null;
            if (!TryResolve(out FactionDisposition disposition, out ReputationTier tier, out string towards)) return false;
            string tierName = tier != null && !string.IsNullOrEmpty(tier.DisplayName) ? tier.DisplayName : disposition.ToString();
            label = string.IsNullOrEmpty(towards) ? tierName
                : InventoryLocalization.Format("inventory-v3.standing.label", "{0} with {1}", tierName, towards);
            TierPricing byTier = tier != null && !string.IsNullOrEmpty(tier.TierID)
                ? tierOverrides.Find(value => value != null && value.tierId == tier.TierID) : null;
            if (byTier != null)
            {
                buyPercent = byTier.buyPercent;
                sellPercent = byTier.sellPercent;
                refuse = byTier.refuseService;
                return true;
            }
            DispositionPricing row = dispositions.Find(value => value != null && value.disposition == disposition);
            if (row == null) return true;
            buyPercent = row.buyPercent;
            sellPercent = row.sellPercent;
            refuse = row.refuseService;
            return true;
        }

        public void Apply(in InventoryPriceQuery query, InventoryPriceQuote quote)
        {
            if (query.Direction == InventoryPriceDirection.Buyback) return;
            if (!TryGetPricing(out float buy, out float sell, out _, out string label)) return;
            float percent = query.Direction == InventoryPriceDirection.Buy ? buy : sell;
            quote.AddPercent(label, percent, ExtensionKey);
        }

        public bool CanTrade(InventoryVendor tradingVendor, out string reason)
        {
            reason = null;
            if (!TryGetPricing(out _, out _, out bool refuse, out _) || !refuse) return true;
            TryResolve(out _, out _, out string towards);
            reason = string.IsNullOrEmpty(towards)
                ? InventoryLocalization.Get("inventory-v3.standing.refused", "They won't trade with you.")
                : InventoryLocalization.Format("inventory-v3.standing.refused-by", "{0} won't trade with you.", towards);
            return false;
        }

        public bool IsAvailable(InventoryVendor tradingVendor, int entryIndex, out string reason)
        {
            reason = null;
            InventoryVendorDefinition definition = tradingVendor != null ? tradingVendor.Definition : null;
            if (definition == null || entryIndex < 0 || entryIndex >= definition.Stock.Count) return true;
            InventoryItemDefinition item = definition.Stock[entryIndex]?.Item;
            StockRequirement requirement = item != null ? requirements.Find(value => value != null && value.item == item) : null;
            if (requirement == null) return true;
            TryResolve(out FactionDisposition disposition, out _, out _);

            if (!string.IsNullOrEmpty(requirement.tierId))
            {
                ReputationTier needed = FindTier(requirement.tierId, out int current);
                if (needed == null) return true; // Validation reports unknown tier IDs; never lock on a typo.
                if (current >= needed.Threshold) return true;
                reason = InventoryLocalization.Format("inventory-v3.standing.requires", "Requires {0}", needed.DisplayName);
                return false;
            }
            if (disposition >= requirement.minimum) return true;
            reason = InventoryLocalization.Format("inventory-v3.standing.requires", "Requires {0}", requirement.minimum.ToString());
            return false;
        }

        // A tier by ID on the character (their blended score) or the faction, and the player's value to compare.
        private ReputationTier FindTier(string tierId, out int current)
        {
            current = 0;
            CharacterRelationshipProfile person = TargetCharacter;
            if (person != null)
            {
                ReputationTier tier = person.GetTierById(tierId);
                if (tier != null)
                {
                    if (CharacterRelationshipManager.Instance != null)
                        current = person.Denormalize(CharacterRelationshipManager.Instance.GetEffectiveNormalized(person));
                    else current = person.StartingScore;
                    return tier;
                }
            }
            Faction group = TargetFaction;
            if (group != null)
            {
                ReputationTier tier = group.GetTierById(tierId);
                if (tier != null)
                {
                    current = FactionManager.Instance != null ? FactionManager.Instance.GetReputation(group) : group.StartingReputation;
                    return tier;
                }
            }
            return null;
        }

        public bool TryGetStanding(InventoryVendor tradingVendor, out InventoryVendorStanding standing)
        {
            standing = default;
            if (!TryResolve(out FactionDisposition disposition, out ReputationTier tier, out string towards)) return false;
            TryGetPricing(out float buy, out float sell, out bool refuse, out _);
            string tierName = tier != null && !string.IsNullOrEmpty(tier.DisplayName) ? tier.DisplayName : disposition.ToString();
            Color color = tier != null ? tier.Color : Color.white;
            standing = new InventoryVendorStanding(tierName, towards, color, buy, sell, refuse);
            return true;
        }

        /// <summary>The tier IDs this component names that its faction or character doesn't have (for validation).</summary>
        public IEnumerable<string> UnknownTierIds()
        {
            var ids = new List<string>();
            foreach (TierPricing value in tierOverrides) if (value != null && !string.IsNullOrEmpty(value.tierId)) ids.Add(value.tierId);
            foreach (StockRequirement value in requirements) if (value != null && !string.IsNullOrEmpty(value.tierId)) ids.Add(value.tierId);
            foreach (string id in ids)
                if (FindTier(id, out _) == null) yield return id;
        }

        /// <summary>True when this component has nobody to answer to (no Faction Member, character, or faction).</summary>
        public bool HasNoTarget => Member == null && character == null && faction == null;

        // ─── Keeping prices current ──────────────────────────────────────────────────────────────────────────────

        private void Subscribe()
        {
            if (subscribedFactions == null && FactionManager.Instance != null)
            {
                subscribedFactions = FactionManager.Instance;
                subscribedFactions.OnTransactionApplied += HandleFactionChange;
                subscribedFactions.OnFactionStateSynchronized += HandleSynchronized;
            }
            if (subscribedRelationships == null && CharacterRelationshipManager.Instance != null)
            {
                subscribedRelationships = CharacterRelationshipManager.Instance;
                subscribedRelationships.OnTransactionApplied += HandleRelationshipChange;
                subscribedRelationships.OnRelationshipStateSynchronized += HandleSynchronized;
            }
        }

        private void Unsubscribe()
        {
            if (subscribedFactions != null)
            {
                subscribedFactions.OnTransactionApplied -= HandleFactionChange;
                subscribedFactions.OnFactionStateSynchronized -= HandleSynchronized;
                subscribedFactions = null;
            }
            if (subscribedRelationships != null)
            {
                subscribedRelationships.OnTransactionApplied -= HandleRelationshipChange;
                subscribedRelationships.OnRelationshipStateSynchronized -= HandleSynchronized;
                subscribedRelationships = null;
            }
        }

        private void HandleFactionManagerReady(FactionManager _) { Subscribe(); PricesChanged(); }
        private void HandleRelationshipManagerReady(CharacterRelationshipManager _) { Subscribe(); PricesChanged(); }
        private void HandleFactionChange(ReputationChangeResult _) => PricesChanged();
        private void HandleRelationshipChange(RelationshipChangeResult _) => PricesChanged();
        private void HandleSynchronized() => PricesChanged();
        private void PricesChanged() => vendor?.NotifyPricesChanged();

        // ─── Reputation from trading ─────────────────────────────────────────────────────────────────────────────

        /// <summary>Counts a committed trade towards reputation (buys only). Public so tests and custom flows can feed it.</summary>
        public void HandleTransaction(InventoryVendorTransaction transaction)
        {
            if (!reputationFromTrading || transaction.Kind != InventoryVendorTransactionKind.Purchase) return;
            long spent = countedCurrency != null ? transaction.AmountIn(countedCurrency.CurrencyId) : transaction.TotalAmount;
            if (spent <= 0) return;
            spentTowardsNextStep += spent;
            long step = Math.Max(1, spendPerStep);
            long steps = spentTowardsNextStep / step;
            if (steps <= 0) return;
            spentTowardsNextStep -= steps * step;

            double now = vendor != null ? vendor.RestockClock.Now : 0;
            if (double.IsNaN(windowStart) || now < windowStart || now - windowStart >= capWindowSeconds)
            {
                windowStart = now;
                pointsInWindow = 0;
            }
            int wanted = (int)Math.Min(int.MaxValue, steps * Math.Max(1, pointsPerStep));
            int points = Math.Min(wanted, Math.Max(0, capPoints - pointsInWindow));
            if (points <= 0) return;
            if (ApplyReputation(points)) pointsInWindow += points;
        }

        /// <summary>Changes reputation through QuestForge. Returns false when there was nothing to change or no manager.</summary>
        private bool ApplyReputation(int points)
        {
            string vendorName = vendor != null && vendor.Definition != null ? vendor.Definition.DisplayName : name;
            var context = new ReputationChangeContext(
                InventoryLocalization.Format("inventory-v3.standing.trade-reason", "Traded with {0}", vendorName),
                ReputationChangeSource.Interaction,
                "inventory-vendor:" + (vendor != null ? vendor.VendorId : name),
                ReputationApplyPolicy.Always,
                showNotification,
                allowPropagation);
            bool applied = false;
            CharacterRelationshipProfile person = TargetCharacter;
            Faction group = TargetFaction;
            if (person != null && CharacterRelationshipManager.Instance != null)
                applied = CharacterRelationshipManager.Instance.ApplyChange(RelationshipChangeRequest.Modify(person, points, context)).Success;
            else if (group != null && FactionManager.Instance != null)
                applied = FactionManager.Instance.ApplyChange(ReputationChangeRequest.Modify(group, points, context)).Success;
            // QuestForge shows the notice itself when its reputation notifications (or its V3 bridge) are in the scene.
            if (applied && showNotification && !QuestForgeShowsStanding())
                InventoryNotificationManager.Instance?.Notify(new InventoryNotificationRequest(InventoryNotificationKind.Success,
                    InventoryLocalization.Get("inventory-v3.standing.notice-title", "STANDING IMPROVED"),
                    InventoryLocalization.Format("inventory-v3.standing.notice-body", "{0} +{1}", vendorName, points))
                { Category = InventoryNotificationCategory.Quest, CoalesceKey = "standing:" + vendorName });
            return applied;
        }

        private static bool QuestForgeShowsStanding()
        {
            ReputationNotificationManager own = FindAnyObjectByType<ReputationNotificationManager>();
            if (own != null && own.isActiveAndEnabled) return true;
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>())
                if (behaviour != null && behaviour.isActiveAndEnabled && behaviour.GetType().Name == "ReputationToInventoryV3Bridge") return true;
            return false;
        }

        [Serializable]
        private sealed class SavedState
        {
            public long spentTowardsNextStep;
            public double windowStart = double.NaN;
            public int pointsInWindow;
        }

        public string CaptureState() => JsonUtility.ToJson(new SavedState
        {
            spentTowardsNextStep = spentTowardsNextStep,
            windowStart = windowStart,
            pointsInWindow = pointsInWindow
        });

        public void RestoreState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            SavedState state = JsonUtility.FromJson<SavedState>(json);
            if (state == null) return;
            spentTowardsNextStep = Math.Max(0, state.spentTowardsNextStep);
            windowStart = state.windowStart;
            pointsInWindow = Math.Max(0, state.pointsInWindow);
        }

#if UNITY_EDITOR
        public void EditorConfigure(CharacterRelationshipProfile targetCharacter, Faction targetFaction)
        {
            character = targetCharacter;
            faction = targetFaction;
        }

        public void EditorSetRequirements(IEnumerable<StockRequirement> values) =>
            requirements = values != null ? new List<StockRequirement>(values) : new List<StockRequirement>();

        public void EditorSetTierOverrides(IEnumerable<TierPricing> values) =>
            tierOverrides = values != null ? new List<TierPricing>(values) : new List<TierPricing>();

        public void EditorSetTradeReputation(bool enabled, int points = 1, long spend = 100, int cap = 10, float windowSeconds = 3600f,
            InventoryCurrencyDefinition currency = null, bool propagation = false)
        {
            reputationFromTrading = enabled;
            pointsPerStep = Math.Max(1, points);
            spendPerStep = Math.Max(1, spend);
            capPoints = Math.Max(1, cap);
            capWindowSeconds = Mathf.Max(1f, windowSeconds);
            countedCurrency = currency;
            allowPropagation = propagation;
        }

        private void Reset()
        {
            dispositions = DefaultDispositions();
            member = GetComponent<FactionMember>();
        }
#endif
    }
}
#endif
