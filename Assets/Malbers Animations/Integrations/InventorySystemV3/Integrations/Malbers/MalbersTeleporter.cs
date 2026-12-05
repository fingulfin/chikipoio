using MalbersAnimations.Controller;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Teleports Malbers animals with their own <c>TeleportRot</c>, so the camera, states and platforms follow. Registered
    /// on its own: the Teleport action needs no setup.
    /// </summary>
    public sealed class MalbersTeleporter : IInventoryTeleporter
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => InventoryTeleport.Register(new MalbersTeleporter());

        public bool TryTeleport(GameObject character, Transform destination)
        {
            MAnimal animal = character != null ? character.GetComponentInParent<MAnimal>() : null;
            if (animal == null) return false;
            animal.TeleportRot(destination);
            return true;
        }
    }
}
