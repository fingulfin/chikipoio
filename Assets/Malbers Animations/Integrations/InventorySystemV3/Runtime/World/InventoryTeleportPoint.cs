using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A place items can teleport the player to (a recall stone's Home). Its ID is permanent, so renaming or moving the
    /// object is safe. The player arrives here facing the blue arrow.
    /// </summary>
    [AddComponentMenu("Malbers Animations/Inventory V3/Teleport Point")]
    [InventoryDescription("A place items can teleport the player to (a recall stone takes you Home)")]
    public sealed class InventoryTeleportPoint : MonoBehaviour
    {
        [SerializeField] private string pointId;
        [SerializeField] private string displayName = "Home";

        private static readonly List<InventoryTeleportPoint> active = new List<InventoryTeleportPoint>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active.Clear();

        public string PointId => pointId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        /// <summary>Teleport points in the loaded scenes.</summary>
        public static IReadOnlyList<InventoryTeleportPoint> Active => active;

        public static InventoryTeleportPoint Find(string id) =>
            string.IsNullOrWhiteSpace(id) ? null : active.FirstOrDefault(point => point != null && point.pointId == id);

        private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        private void OnDisable() => active.Remove(this);

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(pointId)) pointId = Guid.NewGuid().ToString("N");
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.25f, 0.9f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.05f, 0.5f);
            Gizmos.color = new Color(0.4f, 0.7f, 1f, 1f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, transform.position + Vector3.up * 0.5f + transform.forward);
        }

#if UNITY_EDITOR
        public void EditorConfigure(string id, string title)
        {
            pointId = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id;
            displayName = title;
        }
#endif
    }

    /// <summary>Moves a character somewhere else. The Malbers integration adds one for Malbers animals.</summary>
    public interface IInventoryTeleporter
    {
        /// <summary>True when this teleporter handled <paramref name="character"/> (it moved it, or knows it can't).</summary>
        bool TryTeleport(GameObject character, Transform destination);
    }

    /// <summary>Teleports the player: registered teleporters first (Malbers), else a CharacterController or Rigidbody aware move.</summary>
    public static class InventoryTeleport
    {
        /// <summary>Frames after a teleport in which another is refused (Malbers ignores a second one this soon).</summary>
        public const int CooldownFrames = 8;

        private static readonly List<IInventoryTeleporter> teleporters = new List<IInventoryTeleporter>();
        private static readonly Dictionary<int, int> lastFrame = new Dictionary<int, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => lastFrame.Clear();

        public static void Register(IInventoryTeleporter teleporter)
        {
            if (teleporter != null && teleporters.All(value => value.GetType() != teleporter.GetType())) teleporters.Add(teleporter);
        }

        /// <summary>True when <paramref name="character"/> was teleported a moment ago and can't be again yet.</summary>
        public static bool IsCoolingDown(GameObject character) =>
            character != null && lastFrame.TryGetValue(character.GetEntityId().GetHashCode(), out int frame) && Time.frameCount - frame < CooldownFrames;

        public static bool Move(GameObject character, Transform destination)
        {
            if (character == null || destination == null || IsCoolingDown(character)) return false;
            bool moved = false;
            foreach (IInventoryTeleporter teleporter in teleporters)
                if (teleporter.TryTeleport(character, destination)) { moved = true; break; }
            if (!moved)
            {
                var controller = character.GetComponent<CharacterController>();
                bool wasEnabled = controller != null && controller.enabled;
                if (controller != null) controller.enabled = false;
                var body = character.GetComponent<Rigidbody>();
                if (body != null) { body.position = destination.position; body.rotation = destination.rotation; body.linearVelocity = Vector3.zero; }
                character.transform.SetPositionAndRotation(destination.position, destination.rotation);
                if (controller != null) controller.enabled = wasEnabled;
            }
            lastFrame[character.GetEntityId().GetHashCode()] = Time.frameCount;
            return true;
        }
    }
}
