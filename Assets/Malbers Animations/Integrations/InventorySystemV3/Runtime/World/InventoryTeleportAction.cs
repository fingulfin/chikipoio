using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that teleports the player to a Teleport Point in the loaded scenes (a recall stone takes you Home).
    /// Refused, and not used up, when that point isn't in this area.
    /// </summary>
    [CreateAssetMenu(fileName = "Teleport", menuName = "Malbers/Inventory V3/Actions/Teleport", order = 68)]
    public sealed class InventoryTeleportAction : InventoryItemAction
    {
        [Tooltip("The Teleport Point's ID (pick it from the list in the inspector).")]
        [SerializeField] private string pointId;
        [Tooltip("Shown when the point isn't loaded (the Helper fills it in).")]
        [SerializeField] private string pointName = "Home";

        public string PointId => pointId;
        public string PointName => pointName;

        public override string Description => string.IsNullOrWhiteSpace(pointId)
            ? InventoryLocalization.Get("inventory-v3.action.teleport.none", "Teleports (choose a Teleport Point).")
            : InventoryLocalization.Format("inventory-v3.action.teleport", "Teleports to {0}.", pointName);

        public override string SetupProblem => string.IsNullOrWhiteSpace(pointId) ? "Choose a Teleport Point." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (string.IsNullOrWhiteSpace(pointId)) { reason = "Choose a Teleport Point."; return false; }
            if (InventoryTeleportPoint.Find(pointId) == null)
            {
                reason = InventoryLocalization.Format("inventory-v3.action.teleport.nowhere", "Nowhere to go from here: there's no {0} point in this area", pointName);
                return false;
            }
            GameObject player = Player(context);
            if (player == null) { reason = "There's no player to teleport."; return false; }
            if (InventoryTeleport.IsCoolingDown(player)) { reason = InventoryLocalization.Get("inventory-v3.action.teleport.wait", "You've only just arrived: wait a moment"); return false; }
            reason = string.Empty;
            return true;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            InventoryTeleportPoint point = InventoryTeleportPoint.Find(pointId);
            if (point != null && InventoryTeleport.Move(Player(context), point.transform))
                context.Outcome.AddReward(InventoryLocalization.Format("inventory-v3.action.teleport.done", "Teleported to {0}", point.DisplayName));
        }

        private static GameObject Player(in InventoryItemActionContext context)
        {
            Transform player = InventoryLootRuntime.PlayerTransform;
            if (player != null && player.GetComponent<Camera>() == null) return player.gameObject;
            return context.Actor;
        }

#if UNITY_EDITOR
        public void EditorSet(string id, string title)
        {
            pointId = id;
            pointName = title;
        }
#endif
    }
}
