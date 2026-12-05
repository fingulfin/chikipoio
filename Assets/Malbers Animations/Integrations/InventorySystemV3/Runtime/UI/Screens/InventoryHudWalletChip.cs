using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Optional HUD chip that appears when a balance changes, showing the new balance and the change, then fades after a
    /// few seconds. Never takes input.
    /// </summary>
    [InventoryDescription("HUD wallet chip that pops up when the balance changes")]
    [DisallowMultipleComponent]
    public sealed class InventoryHudWalletChip : MonoBehaviour
    {
        [SerializeField] private InventoryCurrencyAccount account;
        [SerializeField] private InventoryKitCurrencyChip chip;
        [SerializeField] private CanvasGroup group;
        [InventoryShowIf(nameof(group))]
        [SerializeField, Min(0.5f)] private float visibleSeconds = 4f;
        [InventoryShowIf(nameof(group))]
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.3f;

        private readonly Dictionary<string, long> balances = new Dictionary<string, long>();
        private float remaining;
        private bool subscribed;

        public bool Showing => remaining > 0f;
        public InventoryKitCurrencyChip Chip => chip;

        public void Configure(InventoryCurrencyAccount currencies, InventoryKitCurrencyChip view, CanvasGroup fade)
        {
            account = currencies;
            chip = view;
            group = fade;
        }

        private void OnEnable()
        {
            if (group != null) group.alpha = 0f;
            TrySubscribe();
        }

        private void OnDisable()
        {
            if (subscribed && account != null && account.Ledger != null) account.Ledger.Changed -= HandleChanged;
            subscribed = false;
        }

        private void TrySubscribe()
        {
            if (subscribed || account == null || account.Ledger == null) return;
            subscribed = true;
            account.Ledger.Changed += HandleChanged;
            Capture();
        }

        private void Capture()
        {
            balances.Clear();
            foreach (InventoryCurrencyDefinition currency in account.Currencies)
                if (currency != null) balances[currency.CurrencyId] = account.Ledger.GetBalance(currency.CurrencyId);
        }

        private void HandleChanged()
        {
            foreach (InventoryCurrencyDefinition currency in account.Currencies)
            {
                if (currency == null) continue;
                long now = account.Ledger.GetBalance(currency.CurrencyId);
                balances.TryGetValue(currency.CurrencyId, out long before);
                if (now == before) continue;
                chip?.Bind(currency, now, now - before);
                remaining = visibleSeconds;
            }
            Capture();
        }

        private void Update()
        {
            if (!subscribed) TrySubscribe();
            if (group == null) return;
            remaining -= Time.unscaledDeltaTime;
            float target = remaining > 0f ? 1f : 0f;
            group.alpha = InventoryMotion.Reduced() ? target : Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / fadeSeconds);
        }
    }
}
