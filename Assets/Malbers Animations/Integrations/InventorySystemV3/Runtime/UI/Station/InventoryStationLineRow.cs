using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>A non-selectable line in the details pane: an ingredient with a tally, or an output.</summary>
    [InventoryDescription("Ingredient or output line in the station window", PrefabWiring = true)]
    public sealed class InventoryStationLineRow : MonoBehaviour
    {
        public Image icon;
        public TMP_Text title;
        public TMP_Text detail;
        public TMP_Text value;
        public InventoryTallyPill tally;

        /// <summary>The ingredient this row shows, for its tooltip; Item is null on currency rows.</summary>
        [System.NonSerialized] public readonly InventoryTooltipIngredient Ingredient = new InventoryTooltipIngredient();
        /// <summary>The item an output row makes, for its tooltip.</summary>
        [System.NonSerialized] public InventoryItemDefinition Output;
    }
}
