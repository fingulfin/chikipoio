using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryAccessibilityNode : MonoBehaviour, ISelectHandler, IPointerEnterHandler
    {
        [SerializeField] private string semanticId;
        [SerializeField] private Text labelSource;
        [SerializeField, TextArea] private string fallbackLabel;

        public string SemanticId => semanticId;
        public string AccessibleLabel => labelSource != null && !string.IsNullOrWhiteSpace(labelSource.text)
            ? labelSource.text
            : fallbackLabel;

        public void OnSelect(BaseEventData eventData) => InventoryAccessibility.Announce(semanticId, AccessibleLabel);
        public void OnPointerEnter(PointerEventData eventData) => InventoryAccessibility.Announce(semanticId, AccessibleLabel);

        /// <summary>Sets the announced identity and label. Used by builders at edit time and at runtime.</summary>
        public void Configure(string id, Text label, string fallback)
        {
            semanticId = id;
            labelSource = label;
            fallbackLabel = fallback;
        }

#if UNITY_EDITOR
        public void EditorConfigure(string id, Text label, string fallback) => Configure(id, label, fallback);
#endif
    }
}
