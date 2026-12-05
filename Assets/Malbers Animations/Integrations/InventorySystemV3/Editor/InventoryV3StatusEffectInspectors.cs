using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryStatusEffectDefinition)), CanEditMultipleObjects]
    public sealed class InventoryStatusEffectDefinitionEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Effect", "Visuals" };
        private InventoryStatusEffectPreset preset = InventoryStatusEffectPreset.Chilled;

        protected override string Description => "Status Effect: a timed condition, what it changes and how it looks";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3ContentValidationService.Validate(value);

        private InventoryStatusEffectDefinition[] Effects => targets.Cast<InventoryStatusEffectDefinition>().ToArray();

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1: DrawEffect(); break;
                case 2: DrawVisuals(); break;
                default: DrawGeneral(); break;
            }
        }

        private void DrawGeneral()
        {
            Group(() =>
            {
                StableId("effectId", "Effect ID");
                Fields("displayName", "icon", "color", "description", "tooltipNote", "category");
            });
            if (!Single) return;

            var effect = (InventoryStatusEffectDefinition)target;
            Info(effect.Summary + "\nPlayers read this sentence in tooltips.");
            Group(() =>
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    preset = (InventoryStatusEffectPreset)EditorGUILayout.EnumPopup(new GUIContent("Preset", "Starting values for a common effect."), preset);
                    if (GUILayout.Button("Fill From Preset", InventoryV3InspectorStyle.ToolButton, GUILayout.Width(120)) &&
                        EditorUtility.DisplayDialog("Fill from preset?",
                            $"Replaces this effect's values with the {InventoryStatusEffectPresets.DisplayName(preset)} preset. Its stable ID is kept.",
                            "Fill", "Cancel"))
                        FillFromPreset(effect, preset);
                }
            });
            string who = Selection.activeGameObject != null ? Selection.activeGameObject.name : "a selected character";
            Tools((Application.isPlaying ? $"Try on {who}" : "Try on selected (Play Mode)",
                Application.isPlaying && Selection.activeGameObject != null, () =>
                {
                    InventoryStatusApplyResult result = InventoryStatusEffects.Apply(Selection.activeGameObject,
                        new InventoryStatusEffectApplication(effect), "editor:try");
                    Debug.Log($"[Inventory V3] {effect.DisplayName} on {who}: {result}.");
                }));
        }

        private void DrawEffect()
        {
            Group(() =>
            {
                Field("duration", "Duration (0 = until removed)");
                Field("reapply", "When applied again");
                Field("maxStacks");
            });
            Group(() => Field("modifiers"));
            bool ticks = Effects.Any(effect => effect.Has(InventoryStatusModifierKind.DamageOverTime) || effect.Has(InventoryStatusModifierKind.HealOverTime));
            bool damage = ticks || Effects.Any(effect => effect.Has(InventoryStatusModifierKind.BurstDamage));
            Group(() =>
            {
                Field("damageType", "Damage type (Fire, Ice…)", damage);
                Field("tags", "Tags (resistances, reactions)");
            });
            Group(() =>
            {
                Field("endsAfter", "Ends early after");
                Field("endsAfterHits", "Hits");
                Field("curesOnApply", "Removes effects tagged (when it lands)");
                Field("spreadOnDeath", "Spreads on death to (targets)");
                Field("spreadRadius", "Spread radius (m)");
            });
        }

        private void DrawVisuals()
        {
            Group(() =>
            {
                Field("activeEffect", "Effect while active");
                Field("pulseOnStack", "Pulse on stack or refresh");
            });
            Group(() =>
            {
                Field("appliedEffect", "Effect when applied");
                Field("burstScale", "Burst size");
            });
            Group(() =>
            {
                DrivenField("showOnTargets", "Player-only effect: it never shows over other targets.", Effects.All(effect => effect.AffectsPlayerOnly));
                Field("notifyPlayer");
                if (Single && ((InventoryStatusEffectDefinition)target).IsPermanent)
                    Hint("Lasts until removed, so the player gets no toast when it starts.");
            });
        }

        internal static void FillFromPreset(InventoryStatusEffectDefinition effect, InventoryStatusEffectPreset value)
        {
            Undo.RecordObject(effect, "Fill Inventory V3 status effect from preset");
            InventoryStatusEffectPresets.Apply(effect, value, effect.EffectId);
            if (effect.Icon == null || effect.ActiveEffect == null) InventoryV3StatusEffectLibrary.FillLook(effect, value);
            EditorUtility.SetDirty(effect);
        }
    }

    [CustomEditor(typeof(InventoryStatusEffectCatalog)), CanEditMultipleObjects]
    public sealed class InventoryStatusEffectCatalogEditor : InventoryV3Inspector
    {
        protected override string Description => "Every status effect the game uses, found by ID when loading saves";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3ContentValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Field("effects");
                if (!Single) return;
                var catalog = (InventoryStatusEffectCatalog)target;
                int buffs = catalog.Effects.Count(effect => effect != null && effect.IsBuff);
                Hint($"{catalog.Effects.Count} effects: {catalog.Effects.Count - buffs} harmful, {buffs} helpful.");
            });
            Group(() =>
            {
                Field("reactions");
                if (Single) Hint("Checked in this order: the first reaction that matches happens. Effects a reaction applies never set off another one.");
            });
            if (!Single) return;
            Tools(("Add every status effect in the project", true, () =>
            {
                var catalog = (InventoryStatusEffectCatalog)target;
                var all = AssetDatabase.FindAssets("t:" + nameof(InventoryStatusEffectDefinition))
                    .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryStatusEffectDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Where(effect => effect != null);
                Undo.RecordObject(catalog, "Add status effects to catalog");
                catalog.SetEffects(catalog.Effects.Where(effect => effect != null).Concat(all).Distinct());
                EditorUtility.SetDirty(catalog);
                serializedObject.Update();
            }));
        }
    }

    [CustomEditor(typeof(InventoryStatusReaction)), CanEditMultipleObjects]
    public sealed class InventoryStatusReactionEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "When", "Result" };

        protected override string Description => "Status Reaction: when a target that has one effect receives another, something extra happens";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3ContentValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1:
                    Group(() => Fields("hasEffect", "hasTag"));
                    Group(() => Fields("trigger", "receivesEffect", "receivesTag", "eitherOrder"));
                    Group(() => Field("cooldown", "Cooldown per target (s)"));
                    break;
                case 2:
                    Group(() => Fields("removeWhatItHad", "blockWhatItReceived"));
                    Group(() => Field("apply", "Applies"));
                    Group(() => Fields("burstDamage", "damageType"));
                    Group(() => Fields("areaEffects", "areaRadius", "areaSeconds", "areaEffect"));
                    Group(() => Fields("burstEffect", "callout"));
                    break;
                default:
                    Group(() =>
                    {
                        StableId("reactionId", "Reaction ID");
                        Fields("displayName", "icon", "color", "description");
                    });
                    if (Single) Info(((InventoryStatusReaction)target).Summary + "\nThe Codex and tooltips read this.");
                    break;
            }
        }
    }

    [CustomEditor(typeof(InventoryStatusEffectZone)), CanEditMultipleObjects]
    public sealed class InventoryStatusEffectZoneEditor : InventoryV3Inspector
    {
        protected override string Description => "Applies status effects to whatever walks into this area";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            Group(() => Field("effects"));
            Group(() =>
            {
                Field("repeatSeconds");
                SerializedProperty repeat = Find("repeatSeconds");
                if (repeat != null && !repeat.hasMultipleDifferentValues && repeat.floatValue <= 0f) Hint("0: applied on entering only.");
                Fields("playerOnly", "layers");
            });
        }

        protected override void DrawRuntime() => Readout("Inside", ((InventoryStatusEffectZone)target).InsideCount);
    }

    [CustomEditor(typeof(InventorySpellInstance)), CanEditMultipleObjects]
    public sealed class InventorySpellInstanceEditor : InventoryV3Inspector
    {
        protected override string Description => "A spell in the world, cast by an enchantment";
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab) =>
            Hint("Made when an enchantment casts its spell, and reused for the next one. Set the spell up on the enchantment's Spell tab.");

        protected override void DrawRuntime()
        {
            var spell = (InventorySpellInstance)target;
            Readout("Running", spell.Running);
            Readout("Caster", spell.Caster != null ? spell.Caster.name : "-");
            Readout("Damage per hit", spell.HitDamage.ToString("0.#", CultureInfo.CurrentCulture));
            Readout("Hit so far", spell.HitTargets.Count);
        }
    }

    [CustomEditor(typeof(InventoryStatusReceiver)), CanEditMultipleObjects]
    public sealed class InventoryStatusReceiverEditor : InventoryV3Inspector
    {
        private static readonly string[] playerTabs = { "General", "Player" };
        private static readonly string[] worldTabs = { "General", "World display" };

        protected override string Description => "Holds the status effects on this object";
        protected override string Note => "Added automatically the first time an effect lands. Add it yourself for the player or for resistances.";
        protected override bool HasRuntime => true;

        protected override string[] Tabs
        {
            get
            {
                SerializedProperty player = serializedObject.FindProperty("isPlayer");
                return player != null && player.boolValue && !player.hasMultipleDifferentValues ? playerTabs : worldTabs;
            }
        }

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() =>
                {
                    Fields("catalog", "loadout", "inventory");
                    AutoField("modificationCatalog", "the scene's item stats rules");
                    Field("showStatus");
                    AutoField("statusAnchor", "a child named Head, else the top of its renderers");
                });
                return;
            }
            Group(() => Field("isPlayer"));
            Group(() => Field("resistances"));
            Group(() => Field("triggers", "Triggers it always has"));
        }

        protected override void DrawRuntime()
        {
            var receiver = (InventoryStatusReceiver)target;
            if (receiver.ActiveEffects.Count == 0) Readout("Active effects", "none");
            foreach (InventoryActiveStatusEffect effect in receiver.ActiveEffects)
            {
                if (effect?.Definition == null) continue;
                string time = effect.IsPermanent ? "until removed" : effect.TimeLeft.ToString("0.0", CultureInfo.InvariantCulture) + " s";
                Readout(effect.Definition.DisplayName + (effect.Stacks > 1 ? " ×" + effect.Stacks : string.Empty), time);
            }
            InventoryStatusTotals totals = receiver.Totals;
            if (totals == null) return;
            Readout("Move speed", $"×{totals.MoveMultiplier:0.##}" + (totals.Rooted ? ", rooted" : string.Empty) + (totals.Stunned ? ", stunned" : string.Empty));
            if (totals.ShieldPoints > 0f) Readout("Shield", totals.ShieldPoints.ToString("0", CultureInfo.InvariantCulture));
            Readout("Damage dealt / taken", $"×{totals.DamageDealtMultiplier:0.##} / ×{totals.DamageTakenMultiplier:0.##}");
        }
    }

    [CustomEditor(typeof(InventoryStatusParticles)), CanEditMultipleObjects]
    public sealed class InventoryStatusParticlesEditor : InventoryV3Inspector
    {
        protected override string Description => "Plays status effect bursts from a small reused pool";
        protected override string Note => "One is created on first use. Add one yourself to change the limits.";
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab) => Group(() => Fields("repeatSeconds", "maxActive", "maxBurstSeconds"));

        protected override void DrawRuntime()
        {
            var particles = (InventoryStatusParticles)target;
            Readout("Playing", particles.ActiveCount);
            Readout("Played", particles.PlayedCount);
            Readout("Pooled instances", particles.CreatedCount);
        }
    }

    [CustomEditor(typeof(InventoryStatusUnityEventsTarget)), CanEditMultipleObjects]
    public sealed class InventoryStatusUnityEventsTargetEditor : InventoryV3Inspector
    {
        protected override string Description => "Sends status effect changes to your own components as UnityEvents";

        protected override void DrawTab(int tab)
        {
            Group("Movement", () => Fields("onMoveMultiplier", "onRooted", "onStunned"));
            Group("Combat", () => Fields("onDamageDealtMultiplier", "onDamageTakenMultiplier"));
            Group("Ticks", () => Fields("onTickDamage", "onTickHeal"));
        }
    }
}
