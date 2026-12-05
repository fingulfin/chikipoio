// Last Change: 10/27/2026 1:06pm
namespace MalbersAnimations
{
    /// <summary>  Create a Range with a max and a min int value   </summary>
    [System.Serializable]
    public struct RangedInt
    {
        public int minValue;
        public int maxValue;

        /// <summary> Lower bound of the range </summary>
        public int Min { get => minValue; set => minValue = value; }
        /// <summary> Upper bound of the range </summary>
        public int Max { get => maxValue; set => maxValue = value; }
        /// <summary> Max minus Min </summary>
        public readonly int Difference => maxValue - minValue;

        public RangedInt(int minValue, int maxValue)
        {
            this.minValue = minValue;
            this.maxValue = maxValue;
        }

        /// <summary> Returns a Random Value between Min (included) and Max (excluded) </summary>
        public readonly int RandomValue => UnityEngine.Random.Range(minValue, maxValue);

        /// <summary> Returns a Random Value between Min and Max, both included </summary>
        public readonly int InclusiveRandomValue => UnityEngine.Random.Range(minValue, maxValue + 1);

        /// <summary> Is the value in between the min and max of the IntRange </summary>
        public readonly bool IsInRange(int value) => value >= minValue && value <= maxValue;
    }
}
