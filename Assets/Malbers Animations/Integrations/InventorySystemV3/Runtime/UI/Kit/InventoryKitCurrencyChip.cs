using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>A currency chip: coin icon, balance in tabular figures, and an optional signed change.</summary>
    [InventoryDescription("Currency chip: coin, amount and change", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitCurrencyChip : MonoBehaviour, IInventoryThemeable
    {
        public Image coin;
        public TMP_Text amount;
        public TMP_Text delta;
        public InventoryUITheme theme;

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public void Bind(InventoryCurrencyDefinition currency, long balance, long change = 0)
        {
            if (coin != null)
            {
                Sprite icon = currency != null ? currency.Icon : null;
                coin.sprite = icon != null ? icon : InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondFilled);
                InventoryUIKit.SetColor(coin, icon != null ? Color.white : P.Accent(theme));
            }
            if (amount != null) amount.text = balance.ToString("N0");
            if (delta != null)
            {
                delta.gameObject.SetActive(change != 0);
                if (change != 0)
                {
                    delta.text = (change > 0 ? "+" : "-") + System.Math.Abs(change).ToString("N0");
                    InventoryUIKit.SetColor(delta, change > 0 ? P.Gain(theme) : P.Loss(theme));
                }
            }
        }
    }
}
