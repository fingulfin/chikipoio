// Last Change: 11/7/2026 10:06am
using UnityEngine;
namespace MalbersAnimations.Controller.AI
{
    [CreateAssetMenu(menuName = "Malbers Animations/Pluggable AI/Tasks/Chance Task")]
    public class ChanceTask : MTask
    {
        public override string DisplayName => "General/Chance";
        private static readonly int ChanceKey = "ChanceTask".GetHashCode();

        [Range(0, 1), Tooltip("Chance this Task can execute another Task when the AI State start")]
        public float Chance = 1;

        [Tooltip("Task to execute if the chance succeded")]
        public MTask Task;

        [Tooltip("Task to execute if the chance failed")]
        public MTask TaskFailed;

        //MWC: Per-agent runtime state. Lives on the brain (not this shared SO) so each AI keeps its own roll result.
        private class ChanceState : BrainState
        {
            public bool CanExecute;     //True if the chance roll succeeded (run Task); false runs TaskFailed
        }

        public override void StartTask(MAnimalBrain brain, int index)
        {
            var RandomChance = UnityEngine.Random.Range(0f, 1f);

            var canExecute = Chance >= RandomChance;

            //Store the Result in this Task's runtime state on the Brain
            brain.TaskState<ChanceState>(index).CanExecute = canExecute;

            if (brain.debug)
                Debug.Log($"<B><color=orange>[{brain.Animal.name}]</color> → Probability to execute <B>[{(Task != null ? Task.name : "None")}]</B>. Value:<B>[{RandomChance:F2}]</B> >= Limit:<B>[{Chance:F2}] ?</B>. Result: <color=green>[{canExecute}]</color></B>");

            var selected = Selected(brain, index);

            //MWC — an empty branch (usually Failed) never called TaskDone, so a 50% Chance blocked every
            //'Wait for Previous Task' / 'Wait All Tasks' after it half of the time
            if (selected != null) selected.StartTask(brain, index);
            else brain.TaskDone(index);
        }

        /// <summary>The Task picked by the chance roll for this brain (null when that branch is empty)</summary>
        private MTask Selected(MAnimalBrain brain, int index)
        {
            //MWC — explicit '!= null': '?.' skips Unity's fake-null on a missing asset reference
            var task = brain.TaskState<ChanceState>(index).CanExecute ? Task : TaskFailed;
            return task != null ? task : null;
        }

        public override void UpdateTask(MAnimalBrain brain, int index)
        {
            var selected = Selected(brain, index); //MWC — a null Task threw on every update
            if (selected != null) selected.UpdateTask(brain, index);
        }

        public override void ExitAIState(MAnimalBrain brain, int index)
        {
            var selected = Selected(brain, index);
            if (selected != null) selected.ExitAIState(brain, index);
            else base.ExitAIState(brain, index);
        }

        //MWC — forward the events, a wrapped Patrol / Move task never received its arrivals
        public override void OnTargetArrived(MAnimalBrain brain, Transform target, int index) => Selected(brain, index)?.OnTargetArrived(brain, target, index);
        public override void OnPositionArrived(MAnimalBrain brain, Vector3 position, int index) => Selected(brain, index)?.OnPositionArrived(brain, position, index);
        public override void OnAnimalStateEnter(MAnimalBrain brain, State state, int index) => Selected(brain, index)?.OnAnimalStateEnter(brain, state, index);
        public override void OnAnimalStateExit(MAnimalBrain brain, State state, int index) => Selected(brain, index)?.OnAnimalStateExit(brain, state, index);
        public override void OnAnimalStanceChange(MAnimalBrain brain, int stance, int index) => Selected(brain, index)?.OnAnimalStanceChange(brain, stance, index);
        public override void OnAnimalModeStart(MAnimalBrain brain, Mode mode, int index) => Selected(brain, index)?.OnAnimalModeStart(brain, mode, index);
        public override void OnAnimalModeEnd(MAnimalBrain brain, Mode mode, int index) => Selected(brain, index)?.OnAnimalModeEnd(brain, mode, index);

        void Reset() { Description = "Gives a Percent Chance to execute another task"; }
    }


#if UNITY_EDITOR
    [UnityEditor.CustomEditor(typeof(ChanceTask))]
    public class ChanceTaskEditor : UnityEditor.Editor
    {
        UnityEditor.SerializedProperty Description, MessageID, Task, Chance, WaitForPreviousTask, TaskFailed;

        private void OnEnable()
        {
            WaitForPreviousTask = serializedObject.FindProperty("WaitForPreviousTask");
            Description = serializedObject.FindProperty("Description");
            MessageID = serializedObject.FindProperty("MessageID");
            Chance = serializedObject.FindProperty("Chance");
            Task = serializedObject.FindProperty("Task");
            TaskFailed = serializedObject.FindProperty("TaskFailed");

        }
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            UnityEditor.EditorGUILayout.PropertyField(Description);
            UnityEditor.EditorGUILayout.PropertyField(MessageID);
            UnityEditor.EditorGUILayout.PropertyField(WaitForPreviousTask);
            UnityEditor.EditorGUILayout.Space();

            UnityEditor.EditorGUILayout.PropertyField(Chance);
            // UnityEditor.EditorGUILayout.PropertyField(Task);

            using (new GUILayout.VerticalScope(UnityEditor.EditorStyles.helpBox))
            {
                UnityEditor.EditorGUI.indentLevel++;
                MTools.DrawScriptableObject(Task, true, false, "Task");
                MTools.DrawScriptableObject(TaskFailed, true, false, "Failed");
                UnityEditor.EditorGUI.indentLevel--;
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
#endif
}
