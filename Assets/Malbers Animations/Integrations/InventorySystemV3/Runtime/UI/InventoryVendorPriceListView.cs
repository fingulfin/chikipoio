using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryVendorPriceListView : MonoBehaviour
    {
        [SerializeField] private Button buttonTemplate;
        [SerializeField] private List<Button> buttonPool = new List<Button>();
        [SerializeField] private Color normalColor = new Color32(4, 9, 14, 255);
        [SerializeField] private Color selectedColor = new Color32(126, 74, 16, 255);

        private readonly List<Action> callbacks = new List<Action>();

        /// <param name="unitPrice">The price of one item as charged (the vendor's quote). Null shows the listed price.</param>
        public void Bind(InventoryVendorEntryDefinition entry, InventoryCurrencyLedger wallet,
            string selectedCurrencyId, Action<string> onSelected, Func<InventoryCurrencyPrice, long> unitPrice = null)
        {
            ClearListeners();
            int count = entry?.Prices?.Count ?? 0;
            EnsurePool(count);
            for (int i = 0; i < buttonPool.Count; i++)
            {
                Button button = buttonPool[i];
                bool visible = i < count;
                button.gameObject.SetActive(visible);
                if (!visible) continue;
                InventoryCurrencyPrice price = entry.Prices[i];
                Text label = button.GetComponentInChildren<Text>(true);
                long amount = unitPrice != null ? unitPrice(price) : price.Amount;
                if (label != null) label.text = $"{amount:N0} {price.Currency.DisplayName}";
                button.interactable = wallet != null && wallet.GetBalance(price.Currency.CurrencyId) >= amount;
                if (button.targetGraphic != null)
                    button.targetGraphic.color = price.Currency.CurrencyId == selectedCurrencyId ? selectedColor : normalColor;
                string currencyId = price.Currency.CurrencyId;
                Action callback = () => onSelected?.Invoke(currencyId);
                callbacks.Add(callback);
                button.onClick.AddListener(() => callback());
            }
        }

        private void EnsurePool(int count)
        {
            buttonPool.RemoveAll(button => button == null);
            while (buttonPool.Count < count && buttonTemplate != null)
            {
                Button clone = Instantiate(buttonTemplate, transform, false);
                clone.name = $"Currency Price {buttonPool.Count + 1}";
                buttonPool.Add(clone);
            }
        }

        private void ClearListeners()
        {
            foreach (Button button in buttonPool) if (button != null) button.onClick.RemoveAllListeners();
            callbacks.Clear();
        }

        private void OnDestroy() => ClearListeners();

#if UNITY_EDITOR
        public void EditorConfigure(Button template, IEnumerable<Button> initialPool)
        {
            buttonTemplate = template;
            buttonPool = initialPool != null ? new List<Button>(initialPool) : new List<Button>();
        }
#endif
    }
}
