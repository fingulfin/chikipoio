using MalbersAnimations.InventorySystem.V3.Editor;
using UnityEditor;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    // Not behind MALBERS_QUESTFORGE: the component is in the demo scene either way and says what it needs.
    [CustomEditor(typeof(InventoryQuestForgeDemoQuests)), CanEditMultipleObjects]
    public sealed class InventoryQuestForgeDemoQuestsEditor : InventoryV3Inspector
    {
        protected override string Description => "Demo only: builds the QuestForge demo quests in Play Mode";

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("ironOre", "redApple", "gold"));
            Group(() => Fields("whetstone"));
            Group(() => { AutoField("adapter", "the first QuestForge adapter in the scene"); Fields("startCollectOreOnLoad"); });
            Hint(InventoryQuestForgeIntegrationMenu.IsEnabled
                ? "Field Supplies needs the ore, apple and gold; The Sealed Letter needs the whetstone. Nothing is saved into the scene."
                : "Does nothing until QuestForge is installed and turned on (Helper → Tools → Works with).");
        }
    }
}
