#if MALBERS_QUESTFORGE
using System.Collections;
using MalbersAnimations.QuestForge;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// Keeps QuestForge's save in step with the Inventory V3 save slot, so quest progress and the items it gave are
    /// always saved and loaded together (no finishing a quest twice for double rewards after a reload).
    /// Put it on the player next to the Inventory Persistence Coordinator. Turn off QuestForge's own Load On Start
    /// when using it, so only one system decides what gets loaded.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/QuestForge Save Link")]
    public sealed class InventoryQuestForgeSaveLink : MonoBehaviour
    {
        [SerializeField] private InventoryPersistenceCoordinator coordinator;
        [Tooltip("Save QuestForge every time Inventory V3 saves.")]
        [SerializeField] private bool saveWithInventory = true;
        [Tooltip("Load QuestForge's matching save when a slot is first loaded in this play session (not on every scene change).")]
        [SerializeField] private bool loadWithInventory = true;
        [Tooltip("QuestForge save file name for each slot; {0} is the Inventory V3 slot.")]
        [SerializeField] private string fileNameFormat = "InventoryV3_{0}_Quests";

        private static string loadedSlot;

        /// <summary>The QuestForge save name used for the active Inventory V3 slot.</summary>
        public string QuestSaveName => string.Format(fileNameFormat, InventoryV3Saves.ActiveSlot);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => loadedSlot = null;

        private void Awake()
        {
            if (coordinator == null) coordinator = GetComponent<InventoryPersistenceCoordinator>();
        }

        private void OnEnable()
        {
            if (coordinator == null) return;
            coordinator.Saved += HandleSaved;
            coordinator.PlayerRestored += HandleRestored;
            if (coordinator.IsReady) HandleRestored();
        }

        private void OnDisable()
        {
            if (coordinator == null) return;
            coordinator.Saved -= HandleSaved;
            coordinator.PlayerRestored -= HandleRestored;
        }

        private void HandleSaved(InventoryPersistenceResult result)
        {
            if (!saveWithInventory || !result.Succeeded) return;
            QuestSaveSystem saves = QuestSaveSystem.Instance;
            if (saves != null && QuestManager.Instance != null) saves.SaveGame(QuestSaveName);
        }

        private void HandleRestored()
        {
            if (!loadWithInventory || loadedSlot == InventoryV3Saves.ActiveSlot || !isActiveAndEnabled) return;
            loadedSlot = InventoryV3Saves.ActiveSlot;
            StartCoroutine(LoadWhenQuestForgeIsReady(QuestSaveName));
        }

        private static IEnumerator LoadWhenQuestForgeIsReady(string saveName)
        {
            // QuestForge finds its manager in Start; wait for it rather than failing on the first frame.
            float giveUpAt = Time.realtimeSinceStartup + 5f;
            while ((QuestSaveSystem.Instance == null || QuestManager.Instance == null) && Time.realtimeSinceStartup < giveUpAt) yield return null;
            yield return null;
            QuestSaveSystem saves = QuestSaveSystem.Instance;
            if (saves != null && saves.SaveFileExists(saveName)) saves.LoadGame(saveName);
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryPersistenceCoordinator value) => coordinator = value;
#endif
    }
}
#endif
