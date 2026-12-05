using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryLocalizedText : MonoBehaviour
    {
        [SerializeField] private Text target;
        [SerializeField] private string key;
        [SerializeField, TextArea] private string fallback;

        private void OnEnable()
        {
            InventoryLocalization.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => InventoryLocalization.Changed -= Refresh;

        public void Refresh()
        {
            if (target != null) target.text = InventoryLocalization.Get(key, fallback);
        }

        public string Key => key;
        public string Fallback => fallback;

        /// <summary>Binds a text to a localisation key. Used by builders at edit time and at runtime.</summary>
        public void Configure(Text text, string stableKey, string fallbackText)
        {
            target = text;
            key = stableKey;
            fallback = fallbackText;
            Refresh();
        }

#if UNITY_EDITOR
        public void EditorConfigure(Text text, string stableKey, string fallbackText) => Configure(text, stableKey, fallbackText);
#endif
    }
}
