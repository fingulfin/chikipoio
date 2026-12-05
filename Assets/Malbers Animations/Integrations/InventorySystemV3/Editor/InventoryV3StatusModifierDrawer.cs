using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// One status effect modifier: its kind, then only the fields that kind uses, with a label that says what the number
    /// means (percent, a second, strength, chance). Player-only kinds say so. Movement Input shows its strength only for Drift.
    /// </summary>
    [CustomPropertyDrawer(typeof(InventoryStatusModifier))]
    public sealed class InventoryV3StatusModifierDrawer : PropertyDrawer
    {
        private const float Gap = 2f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!property.isExpanded) return EditorGUIUtility.singleLineHeight;
            int lines = 2 + Rows(property);
            return lines * (EditorGUIUtility.singleLineHeight + Gap);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty kindProperty = property.FindPropertyRelative("kind");
            var kind = (InventoryStatusModifierKind)kindProperty.enumValueIndex;
            var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            string title = ObjectNames.NicifyVariableName(kind.ToString()) + (InventoryStatusModifier.IsPlayerOnly(kind) ? "  (player only)" : string.Empty);
            property.isExpanded = EditorGUI.Foldout(line, property.isExpanded, title, true);
            if (!property.isExpanded) return;

            EditorGUI.indentLevel++;
            line.y += line.height + Gap;
            EditorGUI.PropertyField(line, kindProperty, new GUIContent("Kind", "What this modifier changes."));
            // Movement Input's mode comes first: its strength only shows for Drift.
            if (kind == InventoryStatusModifierKind.MovementInput) Field(ref line, property.FindPropertyRelative("inputMode"), "Controls", "Reverse the controls, or make movement drift.");
            string valueLabel = ValueLabel(kind, out string tip);
            if (ShowsValue(property)) Field(ref line, property.FindPropertyRelative("value"), valueLabel, tip);
            if (UsesStat(kind)) Field(ref line, property.FindPropertyRelative("statId"), "Stat", "The stat it changes, for example Health or Stamina.");
            if (kind == InventoryStatusModifierKind.ScreenOverlay) Field(ref line, property.FindPropertyRelative("screenStyle"), "Screen", "Darken, tint, or sway the view.");
            if (kind == InventoryStatusModifierKind.LoseGrip) Field(ref line, property.FindPropertyRelative("dropIntoWorld"), "Drop on the ground", "Off puts the weapon back in the bag, so nothing is lost.");
            string tagLabel = TagLabel(kind, out string tagTip);
            if (tagLabel != null) Field(ref line, property.FindPropertyRelative("tag"), tagLabel, tagTip);
            if (kind == InventoryStatusModifierKind.Shield) Field(ref line, property.FindPropertyRelative("recharge"), "Refills after (s)", "Seconds without being hit before it refills. 0 never refills: it breaks when empty.");
            if (kind == InventoryStatusModifierKind.BurstDamage) Field(ref line, property.FindPropertyRelative("timing"), "Lands", "When it lands, or when the effect runs out (curing it first means no damage).");
            EditorGUI.indentLevel--;
        }

        private static void Field(ref Rect line, SerializedProperty property, string label, string tip)
        {
            line.y += line.height + Gap;
            if (property != null) EditorGUI.PropertyField(line, property, new GUIContent(label, tip));
        }

        private static int Rows(SerializedProperty property)
        {
            var kind = (InventoryStatusModifierKind)property.FindPropertyRelative("kind").enumValueIndex;
            int rows = ShowsValue(property) ? 1 : 0;
            if (UsesStat(kind)) rows++;
            if (kind == InventoryStatusModifierKind.ScreenOverlay || kind == InventoryStatusModifierKind.MovementInput ||
                kind == InventoryStatusModifierKind.LoseGrip) rows++;
            if (TagLabel(kind, out _) != null) rows++;
            if (kind == InventoryStatusModifierKind.Shield || kind == InventoryStatusModifierKind.BurstDamage) rows++;
            return rows;
        }

        // Reverse ignores the value (the Describe sentence and the input effect only read it for Drift).
        private static bool ShowsValue(SerializedProperty property)
        {
            var kind = (InventoryStatusModifierKind)property.FindPropertyRelative("kind").enumValueIndex;
            if (ValueLabel(kind, out _) == null) return false;
            return kind != InventoryStatusModifierKind.MovementInput ||
                   property.FindPropertyRelative("inputMode").enumValueIndex == (int)InventoryStatusInputMode.Drift;
        }

        private static bool UsesStat(InventoryStatusModifierKind kind) =>
            kind == InventoryStatusModifierKind.DamageOverTime || kind == InventoryStatusModifierKind.HealOverTime ||
            kind == InventoryStatusModifierKind.StatRegeneration || kind == InventoryStatusModifierKind.MaxStat ||
            kind == InventoryStatusModifierKind.DamageToStat;

        private static string TagLabel(InventoryStatusModifierKind kind, out string tip)
        {
            switch (kind)
            {
                case InventoryStatusModifierKind.GrantResistance: tip = "The tag resisted, for example Control or Fire."; return "Resists tag";
                case InventoryStatusModifierKind.Shield: tip = "Only damage of this type. Empty absorbs everything; Physical absorbs damage with no element."; return "Only damage type";
                case InventoryStatusModifierKind.BlockItemUse: tip = "Only items whose use applies an effect with this tag (Food). Empty blocks every item."; return "Only items applying tag";
                default: tip = null; return null;
            }
        }

        private static string ValueLabel(InventoryStatusModifierKind kind, out string tip)
        {
            switch (kind)
            {
                case InventoryStatusModifierKind.DamageOverTime: tip = "Damage a second, per stack."; return "Damage a second";
                case InventoryStatusModifierKind.HealOverTime: tip = "Healing a second, per stack."; return "Healing a second";
                case InventoryStatusModifierKind.DurabilityDrain: tip = "Durability every equipped item loses a second."; return "Durability a second";
                case InventoryStatusModifierKind.ScreenOverlay:
                case InventoryStatusModifierKind.MuffleAudio: tip = "How strong it is, from 1 to 100."; return "Strength (1–100)";
                case InventoryStatusModifierKind.MovementInput: tip = "Drift only: how far movement drifts, from 0 to 100."; return "Drift (0–100)";
                case InventoryStatusModifierKind.LoseGrip: tip = "Chance per hit taken, from 1 to 100."; return "Chance per hit (%)";
                case InventoryStatusModifierKind.CraftingBonus: tip = "Percentage points added to byproduct chances."; return "Byproduct chance (+%)";
                case InventoryStatusModifierKind.Shield: tip = "Damage it absorbs, per stack."; return "Absorbs (damage)";
                case InventoryStatusModifierKind.BurstDamage: tip = "Damage dealt once, per stack."; return "Damage";
                case InventoryStatusModifierKind.GrantResistance: tip = "How much shorter effects with the tag last. 100 is immunity."; return "Resistance (%)";
                case InventoryStatusModifierKind.Evasion: tip = "Chance to ignore a hit, from 1 to 100."; return "Chance (%)";
                case InventoryStatusModifierKind.DamageToStat: tip = "Percent of damage taken from the stat below instead of Health."; return "Share (%)";
                case InventoryStatusModifierKind.Lifesteal: tip = "Percent of the damage of each hit dealt that is healed."; return "Heals (% of damage)";
                case InventoryStatusModifierKind.Root:
                case InventoryStatusModifierKind.Stun:
                case InventoryStatusModifierKind.BlockItemUse:
                case InventoryStatusModifierKind.LockEquipped: tip = null; return null;
                default: tip = "Percent change: −40 is 40% less, 25 is 25% more."; return "Change (%)";
            }
        }
    }
}
