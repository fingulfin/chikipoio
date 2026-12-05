using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Changes scene the inventory-safe way. Call <see cref="Load"/> from a UnityEvent (a door, a menu button), or turn on
    /// <see cref="loadOnTriggerEnter"/> for a doorway the player walks into. The scene must be in the Build Settings.
    /// </summary>
    [AddComponentMenu("Malbers/Inventory V3/Inventory Scene Transition")]
    public sealed class InventorySceneTransition : MonoBehaviour
    {
        [Tooltip("The scene to load (its name in the Build Settings).")]
        [SerializeField] private string sceneName;
        [SerializeField] private LoadSceneMode mode = LoadSceneMode.Single;
        [Tooltip("Load in the background instead of all at once.")]
        [SerializeField] private bool loadInBackground;
        [Tooltip("Load the scene when the player walks into this object's trigger collider.")]
        [SerializeField] private bool loadOnTriggerEnter;
        [Tooltip("The player's character. Empty uses the character whose status effects are the player's, or else the tag below.")]
        [InventoryShowIf(nameof(loadOnTriggerEnter))]
        [SerializeField] private GameObject player;
        [Tooltip("Used only when the player can't be found another way. Animal Controller characters use \"Animal\", as do other animals, so prefer the player.")]
        [InventoryShowIf(nameof(loadOnTriggerEnter))]
        [InventoryShowIf(nameof(player), InventoryShowWhen.NotSet)]
        [SerializeField] private string playerTag = "Animal";
        [SerializeField] private UnityEvent onLoading = new UnityEvent();

        private bool loading;

        public string SceneName
        {
            get => sceneName;
            set => sceneName = value;
        }

        /// <summary>Loads the configured scene.</summary>
        public void Load() => Load(sceneName);

        /// <summary>Loads a scene by name.</summary>
        public void Load(string target)
        {
            if (loading || string.IsNullOrWhiteSpace(target)) return;
            loading = true;
            onLoading.Invoke();
            if (loadInBackground) InventoryV3Session.LoadSceneAsync(target, mode);
            else InventoryV3Session.LoadScene(target, mode);
            // Additive loads keep this object; let it be used again.
            if (mode == LoadSceneMode.Additive) loading = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            // Characters carry large trigger spheres (targeting, sensing); only a solid collider walking in counts.
            if (!loadOnTriggerEnter || other == null || other.isTrigger) return;
            Transform root = other.transform.root;
            if (root != null && IsPlayer(root)) Load();
        }

        // Other characters (enemies, practice targets, animals) must not use the door.
        private bool IsPlayer(Transform root)
        {
            if (player != null) return root == player.transform.root;
            foreach (InventoryStatusReceiver receiver in InventoryStatusReceiver.All)
                if (receiver != null && receiver.IsPlayer) return root == receiver.transform.root;
            return string.IsNullOrEmpty(playerTag) || root.CompareTag(playerTag);
        }
    }
}
