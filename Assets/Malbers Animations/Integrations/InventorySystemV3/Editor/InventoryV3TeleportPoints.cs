using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Teleport Points for the editor: the ones in the open scenes, and adding one where the Scene view looks.</summary>
    public static class InventoryV3TeleportPoints
    {
        public static List<InventoryTeleportPoint> InOpenScenes()
        {
            var result = new List<InventoryTeleportPoint>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                    result.AddRange(root.GetComponentsInChildren<InventoryTeleportPoint>(true));
            }
            return result.OrderBy(point => point.DisplayName).ToList();
        }

        public static InventoryTeleportPoint Find(string id) =>
            string.IsNullOrWhiteSpace(id) ? null : InOpenScenes().FirstOrDefault(point => point.PointId == id);

        /// <summary>Adds a Teleport Point on the ground where the Scene view is looking (one Undo step) and selects it.</summary>
        public static InventoryTeleportPoint AddAtSceneView(string title)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            SceneView view = SceneView.lastActiveSceneView;
            Vector3 at = view != null ? view.pivot : Vector3.zero;
            if (Physics.Raycast(at + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
            var go = new GameObject("Teleport Point - " + title);
            go.transform.position = at;
            Undo.RegisterCreatedObjectUndo(go, "Add Teleport Point");
            InventoryTeleportPoint point = go.AddComponent<InventoryTeleportPoint>();
            point.EditorConfigure(null, title);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = go;
            return point;
        }
    }
}
