#if MALBERS_QUESTFORGE
using MalbersAnimations.QuestForge;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    /// <summary>
    /// Adds and edits Inventory V3 objectives on a quest. QuestForge's own objective list only offers (and only draws the
    /// settings of) its built-in types, so these live on the quest's context menu (the ⋮ button at the top right of the
    /// quest inspector) and in this small window.
    /// </summary>
    public sealed class InventoryQuestForgeObjectiveMenu : EditorWindow
    {
        private const string Root = "CONTEXT/Quest/Inventory V3/";
        private Quest quest;
        private Vector2 scroll;

        [MenuItem(Root + "Add Objective: Has Items")]
        private static void AddHasItems(MenuCommand command) => AddAndShow(command.context as Quest, new InventoryHasItemsObjective());

        [MenuItem(Root + "Add Objective: Has Currency")]
        private static void AddHasCurrency(MenuCommand command) => AddAndShow(command.context as Quest, new InventoryHasCurrencyObjective());

        [MenuItem(Root + "Add Objective: Is Equipped")]
        private static void AddIsEquipped(MenuCommand command) => AddAndShow(command.context as Quest, new InventoryIsEquippedObjective());

        [MenuItem(Root + "Add Objective: Use Item")]
        private static void AddUseItem(MenuCommand command) => AddAndShow(command.context as Quest, new InventoryUsedItemObjective());

        [MenuItem(Root + "Edit Inventory Objectives…")]
        private static void Edit(MenuCommand command) => Open(command.context as Quest);

        /// <summary>Adds <paramref name="objective"/> to the quest with undo, and returns true when it was added.</summary>
        public static bool Add(Quest quest, QuestObjective objective)
        {
            if (quest == null || objective == null) return false;
            Undo.RecordObject(quest, "Add Inventory V3 Objective");
            quest.objectives.Add(objective);
            EditorUtility.SetDirty(quest);
            return true;
        }

        private static void AddAndShow(Quest quest, QuestObjective objective)
        {
            if (Add(quest, objective)) Open(quest);
        }

        public static void Open(Quest quest)
        {
            if (quest == null) return;
            var window = GetWindow<InventoryQuestForgeObjectiveMenu>(true, "Inventory V3 Quest Objectives");
            window.quest = quest;
            window.minSize = new Vector2(420f, 240f);
            window.Show();
        }

        private void OnGUI()
        {
            if (quest == null)
            {
                EditorGUILayout.HelpBox("Pick a quest: use the ⋮ menu on a quest asset > Inventory V3.", MessageType.Info);
                quest = (Quest)EditorGUILayout.ObjectField("Quest", quest, typeof(Quest), false);
                return;
            }

            EditorGUILayout.LabelField(quest.name, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Has Items, Has Currency and Is Equipped are complete while the player has what they ask for. Use Item counts " +
                                    "each use of the item while the quest is active. To take the items when the quest completes (a turn-in), " +
                                    "add an Inventory V3 Quest Delivery to the quest's rewards.", MessageType.None);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            int found = 0;
            for (int index = 0; index < quest.objectives.Count; index++)
            {
                QuestObjective objective = quest.objectives[index];
                if (!(objective is InventoryQuestObjective) && !(objective is InventoryUsedItemObjective)) continue;
                found++;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUI.BeginChangeCheck();
                    Undo.RecordObject(quest, "Edit Inventory V3 Objective");
                    EditorGUILayout.LabelField($"{index + 1}. {ObjectNames.NicifyVariableName(objective.GetType().Name.Replace("Inventory", string.Empty).Replace("Objective", string.Empty))}", EditorStyles.boldLabel);
                    objective.description = EditorGUILayout.TextField("Description", objective.description);
                    switch (objective)
                    {
                        case InventoryHasItemsObjective items:
                            items.item = (InventoryItemDefinition)EditorGUILayout.ObjectField("Item", items.item, typeof(InventoryItemDefinition), false);
                            items.requiredAmount = Mathf.Max(1, EditorGUILayout.IntField("Amount", items.requiredAmount));
                            break;
                        case InventoryHasCurrencyObjective currency:
                            currency.currency = (InventoryCurrencyDefinition)EditorGUILayout.ObjectField("Currency", currency.currency, typeof(InventoryCurrencyDefinition), false);
                            currency.requiredAmount = System.Math.Max(1, EditorGUILayout.LongField("Amount", currency.requiredAmount));
                            break;
                        case InventoryIsEquippedObjective equipped:
                            equipped.item = (InventoryItemDefinition)EditorGUILayout.ObjectField("Item", equipped.item, typeof(InventoryItemDefinition), false);
                            break;
                        case InventoryUsedItemObjective used:
                            used.item = (InventoryItemDefinition)EditorGUILayout.ObjectField("Item", used.item, typeof(InventoryItemDefinition), false);
                            used.requiredUses = Mathf.Max(1, EditorGUILayout.IntField("Times used", used.requiredUses));
                            break;
                    }
                    objective.isOptional = EditorGUILayout.Toggle("Optional", objective.isOptional);
                    if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(quest);
                    if (GUILayout.Button("Remove", GUILayout.Width(80f)))
                    {
                        Undo.RecordObject(quest, "Remove Inventory V3 Objective");
                        quest.objectives.RemoveAt(index);
                        EditorUtility.SetDirty(quest);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            if (found == 0) EditorGUILayout.HelpBox("This quest has no Inventory V3 objectives yet.", MessageType.Info);
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Has Items")) Add(quest, new InventoryHasItemsObjective());
                if (GUILayout.Button("+ Has Currency")) Add(quest, new InventoryHasCurrencyObjective());
                if (GUILayout.Button("+ Is Equipped")) Add(quest, new InventoryIsEquippedObjective());
                if (GUILayout.Button("+ Use Item")) Add(quest, new InventoryUsedItemObjective());
            }
        }
    }
}
#endif
