#if MALBERS_QUESTFORGE
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using MalbersAnimations.QuestForge;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    /// <summary>The reputation component's inspector, with its setup problems listed above the settings.</summary>
    [CustomEditor(typeof(InventoryQuestForgeVendorReputation))]
    internal sealed class InventoryQuestForgeVendorReputationEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "Standing", "Prices", "Stock", "Trading" };
        private CoreInspectorList tiers;
        private CoreInspectorList requirements;

        protected override string Description => "Prices, refusal and locked stock by QuestForge standing";
        protected override string[] Tabs => tabs;
        protected override bool HasRuntime => true;

        private InventoryQuestForgeVendorReputation Reputation => (InventoryQuestForgeVendorReputation)target;

        private void OnEnable()
        {
            tiers = new CoreInspectorList("Tier overrides (tier | buy % | sell % | refuse)", (rect, row, index) =>
            {
                Rect[] columns = CoreInspectorList.Columns(rect, 1.4f, 1f, 1f, 0.5f);
                CoreInspectorList.Popup(columns[0], row.FindPropertyRelative("tierId"), TierIds());
                PriceCells(columns, row);
            });
            requirements = new CoreInspectorList("Locked stock (item | lowest standing | or tier)", (rect, row, index) =>
            {
                Rect[] columns = CoreInspectorList.Columns(rect, 1.4f, 1f, 1f);
                EditorGUI.PropertyField(columns[0], row.FindPropertyRelative("item"), GUIContent.none);
                SerializedProperty minimum = row.FindPropertyRelative("minimum");
                if (InventoryShowIf.IsShown(minimum, out _)) EditorGUI.PropertyField(columns[1], minimum, GUIContent.none);
                CoreInspectorList.Popup(columns[2], row.FindPropertyRelative("tierId"), TierIds());
            });
        }

        protected override InventoryV3ValidationResult Validate(Object value) => new InventoryV3ValidationResult(
            Problems((InventoryQuestForgeVendorReputation)value).Select(problem =>
                new InventoryV3ValidationIssue("INV3-QF-REPUTATION", InventoryV3IssueSeverity.Warning, problem, value)));

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1:
                    Group(DrawDispositions);
                    tiers.Draw(Find("tierOverrides"));
                    break;
                case 2:
                    requirements.Draw(Find("requirements"));
                    break;
                case 3:
                    Group(() =>
                    {
                        Fields("reputationFromTrading", "pointsPerStep", "spendPerStep", "countedCurrency", "capPoints",
                            "capWindowSeconds", "allowPropagation", "showNotification");
                        if (Reputation.ReputationFromTrading)
                            Hint("The notification is skipped while QuestForge's own reputation notifications are in the scene.");
                    });
                    break;
                default:
                    FactionMember member = Reputation.GetComponent<FactionMember>();
                    Group(() =>
                    {
                        if (member != null)
                            Info($"Answers to this GameObject's Faction Member ({MemberName(member)}), so these are ignored.");
                        using (new EditorGUI.DisabledScope(member != null))
                            Fields("character", "faction");
                    });
                    break;
            }
        }

        private static string MemberName(FactionMember member) =>
            member.profile != null ? member.profile.DisplayName : member.PrimaryFaction != null ? member.PrimaryFaction.DisplayName : "no faction";

        private void DrawDispositions()
        {
            SerializedProperty rows = Find("dispositions");
            if (rows == null) return;
            Rect[] head = CoreInspectorList.Columns(EditorGUILayout.GetControlRect(), 1.4f, 1f, 1f, 0.5f);
            EditorGUI.LabelField(head[0], "Standing", EditorStyles.miniBoldLabel);
            EditorGUI.LabelField(head[1], "Buy %", EditorStyles.miniBoldLabel);
            EditorGUI.LabelField(head[2], "Sell %", EditorStyles.miniBoldLabel);
            EditorGUI.LabelField(head[3], "Refuse", EditorStyles.miniBoldLabel);
            for (int i = 0; i < rows.arraySize; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                Rect[] columns = CoreInspectorList.Columns(EditorGUILayout.GetControlRect(), 1.4f, 1f, 1f, 0.5f);
                SerializedProperty disposition = row.FindPropertyRelative("disposition");
                EditorGUI.LabelField(columns[0], disposition.enumValueIndex >= 0 && disposition.enumValueIndex < disposition.enumDisplayNames.Length
                    ? disposition.enumDisplayNames[disposition.enumValueIndex] : "?");
                PriceCells(columns, row);
            }
            if (!IsStandardTable(rows) && GUILayout.Button("Reset to the five standings", EditorStyles.miniButton))
                ResetDispositions(rows);
        }

        private static void PriceCells(Rect[] columns, SerializedProperty row)
        {
            SerializedProperty buy = row.FindPropertyRelative("buyPercent");
            SerializedProperty sell = row.FindPropertyRelative("sellPercent");
            if (InventoryShowIf.IsShown(buy, out _)) Percent(columns[1], buy, -90f, 500f);
            else EditorGUI.LabelField(columns[1], "won't trade", EditorStyles.miniLabel);
            if (InventoryShowIf.IsShown(sell, out _)) Percent(columns[2], sell, -100f, 500f);
            EditorGUI.PropertyField(columns[3], row.FindPropertyRelative("refuseService"), GUIContent.none);
        }

        private static void Percent(Rect rect, SerializedProperty property, float min, float max)
        {
            EditorGUI.BeginProperty(rect, GUIContent.none, property);
            EditorGUI.BeginChangeCheck();
            float value = EditorGUI.FloatField(rect, property.floatValue);
            if (EditorGUI.EndChangeCheck()) property.floatValue = Mathf.Clamp(value, min, max);
            EditorGUI.EndProperty();
        }

        private static bool IsStandardTable(SerializedProperty rows)
        {
            if (rows.arraySize != 5) return false;
            for (int i = 0; i < 5; i++)
                if (rows.GetArrayElementAtIndex(i).FindPropertyRelative("disposition").intValue != i) return false;
            return true;
        }

        private static void ResetDispositions(SerializedProperty rows)
        {
            List<InventoryQuestForgeVendorReputation.DispositionPricing> defaults = InventoryQuestForgeVendorReputation.DefaultDispositions();
            rows.arraySize = defaults.Count;
            for (int i = 0; i < defaults.Count; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                row.FindPropertyRelative("disposition").intValue = (int)defaults[i].disposition;
                row.FindPropertyRelative("buyPercent").floatValue = defaults[i].buyPercent;
                row.FindPropertyRelative("sellPercent").floatValue = defaults[i].sellPercent;
                row.FindPropertyRelative("refuseService").boolValue = defaults[i].refuseService;
            }
        }

        private List<string> TierIds()
        {
            var reputation = Reputation;
            var ids = new List<string>();
            if (reputation == null) return ids;
            FactionMember member = reputation.GetComponent<FactionMember>();
            CharacterRelationshipProfile person = member != null ? member.profile : reputation.Character;
            Faction group = member != null ? member.PrimaryFaction : person != null ? person.Faction : reputation.Faction;
            if (person != null && person.Tiers != null) ids.AddRange(person.Tiers.Where(tier => tier != null).Select(tier => tier.TierID));
            if (group != null && group.Tiers != null) ids.AddRange(group.Tiers.Where(tier => tier != null).Select(tier => tier.TierID));
            return ids;
        }

        protected override void DrawRuntime()
        {
            InventoryVendor vendor = Reputation.GetComponent<InventoryVendor>();
            if (vendor != null && Reputation.TryGetStanding(vendor, out InventoryVendorStanding standing))
            {
                Readout("Standing", string.IsNullOrEmpty(standing.Towards) ? standing.Name : $"{standing.Name} with {standing.Towards}");
                Readout("Prices", standing.Refuses ? "won't trade" : $"buy {standing.BuyPercent:+0;-0;0}%  ·  sell {standing.SellPercent:+0;-0;0}%");
            }
            else Readout("Standing", "QuestForge's managers aren't running");
        }

        /// <summary>What's wrong with a reputation component's setup (empty when nothing is). Used by the inspector and tests.</summary>
        public static List<string> Problems(InventoryQuestForgeVendorReputation reputation)
        {
            var problems = new List<string>();
            if (reputation == null) return problems;
            if (reputation.HasNoTarget)
                problems.Add("Nobody to answer to: add QuestForge's Faction Member to this vendor, or pick a Character or Faction below.");
            foreach (string id in reputation.UnknownTierIds().Distinct())
                problems.Add($"Tier ID '{id}' isn't a tier of this vendor's faction or character. It is ignored.");
            InventoryVendorDefinition definition = reputation.GetComponent<InventoryVendor>()?.Definition;
            var serialized = new SerializedObject(reputation);
            SerializedProperty requirements = serialized.FindProperty("requirements");
            for (int i = 0; requirements != null && i < requirements.arraySize; i++)
            {
                var item = requirements.GetArrayElementAtIndex(i).FindPropertyRelative("item").objectReferenceValue as InventoryItemDefinition;
                if (item == null) problems.Add($"Locked stock row {i + 1} has no item.");
                else if (definition != null && definition.FindEntry(item) == null)
                    problems.Add($"Locked stock row {i + 1}: {item.DisplayName} isn't in this vendor's stock.");
            }
            return problems;
        }
    }
}
#endif
