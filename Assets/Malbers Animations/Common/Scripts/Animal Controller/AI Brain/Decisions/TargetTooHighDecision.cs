// Last Change: 11/7/2026 10:06am
using UnityEngine;

namespace MalbersAnimations.Controller.AI
{
    [CreateAssetMenu(menuName = "Malbers Animations/Pluggable AI/Decision/Is Target too High",order = -100)]
    public class TargetTooHighDecision : MAIDecision
    {
        public override string DisplayName => "Movement/Is Target too High";

        public override bool Decide(MAnimalBrain brain, int index)
        {
            //MWC — threw with any other IAIControl (A*), which has no TargetTooHigh
            return brain.AIControl.Target != null && brain.AIControl is MAnimalAIControl ai && ai.TargetTooHigh;
        }
    }
}