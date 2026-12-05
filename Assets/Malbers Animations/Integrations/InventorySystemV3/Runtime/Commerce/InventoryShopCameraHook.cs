using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryShopCameraHook : MonoBehaviour
    {
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private Camera shopCamera;
        [InventoryShowIf(nameof(alignPlayer))]
        [SerializeField] private Transform playerRoot;
        [InventoryShowIf(nameof(alignPlayer))]
        [SerializeField] private Transform alignmentTarget;
        [SerializeField] private bool alignPlayer = true;
        [SerializeField] private UnityEvent onShopViewOpened = new UnityEvent();
        [SerializeField] private UnityEvent onShopViewClosed = new UnityEvent();

        private Quaternion previousPlayerRotation;
        private bool hasPreviousRotation;

        public void Open()
        {
            if (playerRoot != null && alignmentTarget != null && alignPlayer)
            {
                previousPlayerRotation = playerRoot.rotation;
                hasPreviousRotation = true;
                Vector3 direction = alignmentTarget.position - playerRoot.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.001f) playerRoot.rotation = Quaternion.LookRotation(direction);
            }
            if (gameplayCamera != null) gameplayCamera.enabled = false;
            if (shopCamera != null) shopCamera.enabled = true;
            onShopViewOpened.Invoke();
        }

        public void Close()
        {
            if (shopCamera != null) shopCamera.enabled = false;
            if (gameplayCamera != null) gameplayCamera.enabled = true;
            if (hasPreviousRotation && playerRoot != null) playerRoot.rotation = previousPlayerRotation;
            hasPreviousRotation = false;
            onShopViewClosed.Invoke();
        }

#if UNITY_EDITOR
        public void EditorConfigure(Camera mainCamera, Camera dedicatedCamera, Transform player, Transform target)
        {
            gameplayCamera = mainCamera;
            shopCamera = dedicatedCamera;
            playerRoot = player;
            alignmentTarget = target;
        }
#endif
    }
}
