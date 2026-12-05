using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Tooltips (plan TOOLTIPS_PLAN.md, rows TT01–TT17): behaviour, truthful content, theme switches and the prefab.</summary>
    public sealed class InventoryTooltipTests
    {
        private readonly List<Object> created = new List<Object>();
        private InventoryUITheme theme;

        [SetUp]
        public void SetUp()
        {
            theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            InventoryTooltipProviders.ResetAll();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
            InventoryTooltipProviders.ResetAll();
            InventoryContentIndex.Clear();
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }

        private InventoryTooltipRequest Request(bool extended = false) => new InventoryTooltipRequest(theme, extended);

        private InventoryItemDefinition Sword(int durability = 100, float attack = 10f, string id = "tooltip.test.sword")
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, "Test Sword", "A plain blade.", null, InventoryItemCategory.Weapon, InventoryItemRarity.Rare,
                false, 1, 3.5f, false, true, string.Empty, itemSellPriceGold: 45, itemMaxDurability: durability);
            item.BaseStats.stats.Add(new InventoryStatBonus("Attack", attack));
            return item;
        }

        private InventoryStatusEffectDefinition Preset(InventoryStatusEffectPreset preset)
        {
            var effect = Track(ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>());
            InventoryStatusEffectPresets.Apply(effect, preset);
            return effect;
        }

        private InventoryStatusReceiver Receiver()
        {
            var go = Track(new GameObject("Tooltip Status Target"));
            var receiver = go.AddComponent<InventoryStatusReceiver>();
            receiver.Configure(true, null);
            return receiver;
        }

        // ─── TT02 behaviour ─────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Placement_IsBelowRightOfTheMouse_FlipsAtEdges_AndNeverCoversTheTarget()
        {
            var bounds = new Rect(-960f, -540f, 1920f, 1080f);
            var size = new Vector2(400f, 300f);
            var none = new Rect(0f, 0f, 0f, 0f);

            Vector2 middle = InventoryTooltipPresenter.Solve(Vector2.zero, size, bounds, none);
            Assert.That(middle.x, Is.GreaterThan(0f), "Right of the mouse.");
            Assert.That(middle.y, Is.LessThan(0f), "Below the mouse (the tooltip hangs from its top edge).");

            Vector2 right = InventoryTooltipPresenter.Solve(new Vector2(900f, 0f), size, bounds, none);
            Assert.That(right.x + size.x, Is.LessThanOrEqualTo(bounds.xMax), "Flips left at the right edge.");
            Vector2 bottom = InventoryTooltipPresenter.Solve(new Vector2(0f, -500f), size, bounds, none);
            Assert.That(bottom.y - size.y, Is.GreaterThanOrEqualTo(bounds.yMin), "Flips up at the bottom edge.");
            Vector2 corner = InventoryTooltipPresenter.Solve(new Vector2(950f, -530f), size, bounds, none);
            Assert.That(corner.x >= bounds.xMin && corner.x + size.x <= bounds.xMax && corner.y <= bounds.yMax && corner.y - size.y >= bounds.yMin,
                "Always inside the screen.");

            // A wide target under the mouse (a list row): the tooltip moves off it.
            foreach (Vector2 mouse in new[] { new Vector2(-300f, 0f), new Vector2(200f, 400f), new Vector2(0f, -480f) })
            {
                var target = new Rect(mouse.x - 400f, mouse.y - 30f, 800f, 60f);
                Vector2 at = InventoryTooltipPresenter.Solve(mouse, size, bounds, target);
                var tip = new Rect(at.x, at.y - size.y, size.x, size.y);
                Assert.That(tip.Overlaps(target), Is.False, $"Covers the target with the mouse at {mouse}.");
            }
        }

        [Test]
        public void Content_MoreLinesShowOnlyWithMoreDetail_AndSeparatorsNeverDangle()
        {
            var content = new InventoryTooltipContent();
            content.Header(null, "Title", null);
            content.Separator();
            content.Row("A", "1");
            content.Separator();
            content.Separator();
            content.Row("B", "2", InventoryTooltipTone.Normal, true);
            content.Separator(true);
            var lines = new List<InventoryTooltipContent.Line>();

            content.Visible(false, lines);
            Assert.That(lines.Select(line => line.Type), Is.EqualTo(new[] { InventoryTooltipContent.LineType.Row }));
            Assert.That(content.HasMore, Is.True);
            content.Visible(true, lines);
            Assert.That(lines.Select(line => line.Label ?? "-"), Is.EqualTo(new[] { "A", "-", "B" }));
        }

        // ─── TT05, TT17 theme switches and replaceable sources ──────────────────────────────────────────────────

        [Test]
        public void ThemeSwitches_TurnKindsOffOneByOne_AndTheMasterSwitchTurnsAllOff()
        {
            InventoryUITheme copy = Track(Object.Instantiate(theme));
            foreach (InventoryTooltipKind kind in System.Enum.GetValues(typeof(InventoryTooltipKind)))
                Assert.That(copy.ShowsTooltip(kind), Is.True, $"{kind} is on by default.");

            copy.SetTooltipSwitch(InventoryTooltipSwitch.Prices, false);
            Assert.That(copy.ShowsTooltip(InventoryTooltipKind.Price), Is.False);
            Assert.That(copy.ShowsTooltip(InventoryTooltipKind.Item), Is.True, "Other kinds stay on.");
            copy.SetTooltipSwitch(InventoryTooltipSwitch.Items, false);
            Assert.That(copy.ShowsTooltip(InventoryTooltipKind.Stat) || copy.ShowsTooltip(InventoryTooltipKind.Socket) ||
                        copy.ShowsTooltip(InventoryTooltipKind.Enchantment), Is.False, "Items covers stats, sockets and enchantments.");
            Assert.That(copy.ShowsTooltip(InventoryTooltipKind.Custom), Is.True, "Customer tooltips follow only the master switch.");

            copy.SetShowTooltips(false);
            Assert.That(System.Enum.GetValues(typeof(InventoryTooltipKind)).Cast<InventoryTooltipKind>().Any(copy.ShowsTooltip), Is.False);
            Assert.That(theme.TooltipDelay, Is.EqualTo(0.35f).Within(0.001f));
            Assert.That(theme.TooltipSwapWindow, Is.EqualTo(0.3f).Within(0.001f));
        }

        [Test]
        public void Providers_CanBeReplacedPerKind_AndReset()
        {
            var content = new InventoryTooltipContent();
            var simple = new InventoryTooltipSimple("Built in");
            Assert.That(InventoryTooltipProviders.Build(InventoryTooltipKind.Simple, simple, content, Request()), Is.True);
            Assert.That(content.Lines[0].Label, Is.EqualTo("Built in"));

            InventoryTooltipProviders.Replace(InventoryTooltipKind.Simple, (object subject, InventoryTooltipContent into, in InventoryTooltipRequest request) =>
            {
                into.Header(null, "Mine", null);
                return true;
            });
            content.Clear();
            Assert.That(InventoryTooltipProviders.Build(InventoryTooltipKind.Simple, simple, content, Request()), Is.True);
            Assert.That(content.Title, Is.EqualTo("Mine"));
            Assert.That(InventoryTooltipProviders.IsReplaced(InventoryTooltipKind.Simple), Is.True);
            Assert.That(InventoryTooltipProviders.IsReplaced(InventoryTooltipKind.Item), Is.False, "Only that kind changes.");

            InventoryTooltipProviders.Reset(InventoryTooltipKind.Simple);
            content.Clear();
            InventoryTooltipProviders.Build(InventoryTooltipKind.Simple, simple, content, Request());
            Assert.That(content.Title, Is.Null);

            // A source that throws never breaks the UI.
            InventoryTooltipProviders.Replace(InventoryTooltipKind.Simple, (object subject, InventoryTooltipContent into, in InventoryTooltipRequest request) =>
                throw new System.InvalidOperationException("tooltip bug"));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("tooltip bug"));
            Assert.That(InventoryTooltipProviders.Build(InventoryTooltipKind.Simple, simple, new InventoryTooltipContent(), Request()), Is.False);
        }

        // ─── TT06–TT07 items and stats tell the truth ───────────────────────────────────────────────────────────

        [Test]
        public void ItemTooltip_ShowsOnlyLinesWithData_AndItsNote()
        {
            InventoryItemDefinition sword = Sword(durability: 100);
            sword.SetTooltipNote("Keep this for the Smith.");
            var slot = new InventorySlotState(sword, 1, 62);
            var content = new InventoryTooltipContent();
            Assert.That(InventoryTooltipBuilders.Item(slot, content, Request()), Is.True);
            Assert.That(content.Title, Is.EqualTo("Test Sword"));
            Assert.That(content.Subtitle, Does.Contain("Rare"));
            Assert.That(content.Lines.Any(line => line.Label == "Durability" && line.Value == "62 / 100"), Is.True);
            Assert.That(content.Lines.Any(line => line.Type == InventoryTooltipContent.LineType.Meter && Mathf.Approximately(line.Fill, 0.62f)), Is.True);
            Assert.That(content.Lines.Any(line => line.Label == "Sockets" || line.Label == "Enchantment"), Is.False, "No sockets or enchantment: no lines.");
            Assert.That(content.Lines.Any(line => line.Label == "Sells for" && line.Value == "45"), Is.True);
            Assert.That(content.Lines.Any(line => line.More && line.Label == "A plain blade."), Is.True, "The description is under More detail.");
            Assert.That(content.Note, Is.EqualTo("Keep this for the Smith."));

            InventoryItemDefinition plain = Sword(durability: 0);
            content.Clear();
            InventoryTooltipBuilders.Item(new InventorySlotState(plain, 1), content, Request());
            Assert.That(content.Lines.Any(line => line.Label == "Durability"), Is.False, "No durability: no line.");
            Assert.That(InventoryTooltipBuilders.Item(new InventorySlotState(), new InventoryTooltipContent(), Request()), Is.False, "An empty slot shows nothing.");
        }

        [Test]
        public void StatTooltip_PartsAddUpToTheSameTotalAsTheStatService()
        {
            InventoryItemDefinition sword = Sword(attack: 12f);
            var slot = new InventorySlotState(sword, 1, 100);
            var content = new InventoryTooltipContent();
            Assert.That(InventoryTooltipBuilders.Stat(new InventoryTooltipStat { Slot = slot, StatKey = "Attack" }, content, Request()), Is.True);
            float expected = new InventoryInstanceStatService().Compute(slot).GetStat("Attack");
            InventoryTooltipContent.Line total = content.Lines.Last(line => line.Type == InventoryTooltipContent.LineType.Row);
            Assert.That(total.Label, Is.EqualTo("Total"));
            Assert.That(float.Parse(total.Value), Is.EqualTo(expected).Within(0.01f));
            Assert.That(content.Lines.Any(line => line.Label == "Base" && line.Value == "12"), Is.True);
        }

        // ─── TT10 status effects ────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void StatusTooltip_ScalesWithStacks_ShowsTimeLeft_AndIsLive()
        {
            InventoryStatusReceiver receiver = Receiver();
            InventoryStatusEffectDefinition poisoned = Preset(InventoryStatusEffectPreset.Poisoned);
            InventoryStatusEffects.Apply(receiver.gameObject, new InventoryStatusEffectApplication(poisoned, 1f, 0f, 3), "zone:Poison Cloud Trap");
            InventoryActiveStatusEffect active = receiver.ActiveEffects[0];
            Assert.That(active.Stacks, Is.EqualTo(3));

            var content = new InventoryTooltipContent();
            Assert.That(InventoryTooltipBuilders.StatusEffect(active, content, Request(true)), Is.True);
            Assert.That(content.Title, Is.EqualTo("Poisoned"));
            Assert.That(content.Subtitle, Does.StartWith("Debuff"));
            Assert.That(content.Live, Is.True, "The timer refreshes while it shows.");
            Assert.That(content.Lines.Any(line => line.Type == InventoryTooltipContent.LineType.Text && line.Label.StartsWith("9 ")), Is.True,
                "3 stacks of 3 damage a second read as 9.");
            Assert.That(content.Lines.Any(line => line.Label == "Stacks" && line.Value.StartsWith("3 / 3")), Is.True);
            Assert.That(content.Lines.Any(line => line.Label == "Time left"), Is.True);
            Assert.That(content.Lines.Any(line => line.More && line.Label == "Per stack" && line.Value.StartsWith("3 ")), Is.True);
            Assert.That(content.Lines.Any(line => line.More && line.Label == "From" && line.Value == "Poison Cloud Trap"), Is.True);
        }

        [Test]
        public void ResistanceSources_CombineToTheReceiversResistance()
        {
            InventoryStatusReceiver receiver = Receiver();
            InventoryStatusEffectDefinition chilled = Preset(InventoryStatusEffectPreset.Chilled);
            var own = (List<InventoryStatusResistance>)typeof(InventoryStatusReceiver)
                .GetField("resistances", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(receiver);
            own.Add(new InventoryStatusResistance(chilled, 50f));
            own.Add(new InventoryStatusResistance(chilled, 20f));

            var sources = new List<(string Label, float Percent)>();
            Assert.That(receiver.ResistanceSources(chilled, sources), Is.EqualTo(1));
            float remaining = sources.Aggregate(1f, (value, source) => value * (1f - source.Percent / 100f));
            Assert.That(1f - remaining, Is.EqualTo(receiver.Resistance(chilled)).Within(0.0001f));
            Assert.That(receiver.Resistance(chilled), Is.EqualTo(0.6f).Within(0.0001f));
        }

        [Test]
        public void CuresIndex_FindsItemsThatRemoveTheEffectByNameOrTag()
        {
            InventoryStatusEffectDefinition poisoned = Preset(InventoryStatusEffectPreset.Poisoned);
            InventoryStatusEffectDefinition chilled = Preset(InventoryStatusEffectPreset.Chilled);
            InventoryItemDefinition antidote = Sword(id: "tooltip.test.antidote");
            var remove = Track(ScriptableObject.CreateInstance<InventoryRemoveStatusEffectAction>());
            remove.SetTargets(new InventoryStatusEffectDefinition[0], new[] { "Poison" });
            antidote.EditorSetActions(InventoryItemActionPhase.Use, new InventoryItemAction[] { remove });
            InventoryItemCatalog catalog = Track(ScriptableObject.CreateInstance<InventoryItemCatalog>());
            catalog.EditorSetItems(new[] { antidote, Sword(id: "tooltip.test.other") });

            var cures = new List<InventoryItemDefinition>();
            Assert.That(InventoryContentIndex.CuresFor(catalog, poisoned, cures), Is.EqualTo(1));
            Assert.That(cures[0], Is.SameAs(antidote));
            cures.Clear();
            Assert.That(InventoryContentIndex.CuresFor(catalog, chilled, cures), Is.EqualTo(0));
        }

        // ─── TT14 prices ────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void PriceTooltip_TotalEqualsTheQuote_AndOnlyShowsWhenAdjusted()
        {
            InventoryItemDefinition item = Sword();
            var quote = new InventoryPriceQuote(InventoryPriceDirection.Buy, "gold", 120);
            var price = new InventoryTooltipPrice { Item = item, Quote = quote, Balance = 340 };
            Assert.That(InventoryTooltipBuilders.Price(price, new InventoryTooltipContent(), Request()), Is.False, "A plain price needs no explanation.");

            quote.AddPercent("Silver Tongue", -15f, "status");
            var content = new InventoryTooltipContent();
            Assert.That(InventoryTooltipBuilders.Price(price, content, Request()), Is.True);
            Assert.That(content.Lines.Any(line => line.Label == "Silver Tongue" && line.Tone == InventoryTooltipTone.Gain), Is.True, "A discount is good news.");
            InventoryTooltipContent.Line pay = content.Lines.First(line => line.Label == "You pay");
            Assert.That(pay.Value, Does.StartWith(quote.UnitPrice.ToString("N0")));
            Assert.That(quote.UnitPrice, Is.EqualTo(102));
            Assert.That(content.Lines.Any(line => line.Label == "Balance" && line.Value.EndsWith((340 - 102).ToString("N0"))), Is.True);
        }

        // ─── TT15 disabled actions ──────────────────────────────────────────────────────────────────────────────

        [Test]
        public void ActionTooltip_ListsEachRequirement_AndShowsNothingWhenAvailable()
        {
            InventoryItemDefinition kit = Sword();
            var action = new InventoryTooltipAction { Title = "Can't repair" };
            InventoryTooltipBuilders.FillChecklist(action, new[] { new InventoryIngredientStatus(kit, 1, 1) }, null,
                InventoryStationBlockReason.WrongStation, "Use a Smithy station.");
            var content = new InventoryTooltipContent();
            Assert.That(InventoryTooltipBuilders.Action(action, content, Request()), Is.True);
            Assert.That(content.Lines.Count(line => line.Type == InventoryTooltipContent.LineType.Check), Is.EqualTo(2));
            Assert.That(content.Lines.Any(line => line.Met && line.Label.StartsWith("Test Sword")), Is.True);
            Assert.That(content.Lines.Any(line => !line.Met && line.Label == "Use a Smithy station."), Is.True);

            var free = new InventoryTooltipAction { Title = "Repair" };
            InventoryTooltipBuilders.FillChecklist(free, new[] { new InventoryIngredientStatus(kit, 1, 1) }, null, InventoryStationBlockReason.None, null);
            Assert.That(InventoryTooltipBuilders.Action(free, new InventoryTooltipContent(), Request()), Is.False);
            var single = new InventoryTooltipAction { Reason = "Both hands are empty." };
            content.Clear();
            Assert.That(InventoryTooltipBuilders.Action(single, content, Request()), Is.True);
            Assert.That(content.Lines.Single().Label, Is.EqualTo("Both hands are empty."));
        }

        // ─── TT11 customer component ────────────────────────────────────────────────────────────────────────────

        [Test]
        public void CustomerTooltip_UsesItsTextOrASourceNextToIt_AndCanBeHovered()
        {
            GameObject go = Track(new GameObject("Button", typeof(RectTransform)));
            var tooltip = go.AddComponent<InventoryTooltip>();
            tooltip.Set("Forge", "Upgrades weapons.");
            Assert.That(go.GetComponent<Graphic>(), Is.Not.Null, "It makes sure the mouse can rest on it.");
            Assert.That(go.GetComponent<Graphic>().raycastTarget, Is.True);
            var content = new InventoryTooltipContent();
            Assert.That(tooltip.Fill(content, Request()), Is.True);
            Assert.That(content.Title, Is.EqualTo("Forge"));
            Assert.That(content.Lines[0].Label, Is.EqualTo("Upgrades weapons."));
            tooltip.Set(string.Empty, string.Empty);
            Assert.That(tooltip.Fill(new InventoryTooltipContent(), Request()), Is.False, "Nothing typed: nothing shown.");
        }

        // ─── TT04 the prefab ────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void ProductionPrefab_HasATooltipLayerAboveToasts_ThatTakesNoClicks()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3ProductionUIv2Setup.V2Path);
            InventoryTooltipPresenter presenter = prefab.GetComponentInChildren<InventoryTooltipPresenter>(true);
            Assert.That(presenter, Is.Not.Null, "The canvas has a tooltip presenter.");
            Assert.That(presenter.Layer, Is.Not.Null);
            Assert.That(presenter.Layer.name, Is.EqualTo(InventoryTooltipPresenter.LayerName));
            Canvas layer = presenter.Layer.GetComponent<Canvas>();
            Assert.That(layer.overrideSorting, Is.True);
            Assert.That(layer.sortingOrder, Is.GreaterThan(InventoryV3ProductionUIv2Setup.LayerOrder.Max()), "Above every other layer.");
            Assert.That(presenter.Layer.GetComponent<GraphicRaycaster>(), Is.Null, "It never takes clicks.");
            Assert.That(presenter.Layer.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(InventoryDragGhost.SortingOrder, Is.GreaterThan(InventoryV3ProductionUIv2Setup.LayerOrder.Max()).And.LessThan(layer.sortingOrder),
                "The drag ghost draws over screens and under tooltips.");

            // Running the additive pass again adds nothing.
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3ProductionUIv2Setup.V2Path);
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                Assert.That(InventoryV3ProductionUIv2Setup.AddTooltips(canvas.gameObject, null), Is.EqualTo(0));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void MoreDetail_IsAKeyboardCommandOnLeftAlt_ThatCanBeRebound()
        {
            var go = Track(new GameObject("Router"));
            var router = go.AddComponent<InventoryInputRouter>();
            router.EnsureInitialized();
            Assert.That(router.GetBindingPath(InventoryInputCommand.MoreDetail, InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Keyboard>/leftAlt"));
            InventoryInputBindingEntry entry = InventoryInputBindingCatalog.Find("MoreDetail");
            Assert.That(entry, Is.Not.Null, "It is on the Controls screen.");
            Assert.That(entry.IsLockedOn(InventoryInputDeviceMode.KeyboardMouse), Is.False, "It can be rebound.");
            Assert.That(InventoryInputBindingCatalog.FindConflict(router, "MoreDetail", InventoryInputDeviceMode.KeyboardMouse, "<Keyboard>/leftAlt"), Is.Null,
                "Left Alt is free in menus (Shift is Quick transfer).");
        }
    }
}
