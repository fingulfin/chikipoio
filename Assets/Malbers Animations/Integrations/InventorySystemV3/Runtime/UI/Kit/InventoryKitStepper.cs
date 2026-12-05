using System;
using TMPro;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>A quantity stepper: minus, value, plus, and Max. Clamps to a range and raises <see cref="Changed"/>.</summary>
    [InventoryDescription("Quantity stepper with minus, plus and max buttons", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitStepper : MonoBehaviour
    {
        public InventoryKitButton minus;
        public InventoryKitButton plus;
        public InventoryKitButton max;
        public TMP_Text value;

        [SerializeField] private int minimum = 1;
        [SerializeField] private int maximum = 1;
        [SerializeField] private int step = 1;
        [SerializeField] private int current = 1;

        public int Value => current;
        public int Minimum => minimum;
        public int Maximum => maximum;
        public event Action<int> Changed;

        private void Awake()
        {
            if (minus != null && minus.button != null) minus.button.onClick.AddListener(() => Set(current - step));
            if (plus != null && plus.button != null) plus.button.onClick.AddListener(() => Set(current + step));
            if (max != null && max.button != null) max.button.onClick.AddListener(() => Set(maximum));
            Refresh();
        }

        public void SetRange(int min, int maxValue, int stepSize = 1)
        {
            minimum = min;
            maximum = Mathf.Max(min, maxValue);
            step = Mathf.Max(1, stepSize);
            Set(current, false);
        }

        public void Set(int amount, bool notify = true)
        {
            int clamped = Mathf.Clamp(amount, minimum, maximum);
            bool changed = clamped != current;
            current = clamped;
            Refresh();
            if (changed && notify) Changed?.Invoke(current);
        }

        private void Refresh()
        {
            if (value != null) value.SetText("{0}", current);
            if (minus != null) minus.Interactable = current > minimum;
            if (plus != null) plus.Interactable = current < maximum;
            if (max != null) max.Interactable = current < maximum;
        }
    }
}
