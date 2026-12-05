using System;
using UnityEngine;
using K = MalbersAnimations.InventorySystem.V3.InventoryStatusModifierKind;
using R = MalbersAnimations.InventorySystem.V3.InventoryStatusReapplyRule;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>The ready-made effects a new Status Effect can start from. Append only: values are stored in assets.</summary>
    public enum InventoryStatusEffectPreset
    {
        Chilled, Frozen, Burning, Poisoned, Bleeding, Weakened, Vulnerable, Haste, Regeneration, WellFed, Stunned,
        // Appended: more effects.
        Slowed, Enraged, Fortified, Exhausted, Shocked, Frenzy, Petrified,
        Blinded, Drunk, Hallucinating, Deafened,
        Butterfingers, Silenced, Cursed, Corroded, Overburdened, Lucky, SilverTongue, Scholar,
        Dizzy,
        // Appended (Addendum C): offence.
        Festering, Doomed, Exposed, Hamstrung, Frail, Plague, Soaked, Electrocuted, Nauseous,
        // Defence.
        Barrier, Ward, IronSkin, Reborn, Vigour, Unstoppable, Purified, Fireproof, Blessed,
        Bloodlust, BattleTrance, LastStand, Desperation, Evasive, IronWill, Riposte, Vampirism
    }

    /// <summary>
    /// Complete, tested starting points for status effects: values, colour, damage type, and tags. The editor's Create
    /// menu and the effect inspector use them; the icon and visuals are assigned by the editor from the shipped art.
    /// </summary>
    public static class InventoryStatusEffectPresets
    {
        public const string IdPrefix = "malbers.v3.status.";

        public static string Id(InventoryStatusEffectPreset preset) => IdPrefix + FileName(preset).ToLowerInvariant();

        /// <summary>"Chilled", "WellFed": the name of the preset's icon (Status_…) and asset.</summary>
        public static string FileName(InventoryStatusEffectPreset preset) => preset.ToString();

        public static string DisplayName(InventoryStatusEffectPreset preset)
        {
            switch (preset)
            {
                case InventoryStatusEffectPreset.WellFed: return "Well Fed";
                case InventoryStatusEffectPreset.SilverTongue: return "Silver Tongue";
                case InventoryStatusEffectPreset.IronSkin: return "Iron Skin";
                case InventoryStatusEffectPreset.BattleTrance: return "Battle Trance";
                case InventoryStatusEffectPreset.LastStand: return "Last Stand";
                case InventoryStatusEffectPreset.IronWill: return "Iron Will";
                default: return preset.ToString();
            }
        }

        /// <summary>Fills <paramref name="effect"/> with the preset's values. Keeps the effect's own icon and visuals.</summary>
        public static void Apply(InventoryStatusEffectDefinition effect, InventoryStatusEffectPreset preset, string id = null)
        {
            if (effect == null) return;
            string name = DisplayName(preset);
            string effectId = string.IsNullOrWhiteSpace(id) ? Id(preset) : id;
            effect.SetExtras();
            var debuff = InventoryStatusEffectCategory.Debuff;
            var buff = InventoryStatusEffectCategory.Buff;
            switch (preset)
            {
                case InventoryStatusEffectPreset.Chilled:
                    effect.SetData(effectId, name, "Cold slows the body: movement and attacks are slower.", debuff, 2.5f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MoveSpeed, -40f) }, "Ice", new[] { "Cold" }, new Color(0.58f, 0.86f, 1f));
                    break;
                case InventoryStatusEffectPreset.Frozen:
                    effect.SetData(effectId, name, "Frozen in place for a moment.", debuff, 1.5f, R.Ignore, 1,
                        new[] { new InventoryStatusModifier(K.Root, 0f) }, "Ice", new[] { "Cold", "Control" }, new Color(0.78f, 0.95f, 1f));
                    break;
                case InventoryStatusEffectPreset.Burning:
                    effect.SetData(effectId, name, "On fire: takes fire damage every second.", debuff, 4f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageOverTime, 5f) }, "Fire", new[] { "Fire" }, new Color(1f, 0.55f, 0.2f));
                    break;
                case InventoryStatusEffectPreset.Poisoned:
                    effect.SetData(effectId, name, "Poison in the blood: takes damage every second. Stacks.", debuff, 6f, R.Stack, 3,
                        new[] { new InventoryStatusModifier(K.DamageOverTime, 3f) }, "Poison", new[] { "Poison" }, new Color(0.55f, 0.86f, 0.3f));
                    break;
                case InventoryStatusEffectPreset.Bleeding:
                    effect.SetData(effectId, name, "An open wound: takes damage every second. Stacks.", debuff, 5f, R.Stack, 5,
                        new[] { new InventoryStatusModifier(K.DamageOverTime, 2f) }, string.Empty, new[] { "Bleed" }, new Color(0.86f, 0.18f, 0.22f));
                    break;
                case InventoryStatusEffectPreset.Weakened:
                    effect.SetData(effectId, name, "Deals less damage.", debuff, 8f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageDealt, -25f) }, string.Empty, new[] { "Curse" }, new Color(0.72f, 0.52f, 0.92f));
                    break;
                case InventoryStatusEffectPreset.Vulnerable:
                    effect.SetData(effectId, name, "Takes more damage.", debuff, 6f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageTaken, 25f) }, string.Empty, new[] { "Curse" }, new Color(0.96f, 0.74f, 0.3f));
                    break;
                case InventoryStatusEffectPreset.Stunned:
                    effect.SetData(effectId, name, "Struck by lightning: cannot move or act for a moment.", debuff, 1.2f, R.Ignore, 1,
                        new[] { new InventoryStatusModifier(K.Stun, 0f) }, "Electric", new[] { "Shock", "Control" }, new Color(1f, 0.92f, 0.35f));
                    break;
                case InventoryStatusEffectPreset.Haste:
                    effect.SetData(effectId, name, "Moves and acts faster.", buff, 10f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MoveSpeed, 25f) }, string.Empty, new[] { "Speed" }, new Color(0.42f, 0.9f, 0.96f));
                    break;
                case InventoryStatusEffectPreset.Regeneration:
                    effect.SetData(effectId, name, "Heals a little every second.", buff, 8f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.HealOverTime, 4f) }, string.Empty, new[] { "Healing" }, new Color(0.46f, 0.9f, 0.52f));
                    break;
                case InventoryStatusEffectPreset.WellFed:
                    effect.SetData(effectId, name, "A good meal: stamina recovers faster.", buff, 300f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.StatRegeneration, 20f, "Stamina") }, string.Empty, new[] { "Food" }, new Color(0.96f, 0.8f, 0.46f));
                    break;

                // ─── More effects: combat ───
                case InventoryStatusEffectPreset.Slowed:
                    effect.SetData(effectId, name, "Weighed down: moves more slowly. Frost resistance does not help.", debuff, 4f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MoveSpeed, -25f) }, string.Empty, new[] { "Slow", "Control" }, new Color(0.7f, 0.72f, 0.82f));
                    break;
                case InventoryStatusEffectPreset.Enraged:
                    effect.SetData(effectId, name, "Furious: hits harder, but takes more damage too.", buff, 8f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageDealt, 30f), new InventoryStatusModifier(K.DamageTaken, 20f) },
                        string.Empty, new[] { "Rage" }, new Color(0.95f, 0.32f, 0.26f));
                    break;
                case InventoryStatusEffectPreset.Fortified:
                    effect.SetData(effectId, name, "Braced: takes less damage.", buff, 10f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageTaken, -30f) }, string.Empty, new[] { "Protection" }, new Color(0.72f, 0.8f, 0.9f));
                    break;
                case InventoryStatusEffectPreset.Exhausted:
                    effect.SetData(effectId, name, "Worn out: stamina recovers slowly.", debuff, 10f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.StatRegeneration, -50f, "Stamina") }, string.Empty, new[] { "Fatigue" }, new Color(0.7f, 0.62f, 0.54f));
                    break;
                case InventoryStatusEffectPreset.Shocked:
                    effect.SetData(effectId, name, "Crackling with electricity: takes electric damage every second. Stacks.", debuff, 3f, R.Stack, 3,
                        new[] { new InventoryStatusModifier(K.DamageOverTime, 2f) }, "Electric", new[] { "Shock" }, new Color(1f, 0.9f, 0.4f));
                    break;
                case InventoryStatusEffectPreset.Frenzy:
                    effect.SetData(effectId, name, "In a frenzy: moves faster and hits harder.", buff, 8f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MoveSpeed, 20f), new InventoryStatusModifier(K.DamageDealt, 15f) },
                        string.Empty, new[] { "Rage", "Speed" }, new Color(1f, 0.52f, 0.3f));
                    break;
                case InventoryStatusEffectPreset.Petrified:
                    effect.SetData(effectId, name, "Turned to stone for a moment: cannot move, but takes less damage.", debuff, 3f, R.Ignore, 1,
                        new[] { new InventoryStatusModifier(K.Root, 0f), new InventoryStatusModifier(K.DamageTaken, -50f) },
                        string.Empty, new[] { "Stone", "Control" }, new Color(0.68f, 0.66f, 0.62f));
                    break;

                // ─── Screen and feel (player only) ───
                case InventoryStatusEffectPreset.Blinded:
                    effect.SetData(effectId, name, "Blinded: the view darkens from the edges.", debuff, 4f, R.Refresh, 1,
                        new[] { InventoryStatusModifier.Screen(InventoryStatusScreenStyle.Vignette, 85f) }, string.Empty, new[] { "Blind" },
                        new Color(0.62f, 0.62f, 0.7f));
                    break;
                case InventoryStatusEffectPreset.Drunk:
                    effect.SetData(effectId, name, "One too many: the view sways and walking straight is hard.", debuff, 12f, R.Refresh, 1,
                        new[] { InventoryStatusModifier.Screen(InventoryStatusScreenStyle.Sway, 70f), InventoryStatusModifier.Input(InventoryStatusInputMode.Drift, 55f) },
                        string.Empty, new[] { "Drink" }, new Color(0.88f, 0.64f, 0.32f));
                    break;
                case InventoryStatusEffectPreset.Hallucinating:
                    effect.SetData(effectId, name, "Seeing things: colours shift across the view.", debuff, 10f, R.Refresh, 1,
                        new[] { InventoryStatusModifier.Screen(InventoryStatusScreenStyle.Tint, 50f) }, string.Empty, new[] { "Mind" },
                        new Color(0.8f, 0.48f, 0.96f));
                    break;
                case InventoryStatusEffectPreset.Deafened:
                    effect.SetData(effectId, name, "Ears ringing: sounds are muffled and quiet.", debuff, 6f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MuffleAudio, 80f) }, string.Empty, new[] { "Sound" }, new Color(0.62f, 0.68f, 0.78f));
                    break;

                // ─── Inventory effects (player only) ───
                case InventoryStatusEffectPreset.Butterfingers:
                    effect.SetData(effectId, name, "Clumsy: a hit can knock the weapon out of your hands.", debuff, 20f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.LoseGrip, 15f) }, string.Empty, new[] { "Clumsy" }, new Color(0.96f, 0.82f, 0.52f));
                    break;
                case InventoryStatusEffectPreset.Silenced:
                    effect.SetData(effectId, name, "Silenced: items cannot be used.", debuff, 5f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.BlockItemUse, 0f) }, string.Empty, new[] { "Silence" }, new Color(0.56f, 0.62f, 0.88f));
                    break;
                case InventoryStatusEffectPreset.Cursed:
                    effect.SetData(effectId, name, "Cursed: the cursed item can't be taken off until the curse ends or is lifted.", debuff, 30f, R.KeepLonger, 1,
                        new[] { new InventoryStatusModifier(K.LockEquipped, 0f) }, string.Empty, new[] { "Curse" }, new Color(0.66f, 0.34f, 0.84f));
                    break;
                case InventoryStatusEffectPreset.Corroded:
                    effect.SetData(effectId, name, "Corroded: equipped gear wears down over time.", debuff, 10f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DurabilityDrain, 0.5f) }, string.Empty, new[] { "Acid" }, new Color(0.62f, 0.84f, 0.32f));
                    break;
                case InventoryStatusEffectPreset.Overburdened:
                    effect.SetData(effectId, name, "Overburdened: you can carry less before you slow down.", debuff, 20f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.CarryWeight, -30f) }, string.Empty, new[] { "Weight" }, new Color(0.74f, 0.62f, 0.48f));
                    break;
                case InventoryStatusEffectPreset.Lucky:
                    effect.SetData(effectId, name, "Lucky: loot is more generous.", buff, 60f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.LootLuck, 25f) }, string.Empty, new[] { "Luck" }, new Color(0.46f, 0.9f, 0.46f));
                    break;
                case InventoryStatusEffectPreset.SilverTongue:
                    effect.SetData(effectId, name, "Silver Tongue: vendors sell for less and pay more.", buff, 120f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.VendorBuyPrice, -15f), new InventoryStatusModifier(K.VendorSellPrice, 15f) },
                        string.Empty, new[] { "Charm" }, new Color(0.82f, 0.86f, 0.92f));
                    break;
                case InventoryStatusEffectPreset.Scholar:
                    effect.SetData(effectId, name, "Scholar: crafting is more likely to give something extra.", buff, 120f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.CraftingBonus, 10f) }, string.Empty, new[] { "Knowledge" }, new Color(0.48f, 0.72f, 1f));
                    break;

                // ─── Controls (player only) ───
                case InventoryStatusEffectPreset.Dizzy:
                    effect.SetData(effectId, name, "Dizzy: movement controls are reversed.", debuff, 4f, R.Refresh, 1,
                        new[] { InventoryStatusModifier.Input(InventoryStatusInputMode.Reverse) }, string.Empty, new[] { "Mind", "Control" },
                        new Color(0.82f, 0.72f, 0.96f));
                    break;

                // ─── Addendum C: offence ───
                case InventoryStatusEffectPreset.Festering:
                    effect.SetData(effectId, name, "A festering wound: healing does half as much.", debuff, 6f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.HealingReceived, -50f) }, string.Empty, new[] { "Disease" }, new Color(0.64f, 0.68f, 0.3f));
                    break;
                case InventoryStatusEffectPreset.Doomed:
                    effect.SetData(effectId, name, "Marked by doom: when the time runs out, a heavy blow lands. A cure in time cancels it.", debuff, 5f, R.Ignore, 1,
                        new[] { new InventoryStatusModifier(K.BurstDamage, 40f) { timing = InventoryStatusBurstTiming.WhenItRunsOut } },
                        "Magic", new[] { "Curse" }, new Color(0.56f, 0.34f, 0.78f));
                    break;
                case InventoryStatusEffectPreset.Exposed:
                    effect.SetData(effectId, name, "Guard down: the next hit taken deals much more damage.", debuff, 6f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageTaken, 75f) }, string.Empty, new[] { "Mark" }, new Color(0.96f, 0.6f, 0.3f));
                    effect.SetExtras(InventoryStatusEndsAfter.HitsTaken, 1);
                    break;
                case InventoryStatusEffectPreset.Hamstrung:
                    effect.SetData(effectId, name, "A crippling cut: moves slowly and stamina recovers slowly.", debuff, 5f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MoveSpeed, -40f), new InventoryStatusModifier(K.StatRegeneration, -30f, "Stamina") },
                        string.Empty, new[] { "Control" }, new Color(0.78f, 0.5f, 0.42f));
                    break;
                case InventoryStatusEffectPreset.Frail:
                    effect.SetData(effectId, name, "Frail: maximum health is lower for a while.", debuff, 8f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MaxStat, -20f) }, string.Empty, new[] { "Curse" }, new Color(0.74f, 0.66f, 0.84f));
                    break;
                case InventoryStatusEffectPreset.Plague:
                    effect.SetData(effectId, name, "A spreading sickness: poison damage every second, and it jumps to others when the target dies.", debuff, 8f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageOverTime, 2f) }, "Poison", new[] { "Poison", "Disease" }, new Color(0.46f, 0.62f, 0.26f));
                    effect.SetExtras(spread: 2, radius: 4f);
                    break;
                case InventoryStatusEffectPreset.Soaked:
                    effect.SetData(effectId, name, "Soaked to the skin: a little slower, and ready to conduct lightning.", debuff, 8f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MoveSpeed, -10f) }, string.Empty, new[] { "Wet" }, new Color(0.36f, 0.62f, 0.9f));
                    break;
                case InventoryStatusEffectPreset.Electrocuted:
                    effect.SetData(effectId, name, "Lightning through water: cannot act for a moment, and takes electric damage.", debuff, 1.5f, R.Ignore, 1,
                        new[] { new InventoryStatusModifier(K.Stun, 0f), new InventoryStatusModifier(K.BurstDamage, 15f) },
                        "Electric", new[] { "Electric", "Control" }, new Color(1f, 0.86f, 0.3f));
                    break;
                case InventoryStatusEffectPreset.Nauseous:
                    effect.SetData(effectId, name, "Nauseous: you can't keep food down. Medicine still works.", debuff, 10f, R.Refresh, 1,
                        new[] { InventoryStatusModifier.Tagged(K.BlockItemUse, 0f, "Food") }, string.Empty, new[] { "Disease" }, new Color(0.62f, 0.74f, 0.4f));
                    break;

                // ─── Addendum C: defence ───
                case InventoryStatusEffectPreset.Barrier:
                    effect.SetData(effectId, name, "A shimmering barrier soaks up damage before your health does.", buff, 10f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.Shield, 50f) }, string.Empty, new[] { "Shield" }, new Color(0.5f, 0.66f, 0.86f));
                    break;
                case InventoryStatusEffectPreset.Ward:
                    effect.SetData(effectId, name, "A ward that soaks up damage, and refills when you avoid being hit for a while.", buff, 30f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.Shield, 20f) { recharge = 8f } }, string.Empty, new[] { "Shield" }, new Color(0.58f, 0.72f, 0.92f));
                    break;
                case InventoryStatusEffectPreset.IronSkin:
                    effect.SetData(effectId, name, "Skin hard as iron: physical blows are soaked up. Fire, ice and poison still hurt.", buff, 15f, R.Refresh, 1,
                        new[] { InventoryStatusModifier.Tagged(K.Shield, 30f, "Physical") }, string.Empty, new[] { "Shield" }, new Color(0.7f, 0.72f, 0.76f));
                    break;
                case InventoryStatusEffectPreset.Reborn:
                    effect.SetData(effectId, name, "Back from the brink: a short-lived shield.", buff, 4f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.Shield, 40f) }, string.Empty, new[] { "Shield" }, new Color(1f, 0.62f, 0.3f));
                    break;
                case InventoryStatusEffectPreset.Vigour:
                    effect.SetData(effectId, name, "Full of vigour: maximum health is higher.", buff, 60f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MaxStat, 20f) }, string.Empty, new[] { "Food" }, new Color(0.92f, 0.46f, 0.46f));
                    break;
                case InventoryStatusEffectPreset.Unstoppable:
                    effect.SetData(effectId, name, "Unstoppable: shakes off anything holding you back, and nothing can for a few seconds.", buff, 5f, R.Refresh, 1,
                        new[] { InventoryStatusModifier.Tagged(K.GrantResistance, 100f, "Control") }, string.Empty, Array.Empty<string>(), new Color(1f, 0.78f, 0.3f));
                    effect.SetExtras(cures: new[] { "Control" });
                    break;
                case InventoryStatusEffectPreset.Purified:
                    effect.SetData(effectId, name, "Purified: poison, sickness and curses are washed away and can't take hold for a while.", buff, 10f, R.Refresh, 1,
                        new[]
                        {
                            InventoryStatusModifier.Tagged(K.GrantResistance, 100f, "Poison"), InventoryStatusModifier.Tagged(K.GrantResistance, 100f, "Disease"),
                            InventoryStatusModifier.Tagged(K.GrantResistance, 100f, "Curse")
                        }, string.Empty, new[] { "Holy" }, new Color(0.96f, 0.92f, 0.7f));
                    effect.SetExtras(cures: new[] { "Poison", "Disease", "Curse" });
                    break;
                case InventoryStatusEffectPreset.Fireproof:
                    effect.SetData(effectId, name, "Fireproof: puts out the flames, and fire effects barely last.", buff, 60f, R.Refresh, 1,
                        new[] { InventoryStatusModifier.Tagged(K.GrantResistance, 75f, "Fire") }, string.Empty, Array.Empty<string>(), new Color(0.96f, 0.56f, 0.34f));
                    effect.SetExtras(cures: new[] { "Fire" });
                    break;
                case InventoryStatusEffectPreset.Blessed:
                    effect.SetData(effectId, name, "Blessed: healing does more, and holy light burns away curses before they take hold (the Sanctified reaction).",
                        buff, 60f, R.Refresh, 1, new[] { new InventoryStatusModifier(K.HealingReceived, 25f) },
                        string.Empty, new[] { "Holy" }, new Color(1f, 0.9f, 0.56f));
                    break;
                case InventoryStatusEffectPreset.Bloodlust:
                    effect.SetData(effectId, name, "Bloodlust: every hit makes the next one harder. Stacks.", buff, 4f, R.Stack, 5,
                        new[] { new InventoryStatusModifier(K.DamageDealt, 5f) }, string.Empty, new[] { "Rage" }, new Color(0.86f, 0.22f, 0.24f));
                    break;
                case InventoryStatusEffectPreset.BattleTrance:
                    effect.SetData(effectId, name, "In a battle trance: moves and attacks faster.", buff, 4f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.MoveSpeed, 15f) }, string.Empty, new[] { "Rage", "Speed" }, new Color(0.98f, 0.5f, 0.36f));
                    break;
                case InventoryStatusEffectPreset.LastStand:
                    effect.SetData(effectId, name, "Last stand: takes much less damage and heals a little every second.", buff, 6f, R.Ignore, 1,
                        new[] { new InventoryStatusModifier(K.DamageTaken, -40f), new InventoryStatusModifier(K.HealOverTime, 4f) },
                        string.Empty, new[] { "Protection" }, new Color(0.84f, 0.76f, 0.5f));
                    break;
                case InventoryStatusEffectPreset.Desperation:
                    effect.SetData(effectId, name, "Desperate: hits much harder while badly hurt.", buff, 0f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageDealt, 25f) }, string.Empty, new[] { "Rage" }, new Color(0.92f, 0.34f, 0.3f));
                    break;
                case InventoryStatusEffectPreset.Evasive:
                    effect.SetData(effectId, name, "Light on your feet: some hits miss you completely.", buff, 30f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.Evasion, 15f) }, string.Empty, new[] { "Speed" }, new Color(0.7f, 0.9f, 0.86f));
                    break;
                case InventoryStatusEffectPreset.IronWill:
                    effect.SetData(effectId, name, "Iron will: part of every blow is taken from stamina instead of health.", buff, 30f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageToStat, 30f, "Stamina") }, string.Empty, new[] { "Protection" }, new Color(0.6f, 0.7f, 0.86f));
                    break;
                case InventoryStatusEffectPreset.Riposte:
                    effect.SetData(effectId, name, "Riposte: your next hit soon after being struck deals much more damage.", buff, 2f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.DamageDealt, 50f) }, string.Empty, Array.Empty<string>(), new Color(0.84f, 0.88f, 0.94f));
                    effect.SetExtras(InventoryStatusEndsAfter.HitsDealt, 1);
                    break;
                case InventoryStatusEffectPreset.Vampirism:
                    effect.SetData(effectId, name, "Vampirism: heals a share of the damage you deal.", buff, 30f, R.Refresh, 1,
                        new[] { new InventoryStatusModifier(K.Lifesteal, 10f) }, string.Empty, new[] { "Blood" }, new Color(0.74f, 0.12f, 0.2f));
                    break;
            }
        }
    }
}
