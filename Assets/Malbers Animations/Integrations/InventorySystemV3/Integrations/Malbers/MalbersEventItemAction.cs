using MalbersAnimations.Events;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// A use action that raises a Malbers event (MEvent): a key raises "Open Cellar Door", a horn raises "Call Horse". Scene
    /// objects listen to the event as usual. Without an event asset, use the Item Used Listener on the scene object instead.
    /// </summary>
    [CreateAssetMenu(fileName = "Malbers Event", menuName = "Malbers/Inventory V3/Actions/Malbers Event", order = 64)]
    public sealed class MalbersEventItemAction : InventoryItemAction
    {
        public enum Value { None, Int, Float, Bool, User }

        [SerializeField] private MEvent mEvent;
        [Tooltip("What the event carries. User sends the one who used the item (their GameObject).")]
        [SerializeField] private Value value = Value.None;
        [InventoryShowIf(nameof(value), Value.Int)]
        [SerializeField] private int intValue;
        [InventoryShowIf(nameof(value), Value.Float)]
        [SerializeField] private float floatValue;
        [InventoryShowIf(nameof(value), Value.Bool)]
        [SerializeField] private bool boolValue = true;

        public MEvent Event => mEvent;

        public override string Description => mEvent == null
            ? InventoryLocalization.Get("inventory-v3.action.event.none", "Raises a Malbers event (choose one).")
            : InventoryLocalization.Format("inventory-v3.action.event", "Raises {0}.", mEvent.name);

        public override string SetupProblem => mEvent == null ? "Choose the Malbers event to raise." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            reason = mEvent == null ? "Choose the Malbers event to raise." : string.Empty;
            return mEvent != null;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            if (mEvent == null) return;
            switch (value)
            {
                case Value.Int: mEvent.Invoke(intValue); break;
                case Value.Float: mEvent.Invoke(floatValue); break;
                case Value.Bool: mEvent.Invoke(boolValue); break;
                case Value.User: mEvent.Invoke(context.Actor); break;
                default: mEvent.Invoke(); break;
            }
        }

#if UNITY_EDITOR
        public void EditorSet(MEvent evt, Value carried = Value.None, int i = 0, float f = 0f, bool b = true)
        {
            mEvent = evt;
            value = carried;
            intValue = i;
            floatValue = f;
            boolValue = b;
        }
#endif
    }
}
