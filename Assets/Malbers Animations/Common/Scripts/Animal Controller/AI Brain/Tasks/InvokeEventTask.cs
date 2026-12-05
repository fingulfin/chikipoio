// Last Change: 11/7/2026 10:06am
using MalbersAnimations.Events;
using UnityEngine;

namespace MalbersAnimations.Controller.AI
{
    [CreateAssetMenu(menuName = "Malbers Animations/Pluggable AI/Tasks/Invoke Event")]
    public class InvokeEventTask : MTask
    {
        public override string DisplayName => "General/Invoke Event";

        [Space, Tooltip("Send the Animal as the Event Parameter or the Target")]
        public Affected send = Affected.Self;
        public GameObjectEvent Raise = new();
        public GameObjectEvent OnExitTask = new();

        public override void StartTask(MAnimalBrain brain, int index)
        {
            brain.TaskDone(index);
            switch (send)
            {
                case Affected.Self:
                    Raise.Invoke(brain.Animal.gameObject);
                    break;
                case Affected.Target:
                    if (brain.Target != null) Raise.Invoke(brain.Target.gameObject); //MWC — threw with no Target
                    break;
                default:
                    break;
            }
           
        }

        public override void ExitAIState(MAnimalBrain brain, int index)
        {
            switch (send)
            {
                case Affected.Self:
                    OnExitTask.Invoke(brain.Animal.gameObject);
                    break;
                case Affected.Target:
                    //MWC — threw when the Target was cleared (e.g. it died); the exception aborted StartNewState
                    //and left the Brain stuck in the old AI State
                    if (brain.Target != null) OnExitTask.Invoke(brain.Target.gameObject);
                    break;
                default:
                    break;
            } 
        }

        void Reset() { Description = "Raise the Event when the Task start. Use this only for Scriptable Assets."; }
    }
}
