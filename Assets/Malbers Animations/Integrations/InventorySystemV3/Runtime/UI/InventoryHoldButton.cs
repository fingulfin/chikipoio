using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Time-based progress for a hold-to-confirm control. Pure, so it can be driven by any clock.</summary>
    public sealed class InventoryHoldProgress
    {
        private float startedAt = -1f;

        public InventoryHoldProgress(float duration)
        {
            Duration = duration;
        }

        /// <summary>Seconds the hold must last. Zero or less completes on the first tick.</summary>
        public float Duration { get; set; }
        public bool IsHolding => startedAt >= 0f;
        public float Progress { get; private set; }

        public void Begin(float now)
        {
            startedAt = now;
            Progress = 0f;
        }

        public void Cancel()
        {
            startedAt = -1f;
            Progress = 0f;
        }

        /// <summary>Advances progress. Returns true exactly once, on the tick the hold completes.</summary>
        public bool Tick(float now)
        {
            if (!IsHolding) return false;
            Progress = Duration <= 0f ? 1f : Mathf.Clamp01((now - startedAt) / Duration);
            if (Progress < 1f) return false;
            startedAt = -1f;
            return true;
        }
    }

    /// <summary>
    /// A button that confirms only after being held for <see cref="Duration"/> seconds, so an accidental press never
    /// spends materials. Pointer input holds it directly; keyboard and gamepad callers use <see cref="BeginHold"/> and
    /// <see cref="CancelHold"/>. A horizontally filled image shows progress; releasing early resets it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryHoldButton : Selectable, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField, Min(0f)] private float duration = 0.9f;
        [Tooltip("Filled image (Horizontal fill) drawn over the button while holding.")]
        [SerializeField] private Image fill;
        [SerializeField] private UnityEvent onHoldCompleted = new UnityEvent();

        private InventoryHoldProgress hold;

        public event Action HoldCompleted;
        public float Duration { get => duration; set { duration = Mathf.Max(0f, value); Hold.Duration = duration; } }
        public bool IsHolding => Hold.IsHolding;
        public float Progress => Hold.Progress;
        public UnityEvent OnHoldCompleted => onHoldCompleted;
        private InventoryHoldProgress Hold => hold ?? (hold = new InventoryHoldProgress(duration));

        public void Configure(Image fillImage, float seconds)
        {
            fill = fillImage;
            Duration = seconds;
            ShowProgress(0f);
        }

        public void BeginHold()
        {
            if (!IsActive() || !IsInteractable()) return;
            Hold.Begin(Time.unscaledTime);
            ShowProgress(0f);
        }

        public void CancelHold()
        {
            Hold.Cancel();
            ShowProgress(0f);
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (eventData.button == PointerEventData.InputButton.Left) BeginHold();
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (IsHolding) CancelHold();
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            if (IsHolding) CancelHold();
        }

        protected override void OnDisable()
        {
            CancelHold();
            base.OnDisable();
        }

        private void Update()
        {
            if (!IsHolding) return;
            if (!IsInteractable())
            {
                CancelHold();
                return;
            }

            bool completed = Hold.Tick(Time.unscaledTime);
            ShowProgress(completed ? 1f : Hold.Progress);
            if (!completed) return;
            ShowProgress(0f);
            HoldCompleted?.Invoke();
            onHoldCompleted.Invoke();
        }

        private void ShowProgress(float value)
        {
            if (fill == null) return;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = value;
            fill.enabled = value > 0f;
        }
    }
}
