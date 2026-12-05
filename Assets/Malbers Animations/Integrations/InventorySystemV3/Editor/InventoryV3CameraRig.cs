using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Puts the Animal Controller's full Cinemachine rig (Cameras CM3: main, aim, aim while riding, sprint and lock-on
    /// cameras around one brain) in a scene, in place of a single third-person camera. Super Item weapons switch to the
    /// rig's aim camera themselves (a bow raises Set Camera AimState), so the shot and the bow line up on the crosshair.
    ///
    /// Everything in the scene that pointed at the old camera (the inventory's interaction and prompt cameras, the drop
    /// origin, the shops' gameplay camera, loot distance checks) is pointed at the rig's brain camera, the gameplay lock
    /// pauses the new brain, and the old cameras are removed. Undoable.
    /// </summary>
    public static class InventoryV3CameraRig
    {
        public const string RigPath = "Assets/Malbers Animations/Common/Cinemachine/Cameras CM3.prefab";
        public const string IssueId = "INV3-SCENE-CAMERA-001";

        /// <summary>True when the scene has a CinemachineBrain but no camera that answers Set Camera AimState (no aim camera).</summary>
        public static bool NeedsRig(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return false;
            List<Behaviour> brains = Brains(scene);
            if (brains.Count == 0) return false;
            return !scene.GetRootGameObjects().Any(root => root.name == "Cameras CM3" ||
                                                           PrefabUtility.GetCorrespondingObjectFromSource(root) is GameObject source &&
                                                           AssetDatabase.GetAssetPath(source) == RigPath);
        }

        private static List<Behaviour> Brains(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Behaviour>(true))
                .Where(value => value != null && value.GetType().Name == "CinemachineBrain").ToList();

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Use Malbers Camera Rig In Open Scene")]
        private static void FromMenu() => Debug.Log("[Inventory V3] " + Apply(SceneManager.GetActiveScene()));

        /// <summary>Swaps the scene's cameras for the Malbers rig. Returns what it did, in words.</summary>
        public static string Apply(Scene scene)
        {
            if (!NeedsRig(scene)) return "The scene already uses the Malbers camera rig (or has no camera).";
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            if (rigPrefab == null) return "The Malbers camera rig (Cameras CM3) was not found.";

            int group = Undo.GetCurrentGroup();
            List<Behaviour> oldBrains = Brains(scene);
            // The old cameras: every brain's object, and every camera that follows the player outside the new rig.
            var old = new HashSet<GameObject>(oldBrains.Select(brain => brain.gameObject));
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Behaviour behaviour in root.GetComponentsInChildren<Behaviour>(true))
                    if (behaviour != null && behaviour.GetType().Name == "ThirdPersonFollowTarget") old.Add(behaviour.gameObject);

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
            Undo.RegisterCreatedObjectUndo(rig, "Use Malbers camera rig");
            Behaviour newBrain = rig.GetComponentsInChildren<Behaviour>(true).First(value => value.GetType().Name == "CinemachineBrain");
            Camera newCamera = newBrain.GetComponent<Camera>();

            // Point everything that used an old camera at the new one.
            int repointed = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == rig || old.Contains(root)) continue;
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null || old.Contains(component.gameObject)) continue;
                    var serialized = new SerializedObject(component);
                    SerializedProperty it = serialized.GetIterator();
                    bool changed = false;
                    while (it.Next(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                        Object value = it.objectReferenceValue;
                        GameObject owner = value as GameObject ?? (value as Component)?.gameObject;
                        if (owner == null || !old.Contains(owner)) continue;
                        Object replacement = value is GameObject ? newBrain.gameObject
                            : value is Transform ? newBrain.transform
                            : (Object)newBrain.GetComponent(value.GetType());
                        it.objectReferenceValue = replacement;
                        changed = true;
                        repointed++;
                    }
                    if (!changed) continue;
                    Undo.RecordObject(component, "Use Malbers camera rig");
                    serialized.ApplyModifiedProperties();
                }
            }

            // The gameplay lock pauses the new brain while a screen is open, and no longer lists the removed ones.
            foreach (InventoryUIStateCoordinator coordinator in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<InventoryUIStateCoordinator>(true)))
            {
                var serialized = new SerializedObject(coordinator);
                SerializedProperty list = serialized.FindProperty("disableWhileScreenOpen");
                if (list == null) continue;
                var keep = new List<Object>();
                for (int i = 0; i < list.arraySize; i++)
                {
                    Object value = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    GameObject owner = value as GameObject ?? (value as Component)?.gameObject;
                    if (value != null && (owner == null || !old.Contains(owner)) && !keep.Contains(value)) keep.Add(value);
                }
                if (!keep.Contains(newBrain)) keep.Add(newBrain);
                list.arraySize = keep.Count;
                for (int i = 0; i < keep.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = keep[i];
                Undo.RecordObject(coordinator, "Use Malbers camera rig");
                serialized.ApplyModifiedProperties();
            }

            foreach (GameObject gone in old.Where(value => value != null).ToList())
                if (gone != null) Undo.DestroyObjectImmediate(gone);

            Undo.SetCurrentGroupName("Use Malbers camera rig");
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            return $"{scene.name} uses the Malbers camera rig (main, aim, sprint and lock-on cameras): {old.Count} old camera object(s) removed, " +
                   $"{repointed} reference(s) moved to {newCamera.name}.";
        }
    }
}
