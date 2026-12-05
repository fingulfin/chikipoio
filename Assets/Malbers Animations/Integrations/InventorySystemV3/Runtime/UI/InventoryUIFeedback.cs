using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MalbersAnimations.InventorySystem.V3
{
    [InventoryDescription("Small scale pop when a control is hovered or pressed")]
    [DisallowMultipleComponent]
    public sealed class InventoryUIFeedback : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField, Range(1f, 1.2f)] private float emphasisScale = 1.035f;
        [SerializeField, Min(0.03f)] private float duration = 0.12f;

        private Vector3 baseScale;
        private Coroutine transition;

        private void Awake() => baseScale = transform.localScale;
        private void OnDisable()
        {
            if (transition != null) StopCoroutine(transition);
            transform.localScale = baseScale;
        }

        public void OnPointerEnter(PointerEventData eventData) => SetEmphasized(true);
        public void OnPointerExit(PointerEventData eventData) => SetEmphasized(false);
        public void OnSelect(BaseEventData eventData) => SetEmphasized(true);
        public void OnDeselect(BaseEventData eventData) => SetEmphasized(false);

        private void SetEmphasized(bool value)
        {
            if (transition != null) StopCoroutine(transition);
            transition = StartCoroutine(AnimateScale(value ? baseScale * emphasisScale : baseScale));
        }

        private IEnumerator AnimateScale(Vector3 target)
        {
            Vector3 start = transform.localScale;
            float elapsed = InventoryMotion.Reduced() ? duration : 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                transform.localScale = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
            }
            transform.localScale = target;
            transition = null;
        }
    }
}
