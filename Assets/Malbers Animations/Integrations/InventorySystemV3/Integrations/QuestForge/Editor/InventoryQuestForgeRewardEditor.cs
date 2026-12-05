#if MALBERS_QUESTFORGE
using System.Collections.Generic;
using MalbersAnimations.InventorySystem.V3.Editor;
using MalbersAnimations.QuestForge;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    /// <summary>The shared inspector of the QuestForge reward assets that move items and currency all at once.</summary>
    public abstract class InventoryQuestForgeTransferEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected abstract string ItemsField { get; }
        protected abstract string CurrencyField { get; }
        protected abstract string Explanation { get; }
        protected abstract string EmptyMessage { get; }
        protected abstract string RowName { get; }

        protected override string[] Tabs => tabs;

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() => Fields("OnRewardGranted", "OnRewardFailed"));
                return;
            }
            Group(() => Fields("rewardName", "description", "icon"));
            Group(() => Field(ItemsField));
            Group(() => Field(CurrencyField));
            Hint(Explanation);
            if (!Single) return;
            string preview = ((QuestRewardBase)target).GetPreviewText();
            if (!string.IsNullOrEmpty(preview)) Info("Preview: " + preview);
        }

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            var so = new SerializedObject(value);
            SerializedProperty items = so.FindProperty(ItemsField);
            SerializedProperty currencies = so.FindProperty(CurrencyField);
            if ((items?.arraySize ?? 0) + (currencies?.arraySize ?? 0) == 0)
                issues.Add(new InventoryV3ValidationIssue("INV3-PRESENTATION-QF-001", InventoryV3IssueSeverity.Warning, EmptyMessage, value));
            ValidateRows(items, "item", issues, value);
            ValidateRows(currencies, "currency", issues, value);
            return new InventoryV3ValidationResult(issues);
        }

        private void ValidateRows(SerializedProperty rows, string reference, ICollection<InventoryV3ValidationIssue> issues, Object context)
        {
            for (int i = 0; rows != null && i < rows.arraySize; i++)
                if (rows.GetArrayElementAtIndex(i).FindPropertyRelative(reference)?.objectReferenceValue == null)
                    issues.Add(new InventoryV3ValidationIssue("INV3-PRESENTATION-QF-002", InventoryV3IssueSeverity.Error,
                        $"{RowName} row {i + 1} has no {reference} definition.", context));
        }
    }

    [CustomEditor(typeof(InventoryQuestForgeReward)), CanEditMultipleObjects]
    public sealed class InventoryQuestForgeRewardEditor : InventoryQuestForgeTransferEditor
    {
        protected override string Description => "Gives items and currency when a quest completes";
        protected override string ItemsField => "itemRewards";
        protected override string CurrencyField => "currencyRewards";
        protected override string EmptyMessage => "Add at least one item or currency reward.";
        protected override string RowName => "Reward";
        protected override string Explanation =>
            "Given all at once: if anything doesn't fit, nothing is given and the quest can try again.";
    }

    [CustomEditor(typeof(InventoryQuestForgeDelivery)), CanEditMultipleObjects]
    public sealed class InventoryQuestForgeDeliveryEditor : InventoryQuestForgeTransferEditor
    {
        protected override string Description => "Takes items and currency when a quest completes";
        protected override string ItemsField => "itemsToTake";
        protected override string CurrencyField => "currencyToTake";
        protected override string EmptyMessage => "Add at least one item or currency to take.";
        protected override string RowName => "Take";
        protected override string Explanation =>
            "Taken all at once: if the player is missing anything, nothing is taken. Pair it with a Has Items or Has Currency " +
            "objective so the player must have them first.";
    }
}
#endif
