using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName = "Inventory Currency", menuName = "Malbers/Inventory V3/Currency")]
    public sealed class InventoryCurrencyDefinition : ScriptableObject
    {
        [SerializeField] private string currencyId;
        [SerializeField] private string displayName = "Currency";
        [SerializeField] private Sprite icon;
        [SerializeField, Min(0)] private long maximumBalance;
        [SerializeField, Min(0.0001f)] private float goldExchangeRate = 1f;

        public string CurrencyId => currencyId;
        public string DisplayName => displayName;
        public Sprite Icon => icon;
        public long MaximumBalance => maximumBalance;
        public float GoldExchangeRate => Mathf.Max(0.0001f, goldExchangeRate);

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(currencyId)) currencyId = System.Guid.NewGuid().ToString("N");
            maximumBalance = System.Math.Max(0, maximumBalance);
            goldExchangeRate = Mathf.Max(0.0001f, goldExchangeRate);
        }

#if UNITY_EDITOR
        public void EditorSetData(string id, string name, Sprite currencyIcon, long cap, float exchangeRate)
        {
            currencyId = id;
            displayName = name;
            icon = currencyIcon;
            maximumBalance = System.Math.Max(0, cap);
            goldExchangeRate = Mathf.Max(0.0001f, exchangeRate);
        }
#endif
    }
}
