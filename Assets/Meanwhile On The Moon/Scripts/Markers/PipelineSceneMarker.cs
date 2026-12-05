using UnityEngine;

namespace MeanwhileOnTheMoon.StylizedRocksPack
{
    public class PipelineSceneMarker : MonoBehaviour
    {
        public enum SupportedPipeline
        {
            BuiltIn,
            URP
        }

        [SerializeField]
        private SupportedPipeline expectedPipeline = SupportedPipeline.BuiltIn;

        public SupportedPipeline ExpectedPipeline => expectedPipeline;
    }
}