using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Scene changes. Call <see cref="LoadScene(string, LoadSceneMode)"/> instead of SceneManager.LoadScene, or call
    /// <see cref="PrepareForSceneChange"/> before your own loader. It closes every inventory screen, cancels a drag or
    /// gamepad carry (the item stays where it was), empties the shop cart, and saves straight away, so the next scene
    /// starts from exactly what the player had. The next scene's inventory canvas then loads the player's state and
    /// that scene's own chests, shops and pickups.
    /// </summary>
    public static class InventoryV3Session
    {
        /// <summary>Raised at the start of <see cref="PrepareForSceneChange"/>, before anything closes.</summary>
        public static event Action PreparingForSceneChange;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => PreparingForSceneChange = null;

        /// <summary>Gets the inventory ready to leave the scene and saves. Safe to call when there is no inventory.</summary>
        public static InventoryPersistenceResult PrepareForSceneChange()
        {
            PreparingForSceneChange?.Invoke();
            InventoryV3Controller inventory = InventoryV3Controller.Player;
            if (inventory == null) return new InventoryPersistenceResult(true, "No inventory in the loaded scenes.");

            Transform root = inventory.transform.root;
            foreach (InventoryV3Controller controller in root.GetComponentsInChildren<InventoryV3Controller>(true))
            {
                controller.CancelGamepadCarry();
                controller.EndDrag();
            }
            foreach (InventoryLoadoutController loadout in root.GetComponentsInChildren<InventoryLoadoutController>(true))
                loadout.CancelGamepadCarry();
            foreach (InventoryChestCoordinator chests in root.GetComponentsInChildren<InventoryChestCoordinator>(true))
                chests.CancelDrag();
            foreach (InventoryFeatureShowcaseController features in root.GetComponentsInChildren<InventoryFeatureShowcaseController>(true))
            {
                features.ClearCart();
                features.CloseFeatures();
            }
            foreach (InventoryWindowController window in root.GetComponentsInChildren<InventoryWindowController>(true))
                window.CloseEverything();

            InventoryPersistenceCoordinator coordinator = root.GetComponentInChildren<InventoryPersistenceCoordinator>(true);
            if (coordinator == null || !coordinator.IsReady) return new InventoryPersistenceResult(true, "Nothing to save.");
            return coordinator.Save();
        }

        /// <summary>Prepares the inventory, then loads a scene.</summary>
        public static void LoadScene(string sceneName, LoadSceneMode mode = LoadSceneMode.Single)
        {
            PrepareForSceneChange();
            SceneManager.LoadScene(sceneName, mode);
        }

        /// <summary>Prepares the inventory, then loads a scene in the background.</summary>
        public static AsyncOperation LoadSceneAsync(string sceneName, LoadSceneMode mode = LoadSceneMode.Single)
        {
            PrepareForSceneChange();
            return SceneManager.LoadSceneAsync(sceneName, mode);
        }
    }
}
