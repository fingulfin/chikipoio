#if MALBERS_QUESTFORGE
using System;
using MalbersAnimations.InventorySystem.V3.Editor;
using UnityEditor;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    [CustomEditor(typeof(InventoryQuestForgeVendorConversation)), CanEditMultipleObjects]
    public sealed class InventoryQuestForgeVendorConversationEditor : InventoryV3Inspector
    {
        protected override string Description => "Plays a QuestForge dialogue when this vendor opens";

        protected override void DrawTab(int tab)
        {
            bool talks = InventoryShowIf.IsSet(serializedObject.FindProperty("conversation"));
            Group(() => AutoField("conversation", "the Inventory V3 vendor panel opens instead"));
            CoreInspectorLayout.GroupIf(talks, () => Fields("choiceVariable", "buyValue", "sellValue"));
            CoreInspectorLayout.GroupIf(talks, () => Fields("useLastChoiceIndex", "buyChoiceIndex", "sellChoiceIndex"));
        }
    }

    [CustomEditor(typeof(InventoryQuestForgeScreenBridge)), CanEditMultipleObjects]
    public sealed class InventoryQuestForgeScreenBridgeEditor : InventoryV3Inspector
    {
        protected override string Description => "Shares one screen stack between Inventory V3 and QuestForge";
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                AutoField("inventory", "the one on this object, else the first in the scene");
                AutoField("questForge", "QuestForge's screen coordinator");
            });
            Group(() =>
            {
                Fields("blocksGameplay", "closeWhenQuestForgeOpens", "registerFocusContext");
                AutoField("focusRoot", "the inventory's GameObject");
            });
        }

        protected override void DrawRuntime() =>
            Readout("Holds a QuestForge screen", ((InventoryQuestForgeScreenBridge)target).HoldsQuestForgeScreen);
    }

    [CustomEditor(typeof(InventoryQuestForgeSaveLink)), CanEditMultipleObjects]
    public sealed class InventoryQuestForgeSaveLinkEditor : InventoryV3Inspector
    {
        protected override string Description => "Saves QuestForge with the Inventory V3 save slot";

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var serialized = new SerializedObject(value);
            bool used = serialized.FindProperty("saveWithInventory").boolValue || serialized.FindProperty("loadWithInventory").boolValue;
            string format = serialized.FindProperty("fileNameFormat").stringValue;
            var issues = new InventoryV3ValidationIssue[0];
            if (used && (string.IsNullOrEmpty(format) || !format.Contains("{0}")))
                issues = new[]
                {
                    new InventoryV3ValidationIssue("INV3-QF-SAVE-001", InventoryV3IssueSeverity.Warning,
                        "The file name format needs {0} for the slot, or every slot shares one QuestForge save.", value)
                };
            return new InventoryV3ValidationResult(issues);
        }

        protected override void DrawTab(int tab)
        {
            SerializedProperty save = serializedObject.FindProperty("saveWithInventory");
            SerializedProperty load = serializedObject.FindProperty("loadWithInventory");
            bool used = save.boolValue || load.boolValue || save.hasMultipleDifferentValues || load.hasMultipleDifferentValues;
            Group(() =>
            {
                AutoField("coordinator", "the Persistence Coordinator on this object");
                Fields("saveWithInventory", "loadWithInventory");
                Field("fileNameFormat", show: used);
                if (used && Single) Hint("This slot's QuestForge save: " + SaveName());
            });
        }

        private string SaveName()
        {
            try { return ((InventoryQuestForgeSaveLink)target).QuestSaveName; }
            catch (FormatException) { return "(the format is not valid)"; }
        }
    }

    [CustomEditor(typeof(InventoryQuestForgeHudObstruction)), CanEditMultipleObjects]
    public sealed class InventoryQuestForgeHudObstructionEditor : InventoryV3Inspector
    {
        protected override string Description => "Keeps Inventory V3 toasts clear of QuestForge's objective tracker";

        protected override void DrawTab(int tab)
        {
            Group(() => AutoField("tracker", "the first tracked-objective HUD in the scene"));
            Hint("Toasts and pinned recipes sit below the tracker while it is showing.");
        }
    }
}
#endif
