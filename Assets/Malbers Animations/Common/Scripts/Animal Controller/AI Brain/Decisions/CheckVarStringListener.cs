// Last Change: 11/7/2026 10:06am
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.Controller.AI
{
    using Scriptables;
    using System.Collections.Generic;

    [CreateAssetMenu(menuName = "Malbers Animations/Pluggable AI/Decision/Check String Listener", order = 5)]
    public class CheckVarStringListener : MAIDecision
    {
        public override string DisplayName => "Variables/Check String Listener";

        public enum Affect
        {
            Self,
            CurrentTarget,
            Tag, 
            TransformHook,
            GameObjectHook, 
            RuntimeGameObjectSet
        }

        public enum ComponentPlace
        {
            SameHierarchy,
            Parent,
            Children
        }

        [Space]
        [Tooltip("Check the Variable Listener ID Value, when this value is Zero, the ID is ignored")]
        public IntReference ListenerID = 0;
        /// <summary>Range for Looking forward and Finding something</summary>
        [Space, Tooltip("Find the VarListener component on:\n\n" +
            "-Self: \nCheck on the Animal Gameobject using the Brain\n" +
            "-Target: \ncurrent AI Target\n" +
            "-Tag: \nAll the gameobjects using a Malbers Tag\n" +
            "-Transform Hook: \na in a Transform Hook\n" +
            "-GameObject Hook: \na in a GameObject Hook\n" +
            "-Runtime GameObject Set: \na in all the GameObject in a Runtime Set")]
        public Affect checkOn = Affect.Self;
        
        [Tooltip("Check if the Var Listener component its placed on:\n\n" +
            "-SameHierarchy: \nsame hierarchy level as the gameobject(s) in the [CheckOn] Option\n" +
            "-Parent: \nany of the parents of the gameobject(s) in the [CheckOn] Option\n" +
            "-Children: \nany of the children of the gameobject(s) in the [CheckOn] Option")]
        public ComponentPlace PlacedOn = ComponentPlace.SameHierarchy;
        [Hide("checkOn",  (int)Affect.Tag)] public Tag tag;
        [Hide("checkOn", (int) Affect.TransformHook)] public TransformVar Transform;
        [Hide("checkOn", (int)Affect.GameObjectHook)] public GameObjectVar GameObject;
        [Hide("checkOn", (int)Affect.RuntimeGameObjectSet)] public RuntimeGameObjects GameObjectSet;

        [Tooltip("Values to compare with the Listener. If any of the values match then it will return true"),NonReorderable]
        public StringReference[] value;

        public bool debug = false;

        //MWC: Per-agent runtime state. Lives on the brain (not this shared SO) so each AI caches its own listeners.
        private class ListenerState : BrainState
        {
            public Component[] Listeners;   //StringVarListener components found for this agent on PrepareDecision
        }

        public override void PrepareDecision(MAnimalBrain brain, int Index)
        {
            brain.DecisionState<ListenerState>(Index, this).Listeners = null; //MWC: reset per activation (typed state persists across re-entries)

            var objectives = GetObjective(brain);

            if (objectives == null)
            {
                if (debug) Debug.LogWarning("Check Var Listener Objectives is Null, Please check your Decisions", this);
                return;
            }

            //MWC — gather the listeners of EVERY objective (each loop overwrote the previous ones; one null objective dropped all)
            var all = new System.Collections.Generic.List<Component>();

            foreach (var target in objectives)
            {
                if (target == null)
                {
                    if (debug) Debug.LogWarning($"Check Var Listener Checking on [{checkOn}]. Objective is Null", this);
                    continue;
                }
                all.AddRange(GetComponents<StringVarListener>(target.gameObject));
            }

            //MWC: assign directly (not AddComponents) — the typed state persists across re-entries, so appending would accumulate stale listeners
            brain.DecisionState<ListenerState>(Index, this).Listeners = all.Count > 0 ? all.ToArray() : null;
        }

        private Transform[] GetObjective(MAnimalBrain brain)
        {
            switch (checkOn)
            {
                case Affect.Self:
                    return new Transform[1] { brain.Animal.transform };
                case Affect.CurrentTarget:
                    return new Transform[1] { brain.Target };
                case Affect.Tag:
                    if (tag != null)
                    {
                        var TArray = new List<Transform>(tag.gameObjects.Count);
                        foreach (var go in tag.gameObjects) if (go != null) TArray.Add(go.transform);
                        return TArray.ToArray();
                    }
                        return null;
                case Affect.TransformHook:
                    {
                        if (Transform == null || Transform.Value == null) return null;
                        return new Transform[1] { Transform.Value };
                    }
                case Affect.GameObjectHook:
                    if (!GameObject.Value.IsPrefab())
                        return new Transform[1] { GameObject.Value.transform };
                    else
                    {
                        Debug.LogWarning("The GameObject Hook is a Prefab. Is not in the scene.", GameObject.Value);

                        return null;
                    }
                case Affect.RuntimeGameObjectSet:
                    var TGOS = new List<Transform>();
                    foreach (var t in GameObjectSet.Items) TGOS.Add(t.transform);
                    return TGOS.ToArray();
                default:
                    return null;
            }
        }

        private TVarListener[] GetComponents<TVarListener>(GameObject gameObject)
            where TVarListener : VarListener
        {
            TVarListener[] list;

            switch (PlacedOn)
            {
                case ComponentPlace.Children:
                    list = gameObject.GetComponentsInChildren<TVarListener>();
                    break;
                case ComponentPlace.Parent:
                    list = gameObject.GetComponentsInParent<TVarListener>();
                    break;
                case ComponentPlace.SameHierarchy:
                    list = gameObject.GetComponents<TVarListener>();
                    break;
                default:
                    list = gameObject.GetComponents<TVarListener>();
                    break;
            }

            list = list.ToList().FindAll(x => ListenerID.Value == 0 || x.ID == ListenerID.Value).ToArray();

            return list;
        }

        public override bool Decide(MAnimalBrain brain, int Index)
        {
            var listeners = brain.DecisionState<ListenerState>(Index, this).Listeners;

            if (listeners == null || listeners.Length == 0) return false;

            //MWC — true when ANY listener matches any value (only the last listener decided before)
            foreach (var varListener in listeners)
            {
                if (varListener is StringVarListener LB)
                {
                    for (int i = 0; i < value.Length; i++)
                        if (LB.Value == value[i]) return true;
                }
            }
            return false;
        }
    }
}