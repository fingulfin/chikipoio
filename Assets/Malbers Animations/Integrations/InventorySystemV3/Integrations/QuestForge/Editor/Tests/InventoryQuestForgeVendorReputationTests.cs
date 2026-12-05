#if MALBERS_QUESTFORGE
using System.Collections.Generic;
using System.Reflection;
using MalbersAnimations.QuestForge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Tests
{
    /// <summary>
    /// SHOPS_PLAN S5: vendor reputation through QuestForge, with a real FactionManager and CharacterRelationshipManager
    /// made in the test. QuestForge is only read and called through its public API; nothing in it is changed.
    /// </summary>
    public sealed class InventoryQuestForgeVendorReputationTests
    {
        private readonly List<Object> created = new List<Object>();
        private InventoryCurrencyDefinition gold;
        private InventoryItemDefinition sword;
        private InventoryItemDefinition blade;
        private Faction merchants;
        private FactionManager factions;
        private CharacterRelationshipManager relationships;

        [SetUp]
        public void SetUp()
        {
            ClearManagers();
            gold = Make<InventoryCurrencyDefinition>();
            gold.EditorSetData("gold", "Gold", null, 0, 1f);
            sword = Item("sword", 40);
            blade = Item("blade", 300);
            merchants = FactionAsset("test_merchants", "Merchants");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created)
            {
                if (value is GameObject go)
                    foreach (InventoryQuestForgeVendorReputation reputation in go.GetComponents<InventoryQuestForgeVendorReputation>())
                        Call(reputation, "OnDisable");
            }
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
            ClearManagers();
        }

        [Test]
        public void Prices_FollowTheDisposition_AndHostileRefusesService()
        {
            CreateFactionManager(merchants);
            (InventoryVendor vendor, InventoryQuestForgeVendorReputation reputation) = Vendor();
            reputation.EditorConfigure(null, merchants);

            InventoryPriceQuote neutral = vendor.QuoteBuy(0, "gold");
            Assert.That(neutral.UnitPrice, Is.EqualTo(150));
            Assert.That(neutral.IsAdjusted, Is.False, "Neutral changes nothing.");

            factions.SetReputation(merchants, 300);
            InventoryPriceQuote friendly = vendor.QuoteBuy(0, "gold");
            Assert.That(friendly.UnitPrice, Is.EqualTo(135), "Friendly: 10% off.");
            Assert.That(friendly.Adjustments[0].Label, Is.EqualTo("Friendly with Merchants"));
            Assert.That(friendly.Adjustments[0].Source, Is.EqualTo(InventoryQuestForgeVendorReputation.ExtensionKey));
            Assert.That(vendor.QuoteSell(sword).UnitPrice, Is.EqualTo(44), "Friendly: pays 10% more.");
            Assert.That(vendor.TryGetStanding(out InventoryVendorStanding standing), Is.True);
            Assert.That(standing.Name, Is.EqualTo("Friendly"));
            Assert.That(standing.Towards, Is.EqualTo("Merchants"));
            Assert.That(standing.EffectText, Is.EqualTo("10% off · pays 10% more"));

            factions.SetReputation(merchants, -100);
            Assert.That(vendor.QuoteBuy(0, "gold").UnitPrice, Is.EqualTo(188), "Unfriendly: 150 + 25% = 187.5, buys round up.");

            factions.SetReputation(merchants, -1000);
            Assert.That(vendor.CanTrade(out string reason), Is.False);
            Assert.That(reason, Is.EqualTo("Merchants won't trade with you."));
            Assert.That(vendor.QuoteBuy(0, "gold").BlockReason, Is.EqualTo(reason));
        }

        [Test]
        public void ATierOverride_WinsOverItsDisposition()
        {
            CreateFactionManager(merchants);
            (InventoryVendor vendor, InventoryQuestForgeVendorReputation reputation) = Vendor();
            reputation.EditorConfigure(null, merchants);
            reputation.EditorSetTierOverrides(new[] { new InventoryQuestForgeVendorReputation.TierPricing { tierId = "friendly", buyPercent = -30f } });
            factions.SetReputation(merchants, 300);
            Assert.That(vendor.QuoteBuy(0, "gold").UnitPrice, Is.EqualTo(105));
            factions.SetReputation(merchants, 800);
            Assert.That(vendor.QuoteBuy(0, "gold").UnitPrice, Is.EqualTo(120), "Allied has no override: its row's −20% applies.");
        }

        [Test]
        public void LockedStock_ShowsWhatItNeeds_AndUnlocksAtThatStanding()
        {
            CreateFactionManager(merchants);
            (InventoryVendor vendor, InventoryQuestForgeVendorReputation reputation) = Vendor();
            reputation.EditorConfigure(null, merchants);
            reputation.EditorSetRequirements(new[]
            {
                new InventoryQuestForgeVendorReputation.StockRequirement { item = blade, minimum = FactionDisposition.Allied },
                new InventoryQuestForgeVendorReputation.StockRequirement { item = sword, tierId = "friendly" }
            });

            Assert.That(vendor.IsEntryAvailable(1, out string reason), Is.False);
            Assert.That(reason, Is.EqualTo("Requires Allied"));
            Assert.That(vendor.QuoteBuy(1, "gold").BlockReason, Is.EqualTo("Requires Allied"));
            Assert.That(vendor.IsEntryAvailable(0, out reason), Is.False, "Tier form: below the Friendly threshold.");
            Assert.That(reason, Is.EqualTo("Requires Friendly"));

            factions.SetReputation(merchants, 250);
            Assert.That(vendor.IsEntryAvailable(0, out _), Is.True, "At the threshold.");
            Assert.That(vendor.IsEntryAvailable(1, out _), Is.False);
            factions.SetReputation(merchants, 750);
            Assert.That(vendor.IsEntryAvailable(1, out _), Is.True);

            reputation.EditorSetRequirements(new[] { new InventoryQuestForgeVendorReputation.StockRequirement { item = sword, tierId = "no_such_tier" } });
            Assert.That(vendor.IsEntryAvailable(0, out _), Is.True, "A typo never locks stock.");
            CollectionAssert.AreEqual(new[] { "no_such_tier" }, new List<string>(reputation.UnknownTierIds()));
        }

        [Test]
        public void ACharacter_UsesTheirBlendedStanding_NotTheirPersonalOne()
        {
            CreateFactionManager(merchants);
            CharacterRelationshipProfile tobias = Make<CharacterRelationshipProfile>();
            tobias.CharacterID = "test_tobias";
            tobias.DisplayName = "Tobias";
            tobias.Faction = merchants;
            tobias.FactionInfluence = 0.5f;
            tobias.MinScore = -100;
            tobias.MaxScore = 100;
            tobias.Tiers = Tiers(-100, -25, 0, 25, 75);
            CreateRelationshipManager(tobias);
            (InventoryVendor vendor, InventoryQuestForgeVendorReputation reputation) = Vendor();
            reputation.EditorConfigure(tobias, null);

            relationships.ModifyRelationship(tobias, 100);
            factions.SetReputation(merchants, -1000);
            Assert.That(relationships.GetPersonalTier(tobias).Disposition, Is.EqualTo(FactionDisposition.Allied), "Personally, Allied.");
            Assert.That(vendor.CanTrade(out _), Is.True, "Blended with a hostile faction, he's Neutral: he still trades.");
            Assert.That(vendor.QuoteBuy(0, "gold").UnitPrice, Is.EqualTo(150));
            Assert.That(vendor.TryGetStanding(out InventoryVendorStanding standing), Is.True);
            Assert.That(standing.Towards, Is.EqualTo("Tobias"));
        }

        [Test]
        public void TradingEarnsReputation_ThroughQuestForge_UpToTheCap_WithoutPropagation()
        {
            CreateFactionManager(merchants);
            (InventoryVendor vendor, InventoryQuestForgeVendorReputation reputation) = Vendor();
            reputation.EditorConfigure(null, merchants);
            reputation.EditorSetTradeReputation(true, points: 1, spend: 100, cap: 3, windowSeconds: 3600f, currency: gold);
            var results = new List<ReputationChangeResult>();
            factions.OnTransactionApplied += results.Add;
            var clock = new InventoryPlayTimeClock { Now = 10 };
            vendor.SetRestockClock(clock);

            reputation.HandleTransaction(Trade(InventoryVendorTransactionKind.Purchase, 250));
            Assert.That(factions.GetReputation(merchants), Is.EqualTo(2), "250 Gold is two steps; 50 carries over.");
            reputation.HandleTransaction(Trade(InventoryVendorTransactionKind.Sale, 10_000));
            Assert.That(factions.GetReputation(merchants), Is.EqualTo(2), "Sales don't count.");
            reputation.HandleTransaction(Trade(InventoryVendorTransactionKind.Purchase, 250));
            Assert.That(factions.GetReputation(merchants), Is.EqualTo(3), "300 is three steps, but the cap of 3 allows one more.");
            reputation.HandleTransaction(Trade(InventoryVendorTransactionKind.Purchase, 500));
            Assert.That(factions.GetReputation(merchants), Is.EqualTo(3), "Capped.");

            Assert.That(results.Count, Is.EqualTo(2));
            Assert.That(results[0].PropagatedResults, Is.Null.Or.Empty, "Propagation is off by default (SH-D14).");
            StringAssert.Contains("Traded with", results[0].Reason);
            IReadOnlyList<ReputationTransactionRecord> history = factions.GetRecentHistory(merchants);
            Assert.That(history[history.Count - 1].source, Is.EqualTo(ReputationChangeSource.Interaction));

            // The counter is saved with the vendor, and a new window lifts the cap.
            List<InventoryVendorExtensionSaveData> saved = vendor.CaptureExtensions();
            (InventoryVendor loadedVendor, InventoryQuestForgeVendorReputation loaded) = Vendor();
            loaded.EditorConfigure(null, merchants);
            loaded.EditorSetTradeReputation(true, points: 1, spend: 100, cap: 3, windowSeconds: 3600f, currency: gold);
            loadedVendor.SetRestockClock(clock);
            loadedVendor.RestoreExtensions(saved);
            loaded.HandleTransaction(Trade(InventoryVendorTransactionKind.Purchase, 100));
            Assert.That(factions.GetReputation(merchants), Is.EqualTo(3), "Still capped after a load.");
            clock.Now = 10 + 3600;
            loaded.HandleTransaction(Trade(InventoryVendorTransactionKind.Purchase, 100));
            Assert.That(factions.GetReputation(merchants), Is.EqualTo(4), "A new window lifts the cap: 100 Gold is one more point.");
        }

        [Test]
        public void WithoutQuestForgeManagers_TheVendorTradesAtNeutral_AndAManagerArrivingLaterIsPickedUp()
        {
            (InventoryVendor vendor, InventoryQuestForgeVendorReputation reputation) = Vendor();
            reputation.EditorConfigure(null, merchants);
            int redraws = 0;
            vendor.PricesChanged += () => redraws++;

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no QuestForge FactionManager"));
            Assert.That(vendor.QuoteBuy(0, "gold").IsAdjusted, Is.False);
            Assert.That(vendor.CanTrade(out _), Is.True);
            Assert.That(vendor.TryGetStanding(out _), Is.False);

            CreateFactionManager(merchants);
            Assert.That(redraws, Is.GreaterThanOrEqualTo(1), "The manager's arrival redraws open shops.");
            int before = redraws;
            factions.SetReputation(merchants, 300);
            Assert.That(redraws, Is.GreaterThan(before), "A reputation change redraws open shops.");
            Assert.That(vendor.QuoteBuy(0, "gold").UnitPrice, Is.EqualTo(135));
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────────────────────────────────

        private InventoryVendorTransaction Trade(InventoryVendorTransactionKind kind, long amount) =>
            new InventoryVendorTransaction(null, kind, sword, 1, new[] { new KeyValuePair<string, long>("gold", amount) });

        private (InventoryVendor, InventoryQuestForgeVendorReputation) Vendor()
        {
            InventoryVendorDefinition definition = Make<InventoryVendorDefinition>();
            definition.EditorSetData("test.vendor", "Supply Trader", new[]
            {
                new InventoryVendorEntryDefinition(sword, -1, InventoryCurrencyRequirementMode.Any, new[] { new InventoryCurrencyPrice(gold, 150) }),
                new InventoryVendorEntryDefinition(blade, -1, InventoryCurrencyRequirementMode.Any, new[] { new InventoryCurrencyPrice(gold, 900) })
            });
            var go = new GameObject("Test Vendor");
            created.Add(go);
            InventoryVendor vendor = go.AddComponent<InventoryVendor>();
            vendor.EditorConfigure(definition, new[] { gold }, gold, null, null, null);
            InventoryQuestForgeVendorReputation reputation = go.AddComponent<InventoryQuestForgeVendorReputation>();
            Call(reputation, "Awake");
            Call(reputation, "OnEnable");
            return (vendor, reputation);
        }

        private void CreateFactionManager(params Faction[] assets)
        {
            var go = new GameObject("Test FactionManager");
            created.Add(go);
            factions = go.AddComponent<FactionManager>();
            factions.allFactions = new List<Faction>(assets);
            Call(factions, "Awake");
        }

        private void CreateRelationshipManager(params CharacterRelationshipProfile[] profiles)
        {
            var go = new GameObject("Test CharacterRelationshipManager");
            created.Add(go);
            relationships = go.AddComponent<CharacterRelationshipManager>();
            relationships.allProfiles = new List<CharacterRelationshipProfile>(profiles);
            Call(relationships, "Awake");
        }

        private static void ClearManagers()
        {
            // Edit-mode tests don't run OnDestroy, so the singletons are cleared here.
            typeof(FactionManager).GetProperty("Instance")?.GetSetMethod(true)?.Invoke(null, new object[] { null });
            typeof(CharacterRelationshipManager).GetProperty("Instance")?.GetSetMethod(true)?.Invoke(null, new object[] { null });
        }

        private static void Call(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(target, null);

        private Faction FactionAsset(string id, string displayName)
        {
            Faction faction = Make<Faction>();
            faction.FactionID = id;
            faction.DisplayName = displayName;
            faction.MinReputation = -1000;
            faction.MaxReputation = 1000;
            faction.StartingReputation = 0;
            faction.Tiers = Tiers(-1000, -250, 0, 250, 750);
            return faction;
        }

        private static List<ReputationTier> Tiers(int hostile, int unfriendly, int neutral, int friendly, int allied) => new List<ReputationTier>
        {
            new ReputationTier { TierID = "hostile", Name = "Hostile", Disposition = FactionDisposition.Hostile, Threshold = hostile, Color = Color.red },
            new ReputationTier { TierID = "unfriendly", Name = "Unfriendly", Disposition = FactionDisposition.Unfriendly, Threshold = unfriendly },
            new ReputationTier { TierID = "neutral", Name = "Neutral", Disposition = FactionDisposition.Neutral, Threshold = neutral },
            new ReputationTier { TierID = "friendly", Name = "Friendly", Disposition = FactionDisposition.Friendly, Threshold = friendly, Color = Color.green },
            new ReputationTier { TierID = "allied", Name = "Allied", Disposition = FactionDisposition.Allied, Threshold = allied }
        };

        private InventoryItemDefinition Item(string id, int sell)
        {
            InventoryItemDefinition item = Make<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, InventoryItemCategory.Weapon, InventoryItemRarity.Common, true, 10, 1f, false, true, string.Empty,
                itemSellPriceGold: sell, itemSellCurrency: gold);
            return item;
        }

        private T Make<T>() where T : ScriptableObject
        {
            T value = ScriptableObject.CreateInstance<T>();
            created.Add(value);
            return value;
        }
    }
}
#endif
