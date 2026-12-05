using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Replaces the open scene's Inventory V3 canvas (the original presentation) with an instance of the production UI v2
    /// prefab, keeping the scene wired:
    /// <list type="bullet">
    /// <item>Scene objects that referenced the old canvas's components (world items, chests, vendors, stations, the player's
    /// bridges) are pointed at the same component types on the new instance.</item>
    /// <item>The old canvas's references to scene objects (camera, player, input components, the campfire's station) are
    /// set again on the new instance, as prefab overrides.</item>
    /// <item>Components that only the scene added (world prompts, the QuestForge screen bridge) are copied across.</item>
    /// </list>
    /// Back up the scene first. Undo is not recorded; restore the backup to roll back.
    /// </summary>
    public static class InventoryV3DemoSceneConverter
    {
        public static readonly string DemoScenePath = InventoryV3PackagePaths.Combine("Scenes/InventoryV3Demo.unity");

        // v1 components that v2 replaces on purpose.
        private static readonly HashSet<Type> Dropped = new HashSet<Type> { typeof(InventorySortDropdownController) };

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Convert Demo Scene To Production UI v2")]
        public static void ConvertFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Convert to production UI v2",
                    "Replace this scene's Inventory V3 canvas with the production UI v2 prefab? Back up the scene first.", "Convert", "Cancel"))
                return;
            Debug.Log("[Inventory V3] " + Convert());
        }

        /// <summary>Converts the active scene. Returns a report; throws when the scene has no original-presentation canvas.</summary>
        public static string Convert()
        {
            var report = new StringBuilder();
            var showcase = Object.FindAnyObjectByType<InventoryFeatureShowcaseController>(FindObjectsInactive.Include);
            if (showcase == null) throw new InvalidOperationException("The scene has no Inventory V3 canvas.");
            if (!showcase.LegacyPresentation) return "The scene already uses the production UI v2.";

            GameObject oldCanvas = showcase.gameObject;
            Transform holder = oldCanvas.transform.parent;
            var oldRoots = new List<GameObject>();
            if (holder != null) foreach (Transform child in holder) oldRoots.Add(child.gameObject);
            else oldRoots.Add(oldCanvas);
            bool IsOld(Transform t) => t != null && oldRoots.Any(root => t == root.transform || t.IsChildOf(root.transform));

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3ProductionUIv2Setup.V2Path);
            if (prefab == null) throw new InvalidOperationException("Build the production UI v2 prefab first.");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, oldCanvas.scene);
            if (holder != null) instance.transform.SetParent(holder, false);
            instance.transform.SetSiblingIndex(oldRoots[0].transform.GetSiblingIndex());
            GameObject newCanvas = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true).gameObject;

            // 1. Components only the scene added to the canvas.
            foreach (Component component in oldCanvas.GetComponents<Component>())
            {
                if (component == null || Dropped.Contains(component.GetType()) || newCanvas.GetComponent(component.GetType()) != null) continue;
                Component copy = newCanvas.AddComponent(component.GetType());
                EditorUtility.CopySerialized(component, copy);
                report.AppendLine("Copied " + component.GetType().Name + " to the new canvas.");
            }

            // 1b. Values the scene changed on the canvas's components (starting items, catalogs, input blockers, ...): every
            // top-level field that differs from the original production prefab, unless it points at original UI objects.
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3StationWindowSetup.PrefabPath);
            GameObject baselineCanvas = original != null
                ? original.GetComponentInChildren<InventoryFeatureShowcaseController>(true)?.gameObject
                : null;
            foreach (Component component in oldCanvas.GetComponents<Component>())
            {
                if (component == null || component is Transform || Dropped.Contains(component.GetType())) continue;
                Component baseline = baselineCanvas != null ? baselineCanvas.GetComponent(component.GetType()) : null;
                Component counterpart = newCanvas.GetComponent(component.GetType());
                if (baseline == null || counterpart == null) continue;
                int copied = CopyCustomisations(component, baseline, counterpart, IsOld);
                if (copied > 0) report.AppendLine($"Kept {copied} scene value(s) on {component.GetType().Name}.");
            }

            // 2. Old → new map for every component and GameObject in the old UI.
            var map = new Dictionary<Object, Object>();
            foreach (GameObject root in oldRoots)
            {
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null || component is Transform) continue;
                    Component counterpart = Counterpart(component, oldCanvas, newCanvas, instance);
                    if (counterpart != null)
                    {
                        map[component] = counterpart;
                        if (!map.ContainsKey(component.gameObject)) map[component.gameObject] = counterpart.gameObject;
                    }
                }
                map[root] = root == oldCanvas ? newCanvas : instance.transform.Find(root.name)?.gameObject;
            }

            // 3. Scene references into the old UI.
            int inbound = 0, unmapped = 0;
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (behaviour == null || IsOld(behaviour.transform) || behaviour.transform.IsChildOf(instance.transform)) continue;
                Remap(behaviour, map, IsOld, ref inbound, ref unmapped, report);
            }

            // 4. The old UI's references to scene objects, set again on the new instance.
            int outbound = 0;
            foreach (GameObject root in oldRoots)
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || !map.TryGetValue(behaviour, out Object target) || !(target is MonoBehaviour counterpart)) continue;
                var source = new SerializedObject(behaviour);
                var destination = new SerializedObject(counterpart);
                SerializedProperty property = source.GetIterator();
                bool changed = false;
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null) continue;
                    Object value = property.objectReferenceValue;
                    if (EditorUtility.IsPersistent(value)) continue;
                    Transform t = value is Component c ? c.transform : value is GameObject g ? g.transform : null;
                    if (t == null || IsOld(t)) continue;
                    EnsureArray(destination, property.propertyPath);
                    SerializedProperty to = destination.FindProperty(property.propertyPath);
                    if (to == null || to.propertyType != SerializedPropertyType.ObjectReference) continue;
                    to.objectReferenceValue = value;
                    changed = true;
                    outbound++;
                }
                if (changed) destination.ApplyModifiedPropertiesWithoutUndo();
            }

            // 5. References on the new instance that still point into the old UI (copied components).
            foreach (MonoBehaviour behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null) Remap(behaviour, map, IsOld, ref inbound, ref unmapped, report);

            // 6. World prompt labels use the production UI's pickup cards.
            var prompts = newCanvas.GetComponent<InventoryWorldPromptController>();
            if (prompts != null)
            {
                Transform labels = FindDeep(instance.transform, "World Labels");
                var template = instance.GetComponentsInChildren<InventoryWorldPromptLabel>(true).FirstOrDefault();
                InventoryUITheme theme = InventoryV3ThemeAssets.ThemeOf(newCanvas);
                if (labels != null && template != null) prompts.ConfigureLabels((RectTransform)labels, template, theme);
                EditorUtility.SetDirty(prompts);
                report.AppendLine("World prompts use the production pickup cards.");
            }

            foreach (GameObject root in oldRoots) Object.DestroyImmediate(root);
            EditorSceneManager.MarkSceneDirty(instance.scene);
            report.Insert(0, $"Converted to production UI v2: {inbound} scene references moved, {outbound} scene links kept, {unmapped} unmapped.\n");
            return report.ToString();
        }

        /// <summary>Converts the demo scene and saves it.</summary>
        public static string ConvertDemoScene()
        {
            if (EditorSceneManager.GetActiveScene().path != DemoScenePath) EditorSceneManager.OpenScene(DemoScenePath);
            string report = Convert();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return report;
        }

        private static int CopyCustomisations(Component scene, Component baseline, Component target, Func<Transform, bool> isOld)
        {
            var source = new SerializedObject(scene);
            var reference = new SerializedObject(baseline);
            var destination = new SerializedObject(target);
            SerializedProperty property = source.GetIterator();
            int copied = 0;
            bool enter = true;
            while (property.NextVisible(enter))
            {
                enter = false;
                if (property.propertyPath == "m_Script") continue;
                SerializedProperty original = reference.FindProperty(property.propertyPath);
                if (original != null && SerializedProperty.DataEquals(property, original)) continue;
                if (PointsInto(property, isOld)) continue;
                if (destination.FindProperty(property.propertyPath) == null) continue;
                destination.CopyFromSerializedProperty(property);
                copied++;
            }
            if (copied > 0)
            {
                destination.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(target);
            }
            return copied;
        }

        // True when the property, or anything inside it, references an object in the original UI.
        private static bool PointsInto(SerializedProperty property, Func<Transform, bool> isOld)
        {
            SerializedProperty copy = property.Copy();
            SerializedProperty end = property.GetEndProperty();
            bool enter = true;
            do
            {
                if (SerializedProperty.EqualContents(copy, end)) break;
                if (copy.propertyType == SerializedPropertyType.ObjectReference && copy.objectReferenceValue != null)
                {
                    Object value = copy.objectReferenceValue;
                    Transform t = value is Component c ? c.transform : value is GameObject g ? g.transform : null;
                    if (t != null && isOld(t)) return true;
                }
            } while (copy.Next(enter));
            return false;
        }

        // ─── Rebuilding the prefab without losing the demo scene's overrides ─────────────────────────────────────────

        private sealed class OverrideRecord
        {
            public string GameObjectPath;
            public string ComponentType;
            public int ComponentIndex;
            public string PropertyPath;
            public SerializedPropertyType Type;
            public Object ObjectValue;
            public string InsidePath;
            public string InsideType;
            public long LongValue;
            public double DoubleValue;
            public string StringValue;
            public bool BoolValue;
            public Color ColorValue;
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Rebuild Production UI v2 And Repair Demo Scene")]
        private static void RebuildFromMenu() => Debug.Log("[Inventory V3] " + RebuildPrefabKeepingDemoScene());

        /// <summary>
        /// Rebuilds the production UI v2 prefab, then puts back the demo scene's overrides on its instance (scene links such
        /// as the player and camera, and values the scene changed). The prefab's generated children get new internal IDs on
        /// each build, so their overrides would otherwise be dropped.
        /// </summary>
        public static string RebuildPrefabKeepingDemoScene()
        {
            // In Play Mode the repair would land on play-time copies and be lost, leaving the saved scene unlinked.
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before rebuilding.");
            if (EditorSceneManager.GetActiveScene().path != DemoScenePath) EditorSceneManager.OpenScene(DemoScenePath);
            GameObject instance = DemoInstance();
            List<OverrideRecord> records = instance != null ? Capture(instance) : new List<OverrideRecord>();
            List<InboundLink> inbound = instance != null ? CaptureInbound(instance) : new List<InboundLink>();
            // The open scene's instance refreshes in place, so the captured scene references stay valid.
            string built = InventoryV3ProductionUIv2Setup.Build();
            instance = DemoInstance();
            int applied = instance != null ? Apply(instance, records) : 0;
            int relinked = instance != null ? ApplyInbound(instance, inbound) : 0;
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return $"{built} Demo scene: {applied} of {records.Count} overrides kept, {relinked} of {inbound.Count} world links kept.";
        }

        // A scene object's reference to a generated child of the instance (for example a crafting station's window).
        private sealed class InboundLink
        {
            public Object Owner;
            public string PropertyPath;
            public string InsidePath;
            public string InsideType;
        }

        private static List<InboundLink> CaptureInbound(GameObject instance)
        {
            var links = new List<InboundLink>();
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (behaviour == null || behaviour.transform.IsChildOf(instance.transform)) continue;
                var serialized = new SerializedObject(behaviour);
                SerializedProperty property = serialized.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null) continue;
                    Object value = property.objectReferenceValue;
                    Transform t = value is Component c ? c.transform : value is GameObject g ? g.transform : null;
                    if (t == null || !t.IsChildOf(instance.transform)) continue;
                    links.Add(new InboundLink
                    {
                        Owner = behaviour,
                        PropertyPath = property.propertyPath,
                        InsidePath = PathOf(instance.transform, t),
                        InsideType = value is Component ? value.GetType().AssemblyQualifiedName : null
                    });
                }
            }
            return links;
        }

        private static int ApplyInbound(GameObject instance, List<InboundLink> links)
        {
            int applied = 0;
            foreach (InboundLink link in links)
            {
                if (link.Owner == null) continue;
                Transform target = link.InsidePath.Length == 0 ? instance.transform : instance.transform.Find(link.InsidePath);
                if (target == null) continue;
                Type type = link.InsideType != null ? Type.GetType(link.InsideType) : null;
                Object value = type != null ? (Object)target.GetComponent(type) : target.gameObject;
                if (value == null) continue;
                var serialized = new SerializedObject(link.Owner);
                SerializedProperty property = serialized.FindProperty(link.PropertyPath);
                if (property == null) continue;
                property.objectReferenceValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(link.Owner);
                applied++;
            }
            return applied;
        }

        private static GameObject DemoInstance()
        {
            var showcase = Object.FindAnyObjectByType<InventoryFeatureShowcaseController>(FindObjectsInactive.Include);
            return showcase != null ? PrefabUtility.GetOutermostPrefabInstanceRoot(showcase.gameObject) : null;
        }

        private static string PathOf(Transform root, Transform target)
        {
            var parts = new List<string>();
            for (Transform t = target; t != null && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        private static List<OverrideRecord> Capture(GameObject instance)
        {
            var records = new List<OverrideRecord>();
            foreach (Component component in instance.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component is Transform) continue;
                Component[] sameType = component.GetComponents(component.GetType());
                // A component the scene added keeps its own values, but its links into the regenerated children break.
                bool added = PrefabUtility.IsAddedComponentOverride(component);
                var serialized = new SerializedObject(component);
                SerializedProperty property = serialized.GetIterator();
                while (property.Next(true))
                {
                    bool addedLink = added && property.propertyType == SerializedPropertyType.ObjectReference;
                    if (!property.prefabOverride && !addedLink || property.hasVisibleChildren && property.propertyType == SerializedPropertyType.Generic) continue;
                    if (property.propertyPath == "m_Script") continue;
                    // Theme-owned colours come from the theme, never from the scene (a kept override would pin an old colour).
                    if (InventoryV3ThemeAssets.IsThemeOwnedProperty(component, property.propertyPath)) continue;
                    var record = new OverrideRecord
                    {
                        GameObjectPath = PathOf(instance.transform, component.transform),
                        ComponentType = component.GetType().AssemblyQualifiedName,
                        ComponentIndex = Array.IndexOf(sameType, component),
                        PropertyPath = property.propertyPath,
                        Type = property.propertyType
                    };
                    switch (property.propertyType)
                    {
                        case SerializedPropertyType.ObjectReference:
                            Object value = property.objectReferenceValue;
                            Transform t = value is Component c ? c.transform : value is GameObject g ? g.transform : null;
                            if (t != null && (t == instance.transform || t.IsChildOf(instance.transform)))
                            {
                                record.InsidePath = PathOf(instance.transform, t);
                                record.InsideType = value is Component ? value.GetType().AssemblyQualifiedName : null;
                            }
                            else record.ObjectValue = value;
                            break;
                        case SerializedPropertyType.Enum: record.LongValue = property.enumValueIndex; break;
                        case SerializedPropertyType.Integer:
                        case SerializedPropertyType.LayerMask:
                        case SerializedPropertyType.ArraySize: record.LongValue = property.longValue; break;
                        case SerializedPropertyType.Boolean: record.BoolValue = property.boolValue; break;
                        case SerializedPropertyType.Float: record.DoubleValue = property.doubleValue; break;
                        case SerializedPropertyType.String: record.StringValue = property.stringValue; break;
                        case SerializedPropertyType.Color: record.ColorValue = property.colorValue; break;
                        default: continue;
                    }
                    records.Add(record);
                }
            }
            return records;
        }

        private static int Apply(GameObject instance, List<OverrideRecord> records)
        {
            int applied = 0;
            foreach (IGrouping<string, OverrideRecord> group in records.GroupBy(record => record.GameObjectPath + "|" + record.ComponentType + "|" + record.ComponentIndex))
            {
                OverrideRecord first = group.First();
                Transform owner = string.IsNullOrEmpty(first.GameObjectPath) ? instance.transform : instance.transform.Find(first.GameObjectPath);
                Type type = Type.GetType(first.ComponentType);
                if (owner == null || type == null) continue;
                Component[] candidates = owner.GetComponents(type);
                if (first.ComponentIndex < 0 || first.ComponentIndex >= candidates.Length) continue;
                var serialized = new SerializedObject(candidates[first.ComponentIndex]);
                foreach (OverrideRecord record in group)
                {
                    SerializedProperty property = serialized.FindProperty(record.PropertyPath);
                    if (property == null || property.propertyType != record.Type) continue;
                    switch (record.Type)
                    {
                        case SerializedPropertyType.ObjectReference:
                            if (record.InsidePath != null)
                            {
                                Transform target = record.InsidePath.Length == 0 ? instance.transform : instance.transform.Find(record.InsidePath);
                                Type insideType = record.InsideType != null ? Type.GetType(record.InsideType) : null;
                                property.objectReferenceValue = target == null ? null : insideType != null ? (Object)target.GetComponent(insideType) : target.gameObject;
                            }
                            else property.objectReferenceValue = record.ObjectValue;
                            break;
                        case SerializedPropertyType.Enum: property.enumValueIndex = (int)record.LongValue; break;
                        case SerializedPropertyType.Integer:
                        case SerializedPropertyType.LayerMask:
                        case SerializedPropertyType.ArraySize: property.longValue = record.LongValue; break;
                        case SerializedPropertyType.Boolean: property.boolValue = record.BoolValue; break;
                        case SerializedPropertyType.Float: property.doubleValue = record.DoubleValue; break;
                        case SerializedPropertyType.String: property.stringValue = record.StringValue; break;
                        case SerializedPropertyType.Color: property.colorValue = record.ColorValue; break;
                    }
                    // Array sizes change the layout: apply before the elements that follow.
                    if (record.Type == SerializedPropertyType.ArraySize) serialized.ApplyModifiedPropertiesWithoutUndo();
                    applied++;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return applied;
        }

        private static Component Counterpart(Component component, GameObject oldCanvas, GameObject newCanvas, GameObject instance)
        {
            Type type = component.GetType();
            if (component.gameObject == oldCanvas) return newCanvas.GetComponent(type);
            Component[] candidates = instance.GetComponentsInChildren(type, true);
            if (candidates.Length == 1) return candidates[0];
            return candidates.FirstOrDefault(candidate => candidate.gameObject.name == component.gameObject.name);
        }

        private static void Remap(MonoBehaviour behaviour, Dictionary<Object, Object> map, Func<Transform, bool> isOld, ref int moved,
            ref int unmapped, StringBuilder report)
        {
            var serialized = new SerializedObject(behaviour);
            SerializedProperty property = serialized.GetIterator();
            bool changed = false;
            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null) continue;
                Object value = property.objectReferenceValue;
                Transform t = value is Component c ? c.transform : value is GameObject g ? g.transform : null;
                if (t == null || !isOld(t)) continue;
                if (map.TryGetValue(value, out Object replacement) && replacement != null)
                {
                    property.objectReferenceValue = replacement;
                    moved++;
                }
                else
                {
                    property.objectReferenceValue = null;
                    unmapped++;
                    report.AppendLine($"Cleared {behaviour.GetType().Name} on {behaviour.name}.{property.propertyPath} ({value.GetType().Name} has no production UI counterpart).");
                }
                changed = true;
            }
            if (changed)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(behaviour);
            }
        }

        // "list.Array.data[3]" needs list.arraySize > 3 on the destination.
        private static void EnsureArray(SerializedObject destination, string path)
        {
            int marker = path.IndexOf(".Array.data[", StringComparison.Ordinal);
            if (marker < 0) return;
            SerializedProperty array = destination.FindProperty(path.Substring(0, marker));
            if (array == null || !array.isArray) return;
            int close = path.IndexOf(']', marker);
            if (!int.TryParse(path.Substring(marker + 12, close - marker - 12), out int index)) return;
            if (array.arraySize <= index) array.arraySize = index + 1;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
