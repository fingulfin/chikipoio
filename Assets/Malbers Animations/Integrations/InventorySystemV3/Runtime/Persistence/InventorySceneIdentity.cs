using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Gives a scene a permanent ID, so its saved chests, shops and pickups are found again after the scene is renamed
    /// or moved. One-Click Setup adds it; without it the scene's path is used. Put one in each scene.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Inventory Scene Identity")]
    public sealed class InventorySceneIdentity : MonoBehaviour
    {
        [Tooltip("Generated automatically. Change it only to hand one scene's saved state to another scene.")]
        [SerializeField] private string sceneId;

        private static readonly Dictionary<SceneHandle, InventorySceneIdentity> byScene = new Dictionary<SceneHandle, InventorySceneIdentity>();

        public string SceneId => sceneId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => byScene.Clear();

        /// <summary>The ID of a loaded scene, or null when it has no identity.</summary>
        public static string IdFor(Scene scene)
        {
            if (byScene.TryGetValue(scene.handle, out InventorySceneIdentity identity) && identity != null) return identity.sceneId;
            // Registration happens in Awake; also cover identities that have not woken yet (inactive objects).
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                identity = root.GetComponentInChildren<InventorySceneIdentity>(true);
                if (identity != null) return identity.sceneId;
            }
            return null;
        }

        private void Awake()
        {
            if (string.IsNullOrWhiteSpace(sceneId)) sceneId = InventoryPersistentIds.New();
            byScene[gameObject.scene.handle] = this;
        }

        private void OnDestroy()
        {
            if (byScene.TryGetValue(gameObject.scene.handle, out InventorySceneIdentity identity) && identity == this)
                byScene.Remove(gameObject.scene.handle);
        }

#if UNITY_EDITOR
        private void Reset()
        {
            if (InventoryPersistentIds.CanAssignInEditor(this)) sceneId = InventoryPersistentIds.New();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(sceneId) && InventoryPersistentIds.CanAssignInEditor(this)) sceneId = InventoryPersistentIds.New();
        }

        public void EditorSetId(string id) => sceneId = id;
#endif
    }
}
