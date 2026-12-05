using UnityEngine;

namespace MeanwhileOnTheMoon.StylizedRocksPack
{
    [DisallowMultipleComponent]
    public class VariantMarker : MonoBehaviour
    {
        [Tooltip("Materials cycled by the editor tool.")]
        public Material[] Variants;

        [Tooltip("Renderer material indices to replace.")]
        public int[] MaterialSlots = { 0 };
    }
}