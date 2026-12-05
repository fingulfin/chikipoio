using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that gives or takes money from the player's wallet: a coin pouch (Give 25 Gold) or a toll token (Take 50
    /// Gold). Taking is refused when the wallet is short, so the item is never used up for nothing.
    /// </summary>
    [CreateAssetMenu(fileName = "Currency", menuName = "Malbers/Inventory V3/Actions/Currency", order = 62)]
    public sealed class InventoryCurrencyAction : InventoryItemAction
    {
        public enum Operation { Give, Take }

        [SerializeField] private InventoryCurrencyDefinition currency;
        [SerializeField] private Operation operation = Operation.Give;
        [SerializeField, Min(1)] private long amount = 25;

        public InventoryCurrencyDefinition Currency => currency;
        public Operation Mode => operation;
        public long Amount => System.Math.Max(1L, amount);

        public override string Description => currency == null
            ? InventoryLocalization.Get("inventory-v3.action.currency.none", "Gives or takes money (choose a currency).")
            : operation == Operation.Give
                ? InventoryLocalization.Format("inventory-v3.action.currency.give", "Gives {0} {1}.", Amount, currency.DisplayName)
                : InventoryLocalization.Format("inventory-v3.action.currency.take", "Takes {0} {1}.", Amount, currency.DisplayName);

        public override string SetupProblem => currency == null ? "Choose a currency." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (currency == null) { reason = "Choose a currency."; return false; }
            InventoryCurrencyLedger ledger = context.Services.Ledger;
            if (ledger == null) { reason = "There's no wallet to use."; return false; }
            long balance = ledger.GetBalance(currency.CurrencyId);
            if (operation == Operation.Take && !ledger.CanAfford(currency.CurrencyId, Amount))
            {
                reason = InventoryLocalization.Format("inventory-v3.action.currency.short", "Not enough {0}: needs {1}, you have {2}",
                    currency.DisplayName, Amount, balance);
                return false;
            }
            if (operation == Operation.Give && currency.MaximumBalance > 0 && balance + Amount > currency.MaximumBalance)
            {
                reason = InventoryLocalization.Format("inventory-v3.action.currency.full", "Your wallet can't hold more {0}", currency.DisplayName);
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            InventoryCurrencyLedger ledger = context.Services.Ledger;
            if (currency == null || ledger == null) return;
            string why = context.Item != null ? context.Item.DisplayName : name;
            bool done = operation == Operation.Give ? ledger.Add(currency.CurrencyId, Amount, why) : ledger.Spend(currency.CurrencyId, Amount, why);
            if (done) context.Outcome.AddReward($"{(operation == Operation.Give ? "+" : "−")}{Amount:N0} {currency.DisplayName}");
        }

#if UNITY_EDITOR
        public void EditorSet(InventoryCurrencyDefinition value, Operation mode, long count)
        {
            currency = value;
            operation = mode;
            amount = System.Math.Max(1L, count);
        }
#endif
    }
}
