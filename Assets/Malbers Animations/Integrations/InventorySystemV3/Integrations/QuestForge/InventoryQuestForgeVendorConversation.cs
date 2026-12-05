#if MALBERS_QUESTFORGE
using System;
using System.Collections;
using MalbersAnimations.QuestForge;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// Runs a vendor's conversation in QuestForge instead of Inventory V3's dialogue panel. Add it to the vendor's
    /// GameObject and assign a QuestForge dialogue. When the dialogue ends, the player's choice decides what opens:
    /// <list type="bullet">
    /// <item>The dialogue sets the string variable <see cref="choiceVariable"/> to <see cref="buyValue"/>,
    /// <see cref="sellValue"/>, or anything else for Leave. This is the recommended way.</item>
    /// <item>Or, with <see cref="useLastChoiceIndex"/>, the index of the last choice the player picked is matched against
    /// <see cref="buyChoiceIndex"/> and <see cref="sellChoiceIndex"/>.</item>
    /// </list>
    /// With no dialogue assigned, or no QuestForge dialogue manager in the scene, the vendor uses the V3 panel.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Integrations/QuestForge Vendor Conversation")]
    public sealed class InventoryQuestForgeVendorConversation : MonoBehaviour, IInventoryVendorConversation
    {
        [Tooltip("The QuestForge dialogue to play when this vendor opens.")]
        [SerializeField] private DialogueContainerSO conversation;
        [Tooltip("QuestForge string variable the dialogue sets to say what the player chose. Cleared before each conversation.")]
        [InventoryShowIf(nameof(conversation))]
        [SerializeField] private string choiceVariable = "inventory.vendor.choice";
        [InventoryShowIf(nameof(conversation)), InventoryShowIf(nameof(choiceVariable))]
        [SerializeField] private string buyValue = "buy";
        [InventoryShowIf(nameof(conversation)), InventoryShowIf(nameof(choiceVariable))]
        [SerializeField] private string sellValue = "sell";
        [Tooltip("When the variable is empty, use the index of the last choice made in the dialogue instead.")]
        [InventoryShowIf(nameof(conversation))]
        [SerializeField] private bool useLastChoiceIndex;
        [InventoryShowIf(nameof(conversation)), InventoryShowIf(nameof(useLastChoiceIndex))]
        [SerializeField, Min(-1)] private int buyChoiceIndex = 0;
        [InventoryShowIf(nameof(conversation)), InventoryShowIf(nameof(useLastChoiceIndex))]
        [SerializeField, Min(-1)] private int sellChoiceIndex = 1;

        private DialogueManager manager;
        private Action<InventoryVendorChoice> pending;
        private int lastChoice = -1;

        public DialogueContainerSO Conversation => conversation;
        public bool Running => pending != null;

        public bool Begin(InventoryVendor vendor, Action<InventoryVendorChoice> choose)
        {
            DialogueManager instance = DialogueManager.Instance;
            if (conversation == null || instance == null || choose == null) return false;
            Unsubscribe();
            manager = instance;
            pending = choose;
            lastChoice = -1;
            if (!string.IsNullOrEmpty(choiceVariable)) manager.SetString(choiceVariable, string.Empty);
            manager.OnChoiceMade.AddListener(HandleChoice);
            manager.OnDialogueEnded.AddListener(HandleEnded);
            manager.StartDialogue(conversation);
            return true;
        }

        /// <summary>Maps a finished conversation to a vendor choice. Public so tests and custom flows can reuse the rules.</summary>
        public InventoryVendorChoice Resolve(string value, int choiceIndex)
        {
            if (!string.IsNullOrEmpty(value))
            {
                if (string.Equals(value, buyValue, StringComparison.OrdinalIgnoreCase)) return InventoryVendorChoice.Buy;
                if (string.Equals(value, sellValue, StringComparison.OrdinalIgnoreCase)) return InventoryVendorChoice.Sell;
                return InventoryVendorChoice.Leave;
            }
            if (useLastChoiceIndex && choiceIndex >= 0)
            {
                if (choiceIndex == buyChoiceIndex) return InventoryVendorChoice.Buy;
                if (choiceIndex == sellChoiceIndex) return InventoryVendorChoice.Sell;
            }
            return InventoryVendorChoice.Leave;
        }

        private void HandleChoice(int index) => lastChoice = index;

        private void HandleEnded()
        {
            string value = manager != null && !string.IsNullOrEmpty(choiceVariable) ? manager.GetString(choiceVariable) : null;
            InventoryVendorChoice choice = Resolve(value, lastChoice);
            Action<InventoryVendorChoice> choose = pending;
            Unsubscribe();
            // QuestForge releases its screen after this event; open the shop a frame later so the two stacks do not overlap.
            if (choose != null && isActiveAndEnabled) StartCoroutine(ChooseNextFrame(choose, choice));
            else choose?.Invoke(choice);
        }

        private static IEnumerator ChooseNextFrame(Action<InventoryVendorChoice> choose, InventoryVendorChoice choice)
        {
            yield return null;
            choose(choice);
        }

        private void Unsubscribe()
        {
            if (manager != null)
            {
                manager.OnChoiceMade.RemoveListener(HandleChoice);
                manager.OnDialogueEnded.RemoveListener(HandleEnded);
            }
            manager = null;
            pending = null;
        }

        private void OnDisable() => Unsubscribe();

#if UNITY_EDITOR
        public void EditorConfigure(DialogueContainerSO dialogue, string variable = "inventory.vendor.choice")
        {
            conversation = dialogue;
            choiceVariable = variable;
        }
#endif
    }
}
#endif
