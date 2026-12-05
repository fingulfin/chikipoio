// Last Change: 11/7/2026 10:06am
using UnityEngine;

namespace MalbersAnimations.Controller.AI
{
    [CreateAssetMenu(menuName = "Malbers Animations/Pluggable AI/Decision/Check State", order = 1)]
    public class CheckStateDecision : MAIDecision
    {
        public override string DisplayName => "Animal/Check State";

        [Space, Tooltip("Check the Decision on the Animal(Self) or the Target(Target)")]
        public Affected check = Affected.Self;
        public StateID StateID;
        [Tooltip("Check if the State is Entering or Exiting")]
        public EEnterExit when = EEnterExit.Enter;

        public override bool Decide(MAnimalBrain brain,int index)
        {
            switch (check)
            {
                case Affected.Self:
                    return CheckState(brain.Animal);
                case Affected.Target:
                    return brain.TargetAnimal != null && CheckState(brain.TargetAnimal);
                default:
                    return false;
            }
        }

        private bool CheckState(MAnimal animal)
        {
            switch (when)
            {
                case EEnterExit.Enter:
                    return animal.ActiveStateID == StateID.ID;
                case EEnterExit.Exit:
                    return animal.LastState != null && animal.LastState.ID == StateID.ID; //MWC — no Last State before the first change
                default:
                    return false;
            }
        }
    }
}