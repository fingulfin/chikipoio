using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryDialogueController : MonoBehaviour
    {
        [SerializeField] private Text speakerText;
        [SerializeField] private Text dialogueText;
        [SerializeField] private Button advanceButton;
        [SerializeField] private string speaker = "MERCHANT";
        [SerializeField, TextArea(2, 5)] private string[] lines;
        [SerializeField, Min(0.001f)] private float characterDelay = 0.02f;
        [SerializeField] private UnityEvent onDialogueStarted = new UnityEvent();
        [SerializeField] private UnityEvent onDialogueCompleted = new UnityEvent();

        private Coroutine typing;
        private int lineIndex;
        private bool lineComplete;

        private void OnEnable()
        {
            if (advanceButton != null) advanceButton.onClick.AddListener(Advance);
        }

        public string Speaker => speaker;
        public bool LineComplete => lineComplete;
        public int LineIndex => lineIndex;
        public int LineCount => lines != null ? lines.Length : 0;
        public bool OnLastLine => lines == null || lineIndex >= lines.Length - 1;

        /// <summary>Points the dialogue at a production UI panel's speaker, body, and advance control.</summary>
        public void ConfigureViews(Text speakerLabel, Text body, Button advance)
        {
            if (advanceButton != null && isActiveAndEnabled) advanceButton.onClick.RemoveListener(Advance);
            speakerText = speakerLabel;
            dialogueText = body;
            advanceButton = advance;
            if (advanceButton != null && isActiveAndEnabled) advanceButton.onClick.AddListener(Advance);
        }

        public void StartDialogue()
        {
            StopTyping();
            lineIndex = 0;
            if (speakerText != null) speakerText.text = speaker;
            onDialogueStarted.Invoke();
            ShowCurrentLine();
        }

        public void SetSpeaker(string displayName)
        {
            speaker = string.IsNullOrWhiteSpace(displayName) ? "MERCHANT" : displayName.ToUpperInvariant();
            if (speakerText != null) speakerText.text = speaker;
        }

        public void Advance()
        {
            if (lines == null || lines.Length == 0)
            {
                return;
            }

            if (!lineComplete)
            {
                StopTyping();
                if (dialogueText != null) dialogueText.text = lines[lineIndex];
                lineComplete = true;
                return;
            }

            if (++lineIndex >= lines.Length)
            {
                lineIndex = lines.Length - 1;
                onDialogueCompleted.Invoke();
                return;
            }

            ShowCurrentLine();
        }

        private void ShowCurrentLine()
        {
            if (dialogueText == null || lines == null || lines.Length == 0)
            {
                return;
            }

            lineComplete = false;
            typing = StartCoroutine(TypeLine(lines[lineIndex]));
        }

        private IEnumerator TypeLine(string line)
        {
            dialogueText.text = string.Empty;
            var wait = new WaitForSecondsRealtime(characterDelay);
            foreach (char character in line)
            {
                dialogueText.text += character;
                yield return wait;
            }

            lineComplete = true;
            typing = null;
        }

        private void StopTyping()
        {
            if (typing != null)
            {
                StopCoroutine(typing);
                typing = null;
            }
        }

        private void OnDisable()
        {
            StopTyping();
            if (advanceButton != null) advanceButton.onClick.RemoveListener(Advance);
        }

#if UNITY_EDITOR
        public void EditorConfigure(Text speakerLabel, Text body, Button advance, string speakerName, string[] dialogueLines)
        {
            speakerText = speakerLabel;
            dialogueText = body;
            advanceButton = advance;
            speaker = speakerName;
            lines = dialogueLines;
        }
#endif
    }
}
