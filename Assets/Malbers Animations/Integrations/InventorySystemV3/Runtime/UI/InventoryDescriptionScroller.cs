using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryDescriptionScroller : MonoBehaviour
    {
        [SerializeField] private Text text;
        [SerializeField] private RectTransform viewport;
        [SerializeField, Min(0f)] private float delay = 1.25f;
        [SerializeField, Min(1f)] private float speed = 24f;

        private string observedText;
        private Vector2 origin;
        private float elapsed;

        private void Awake()
        {
            if (text != null) origin = text.rectTransform.anchoredPosition;
            ResetScroll();
        }

        private void OnEnable() => ResetScroll();
        private void OnDisable() => ResetScroll();

        private void Update()
        {
            if (text == null || viewport == null) return;
            if (text.text != observedText) ResetScroll();
            float overflow = Mathf.Max(0f, text.preferredHeight - viewport.rect.height);
            if (overflow <= 0.5f) return;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed <= delay) return;
            Vector2 position = text.rectTransform.anchoredPosition;
            position.y = Mathf.Min(origin.y + overflow, position.y + speed * Time.unscaledDeltaTime);
            text.rectTransform.anchoredPosition = position;
        }

        public void ResetScroll()
        {
            observedText = text != null ? text.text : string.Empty;
            elapsed = 0f;
            if (text != null) text.rectTransform.anchoredPosition = origin;
        }

#if UNITY_EDITOR
        public void EditorConfigure(Text content, RectTransform clippingViewport)
        {
            text = content;
            viewport = clippingViewport;
        }
#endif
    }
}
