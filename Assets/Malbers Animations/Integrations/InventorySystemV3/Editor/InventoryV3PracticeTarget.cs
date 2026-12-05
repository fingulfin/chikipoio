using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Turns a Malbers player prefab (such as Wolf Lite) into a passive practice target. Player prefabs publish
    /// themselves through shared scene-wide assets — the Camera Target and Player transform hooks, the UI Health and
    /// Stamina events, aim and camera settings — so a second one in the scene steals the camera and drives the HUD.
    /// This keeps its body, stats, and damage, and switches off everything that writes to those shared assets.
    /// </summary>
    public static class InventoryV3PracticeTarget
    {
        public const string DemoTargetName = "Frost Practice Target (Wolf)";

        // What a practice target needs: a body that moves, animates, has stats, and takes hits.
        private static readonly HashSet<string> Keep = new HashSet<string>
        {
            "MAnimal", "Stats", "MDamageable", "Tags", "AITarget", "IKManager", "ComponentSelector", "InventoryStatusReceiver", "MalbersStatusTarget"
        };

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Make Selected A Passive Practice Target")]
        private static void FromMenu()
        {
            GameObject target = Selection.activeGameObject != null ? Selection.activeGameObject : GameObject.Find(DemoTargetName);
            Debug.Log("[Inventory V3] " + Neutralize(target));
        }

        /// <summary>Components of <paramref name="target"/> that publish to shared scene-wide assets (and are enabled).</summary>
        public static List<string> Publishers(GameObject target)
        {
            var found = new List<string>();
            if (target == null) return found;
            foreach (MonoBehaviour component in target.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null || !component.enabled) continue;
                string type = component.GetType().Name;
                if (type == "Stats") { if (StatsUiCalls(component) > 0) found.Add(component.gameObject.name + ":Stats (UI events)"); continue; }
                if (Keep.Contains(type)) continue;
                if (type == "PlayerInput" || type == "MInputLink" || WritesSharedAssets(component)) found.Add(component.gameObject.name + ":" + type);
            }
            return found;
        }

        public static string Neutralize(GameObject target)
        {
            if (target == null) return "no target.";
            int disabled = 0, calls = 0;
            foreach (MonoBehaviour component in target.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null) continue;
                string type = component.GetType().Name;
                if (type == "Stats")
                {
                    calls += RemoveStatsUiCalls(component);
                    continue;
                }
                if (Keep.Contains(type) || !component.enabled) continue;
                if (type != "PlayerInput" && type != "MInputLink" && !WritesSharedAssets(component)) continue;
                Undo.RecordObject(component, "Practice target");
                component.enabled = false;
                EditorUtility.SetDirty(component);
                disabled++;
            }

            if (target.CompareTag("Animal")) { Undo.RecordObject(target, "Practice target"); target.tag = "Untagged"; }
            return $"practice target '{target.name}': {disabled} player components switched off, {calls} HUD event calls removed." +
                   (Publishers(target).Count > 0 ? " Still publishing: " + string.Join(", ", Publishers(target)) : string.Empty);
        }

        // A component writes to shared state when it references a shared variable, event, or runtime set asset.
        private static bool WritesSharedAssets(MonoBehaviour component)
        {
            SerializedProperty it = new SerializedObject(component).GetIterator();
            bool enter = true;
            while (it.Next(enter))
            {
                enter = true;
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.name == "m_Script") continue;
                Object value = it.objectReferenceValue;
                if (value is ScriptableObject && AssetDatabase.Contains(value) && IsShared(value)) return true;
            }
            return false;
        }

        private static bool IsShared(Object asset)
        {
            string type = asset.GetType().Name;
            return type.EndsWith("Var") || type == "MEvent" || type.StartsWith("Runtime");
        }

        private static int StatsUiCalls(MonoBehaviour stats)
        {
            int count = 0;
            SerializedProperty it = new SerializedObject(stats).GetIterator();
            bool enter = true;
            while (it.Next(enter))
            {
                enter = true;
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.propertyPath.EndsWith("m_Target") &&
                    it.objectReferenceValue != null && IsShared(it.objectReferenceValue)) count++;
            }
            return count;
        }

        // The stats keep working; only their calls into shared HUD events are removed.
        private static int RemoveStatsUiCalls(MonoBehaviour stats)
        {
            var so = new SerializedObject(stats);
            var callLists = new List<string>();
            SerializedProperty it = so.GetIterator();
            bool enter = true;
            while (it.Next(enter))
            {
                enter = true;
                if (it.isArray && it.propertyPath.EndsWith("m_PersistentCalls.m_Calls")) callLists.Add(it.propertyPath);
            }

            int removed = 0;
            foreach (string path in callLists)
            {
                SerializedProperty calls = so.FindProperty(path);
                for (int i = calls.arraySize - 1; i >= 0; i--)
                {
                    Object callTarget = calls.GetArrayElementAtIndex(i).FindPropertyRelative("m_Target").objectReferenceValue;
                    if (callTarget == null || !IsShared(callTarget)) continue;
                    calls.DeleteArrayElementAtIndex(i);
                    removed++;
                }
            }

            if (removed > 0) so.ApplyModifiedProperties();
            return removed;
        }
    }
}
