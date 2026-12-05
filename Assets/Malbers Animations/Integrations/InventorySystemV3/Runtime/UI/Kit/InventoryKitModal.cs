using TMPro;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>A modal panel with a gold top rule: eyebrow, heading, a body for content, and Cancel and Confirm.</summary>
    [InventoryDescription("Modal shell: heading, message, confirm and cancel", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitModal : MonoBehaviour, IInventoryThemeable
    {
        public RectTransform panel;
        public RectTransform body;
        public TMP_Text eyebrow;
        public TMP_Text heading;
        public TMP_Text message;
        public InventoryKitButton confirm;
        public InventoryKitButton cancel;
        public InventoryUITheme theme;

        public bool IsOpen => gameObject.activeSelf;

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public void Show(string title, string text = null)
        {
            if (heading != null) heading.text = title;
            if (message != null)
            {
                message.gameObject.SetActive(!string.IsNullOrEmpty(text));
                message.text = text;
            }
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
