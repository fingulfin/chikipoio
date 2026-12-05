using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Brings a Malbers character made before Super Item (for example the stock Steve Player, on the Weapon Manager's
    /// AC Human v5) up to the Animal Controller's Human Player (Super Item) template, so Super Item weapons pose and play
    /// their actions as Malbers intended. A bow, for one, needs the template's Bow mode and the v6 controller's arm and
    /// mode layers, or it is held in a rest pose and fires without drawing.
    ///
    /// It switches the Animator to AC Human v6, replaces the Modes with the template's (references to the template's own
    /// objects are remapped to the character's by name and path), and copies the Super Item Manager's action conditions.
    /// Every change is undoable, and on a prefab instance it is an override in the scene: the prefab asset is never edited.
    /// </summary>
    public static class InventoryV3SuperItemTemplateMatch
    {
        public const string TemplatePath = "Assets/Malbers Animations/Animal Controller/Human/Human Player (Super Item).prefab";
        /// <summary>Malbers' own Super Item Steve: the reference for characters made from the Steve prefabs.</summary>
        public const string SteveTemplatePath = "Assets/Malbers Animations/Animal Controller/Human/Steve Player (Super Item).prefab";
        public const string IssueId = "INV3-MALBERS-SUPERITEM-002";

        public static GameObject Template => AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePath);

        /// <summary>The template a character is matched to: Malbers' Super Item Steve for a Steve, else the Human Player.</summary>
        public static GameObject TemplateFor(GameObject character)
        {
            GameObject source = character != null ? PrefabUtility.GetCorrespondingObjectFromOriginalSource(character) : null;
            string path = source != null ? AssetDatabase.GetAssetPath(source) : string.Empty;
            bool steve = path.Contains("/Steve") || character != null && character.name.StartsWith("Steve");
            GameObject steveTemplate = steve ? AssetDatabase.LoadAssetAtPath<GameObject>(SteveTemplatePath) : null;
            return steveTemplate != null ? steveTemplate : Template;
        }

        private static RuntimeAnimatorController ControllerOf(GameObject template) =>
            template != null && template.GetComponent<Animator>() != null ? template.GetComponent<Animator>().runtimeAnimatorController : null;

        /// <summary>
        /// Why this character doesn't match the template for Super Item weapons, or null when it does (or isn't a Super
        /// Item character). Checks the Animator controller and the template's weapon modes.
        /// </summary>
        public static string Mismatch(GameObject character)
        {
            GameObject template = TemplateFor(character);
            if (character == null || character.GetComponent<SuperItemManager>() == null || template == null) return null;
            Animator animator = character.GetComponent<Animator>();
            MAnimal animal = character.GetComponent<MAnimal>();
            MAnimal templateAnimal = template.GetComponent<MAnimal>();
            if (animator == null || animal == null || templateAnimal == null) return null;
            var reasons = new List<string>();
            RuntimeAnimatorController controller = ControllerOf(template);
            if (controller != null && animator.runtimeAnimatorController != controller)
                reasons.Add($"its Animator uses {Name(animator.runtimeAnimatorController)}, not {controller.name}");
            var missing = new List<string>();
            foreach (Mode mode in templateAnimal.modes)
            {
                if (mode?.ID == null || !mode.Active) continue;
                Mode own = animal.modes.FirstOrDefault(value => value?.ID == mode.ID);
                if (own == null || !own.Active || own.Abilities.Count < mode.Abilities.Count) missing.Add(mode.ID.name);
            }
            if (missing.Count > 0) reasons.Add("its modes differ from the template's (" + string.Join(", ", missing) + ")");
            List<string> hands = EquipPointDifferences(template, character);
            if (hands.Count > 0) reasons.Add("its equip points don't hold weapons in the template's grip (" + string.Join(", ", hands) + ")");
            string ikGap = IKDifference(template, character);
            if (ikGap != null) reasons.Add(ikGap);
            List<string> cameraParts = MissingCameraTargetParts(template, character);
            if (cameraParts.Count > 0) reasons.Add("its camera target lacks the template's " + string.Join(", ", cameraParts));
            return reasons.Count == 0 ? null : string.Join("; ", reasons);
        }

        private static string Name(Object value) => value != null ? value.name : "nothing";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Match Super Item Template On Selected Player")]
        private static void FromMenu()
        {
            GameObject character = Selection.activeGameObject != null && Selection.activeGameObject.GetComponentInParent<MAnimal>() != null
                ? Selection.activeGameObject.GetComponentInParent<MAnimal>().gameObject
                : null;
            Debug.Log("[Inventory V3] " + (character == null ? "Select a Malbers character first." : Apply(character)));
        }

        /// <summary>Matches the character to the template. Returns what it did, in words.</summary>
        public static string Apply(GameObject character)
        {
            if (character == null) return "No character.";
            GameObject template = TemplateFor(character);
            if (template == null) return "The Super Item template was not found.";
            Animator animator = character.GetComponent<Animator>();
            MAnimal animal = character.GetComponent<MAnimal>();
            SuperItemManager manager = character.GetComponent<SuperItemManager>();
            if (animator == null || animal == null || manager == null) return $"{character.name} is not a Malbers Super Item character.";

            int group = Undo.GetCurrentGroup();
            var done = new List<string>();

            RuntimeAnimatorController controller = ControllerOf(template);
            if (controller != null && animator.runtimeAnimatorController != controller)
            {
                Undo.RecordObject(animator, "Match Super Item template");
                animator.runtimeAnimatorController = controller;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                done.Add("Animator on " + controller.name);
            }

            int remapped = CopyModes(template.GetComponent<MAnimal>(), animal, template, character);
            done.Add($"the template's {template.GetComponent<MAnimal>().modes.Count} modes" + (remapped > 0 ? $" ({remapped} reference{(remapped == 1 ? "" : "s")} moved to {character.name}'s own)" : string.Empty));
            CopyConditions(template.GetComponent<SuperItemManager>(), manager, template, character);
            done.Add("the Super Item action conditions");
            int hands = CopyEquipPoints(template, character);
            if (hands > 0) done.Add($"the template's grip on {hands} equip point{(hands == 1 ? "" : "s")}");
            string ik = CopyIK(template, character);
            if (ik != null) done.Add(ik);
            int cameraParts = CopyCameraTarget(template, character);
            if (cameraParts > 0) done.Add($"{cameraParts} camera target part{(cameraParts == 1 ? "" : "s")} (camera settings, strafe and sprint camera states)");

            Undo.SetCurrentGroupName("Match Super Item template");
            Undo.CollapseUndoOperations(group);
            if (character.scene.IsValid()) EditorSceneManager.MarkSceneDirty(character.scene);
            return $"{character.name} matches the {template.name} template: " + string.Join(", ", done) + ".";
        }

        // ─── IK ─────────────────────────────────────────────────────────────────────────────────────────────────

        // A Super Item weapon's runtime IK finds the bones it bends by name in the IK Manager's Global Targets: a bow twists
        // the spine and clavicles toward the aim through them. Characters made before Super Item list only the head and
        // hand goals, so the bow is held wherever the animation leaves it, off the crosshair.
        private static Component IKManagerOf(GameObject value) =>
            value != null ? value.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "IKManager") : null;

        private static string IKDifference(GameObject template, GameObject character)
        {
            Component from = IKManagerOf(template), to = IKManagerOf(character);
            if (from == null || to == null) return null;
            SerializedProperty a = new SerializedObject(from).FindProperty("GlobalTargets");
            SerializedProperty b = new SerializedObject(to).FindProperty("GlobalTargets");
            if (a == null || b == null) return null;
            return b.arraySize < a.arraySize
                ? $"its IK Manager lists {b.arraySize} of the template's {a.arraySize} bone targets, so a bow can't turn the spine toward the aim"
                : null;
        }

        private static string CopyIK(GameObject template, GameObject character)
        {
            Component from = IKManagerOf(template), to = IKManagerOf(character);
            if (from == null || to == null || IKDifference(template, character) == null) return null;
            Undo.RecordObject(to, "Match Super Item template");
            EditorUtility.CopySerialized(from, to);
            int moved = RemapAll(to, template, character);
            PrefabUtility.RecordPrefabInstancePropertyModifications(to);
            return $"the template's IK (bone targets and sets, {moved} reference{(moved == 1 ? "" : "s")} moved to {character.name}'s own bones)";
        }

        // Points every reference into the template at the character's object with the same path (or name) and type.
        private static int RemapAll(Component to, GameObject template, GameObject character)
        {
            var serialized = new SerializedObject(to);
            SerializedProperty it = serialized.GetIterator();
            int moved = 0;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                Object value = it.objectReferenceValue;
                GameObject owner = value as GameObject ?? (value as Component)?.gameObject;
                if (owner == null || owner.transform.root != template.transform) continue;
                it.objectReferenceValue = Remap(value, owner, template, character);
                moved++;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return moved;
        }

        // ─── Camera target ──────────────────────────────────────────────────────────────────────────────────────

        // The camera follows Player Core/CM Main Target. Malbers' Super Item characters give it what tells the camera rig
        // how to behave: an event raiser for the default camera settings, and the strafe and sprint camera states.
        private const string CameraTargetPath = "Player Core/CM Main Target";

        private static List<string> MissingCameraTargetParts(GameObject template, GameObject character)
        {
            var missing = new List<string>();
            Transform from = template != null ? template.transform.Find(CameraTargetPath) : null;
            Transform to = character != null ? character.transform.Find(CameraTargetPath) : null;
            if (from == null || to == null) return missing;
            foreach (Transform child in from)
                if (to.Find(child.name) == null) missing.Add(child.name);
            foreach (MonoBehaviour behaviour in from.GetComponents<MonoBehaviour>())
                if (behaviour != null && to.GetComponent(behaviour.GetType()) == null) missing.Add(behaviour.GetType().Name);
            return missing;
        }

        private static int CopyCameraTarget(GameObject template, GameObject character)
        {
            Transform from = template.transform.Find(CameraTargetPath);
            Transform to = character.transform.Find(CameraTargetPath);
            if (from == null || to == null) return 0;
            int copied = 0;
            var added = new List<Component>();
            foreach (MonoBehaviour behaviour in from.GetComponents<MonoBehaviour>())
            {
                if (behaviour == null || to.GetComponent(behaviour.GetType()) != null) continue;
                Component component = Undo.AddComponent(to.gameObject, behaviour.GetType());
                EditorUtility.CopySerialized(behaviour, component);
                added.Add(component);
                copied++;
            }
            foreach (Transform child in from)
            {
                if (to.Find(child.name) != null) continue;
                GameObject copy = Object.Instantiate(child.gameObject, to);
                copy.name = child.name;
                copy.transform.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                Undo.RegisterCreatedObjectUndo(copy, "Match Super Item template");
                added.AddRange(copy.GetComponents<Component>());
                copied++;
            }
            // Anything that pointed inside the template now points at the character's own object with the same path.
            foreach (Component component in added)
            {
                if (component == null || component is Transform) continue;
                var serialized = new SerializedObject(component);
                SerializedProperty it = serialized.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                    Object value = it.objectReferenceValue;
                    GameObject owner = value as GameObject ?? (value as Component)?.gameObject;
                    if (owner == null || owner.transform.root != template.transform) continue;
                    it.objectReferenceValue = Remap(value, owner, template, character);
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return copied;
        }

        // ─── Equip points ───────────────────────────────────────────────────────────────────────────────────────

        // An equip point is a child of the character that HumanoidParent moves onto a hand bone when play starts. With
        // Local Pos/Rot on it snaps onto the bone's bare axes (the Weapon Manager's setup: each weapon carried its own grip
        // offset); Super Item weapons expect it off, so the point keeps the grip pose it was placed in around the hand.
        private static readonly string[] AttachFields = { "LocalPos", "LocalRot", "PosOffset", "RotOffset" };

        private static IEnumerable<(Transform Template, Transform Own, string Name)> EquipPointPairs(GameObject template, GameObject character)
        {
            SuperItemManager from = template != null ? template.GetComponent<SuperItemManager>() : null;
            SuperItemManager to = character != null ? character.GetComponent<SuperItemManager>() : null;
            if (from?.EquipPoints == null || to?.EquipPoints == null) yield break;
            foreach (SEquipPoint point in from.EquipPoints)
            {
                if (point?.ID == null || point.Point?.Value == null) continue;
                SEquipPoint own = to.EquipPoints.FirstOrDefault(value => value?.ID == point.ID);
                if (own?.Point?.Value == null) continue;
                yield return (point.Point.Value, own.Point.Value, point.ID.name);
            }
        }

        private static List<string> EquipPointDifferences(GameObject template, GameObject character)
        {
            var differences = new List<string>();
            foreach ((Transform from, Transform to, string name) in EquipPointPairs(template, character))
            {
                Component fromAttach = Attach(from), toAttach = Attach(to);
                bool attachDiffers = fromAttach != null && toAttach != null &&
                                     AttachFields.Any(field => Constant(fromAttach, field) != Constant(toAttach, field));
                bool poseDiffers = to.parent == character.transform && from.parent == template.transform &&
                                   (Vector3.Distance(from.localPosition, to.localPosition) > 0.01f || Quaternion.Angle(from.localRotation, to.localRotation) > 1f);
                if (attachDiffers || poseDiffers) differences.Add(name);
            }
            return differences;
        }

        private static int CopyEquipPoints(GameObject template, GameObject character)
        {
            int copied = 0;
            foreach ((Transform from, Transform to, string _) in EquipPointPairs(template, character))
            {
                Undo.RecordObject(to, "Match Super Item template");
                // In the editor the point is still a child of the character root, where the template places it too.
                if (to.parent == character.transform && from.parent == template.transform)
                    to.SetLocalPositionAndRotation(from.localPosition, from.localRotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(to);
                Component fromAttach = Attach(from), toAttach = Attach(to);
                if (fromAttach != null && toAttach != null)
                {
                    var source = new SerializedObject(fromAttach);
                    var target = new SerializedObject(toAttach);
                    foreach (string field in AttachFields)
                    {
                        SerializedProperty a = source.FindProperty(field), b = target.FindProperty(field);
                        if (a == null || b == null) continue;
                        CopyValue(a.Copy(), b.Copy());
                    }
                    target.ApplyModifiedProperties();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(toAttach);
                }
                copied++;
            }
            return copied;
        }

        private static Component Attach(Transform point) =>
            point != null ? point.GetComponents<MonoBehaviour>().FirstOrDefault(value => value != null && value.GetType().Name == "HumanoidParent") : null;

        // A Malbers reference field (BoolReference, Vector3Reference) as text, to compare the template's with the character's.
        private static string Constant(Component component, string field)
        {
            SerializedProperty property = new SerializedObject(component).FindProperty(field);
            if (property == null) return string.Empty;
            var values = new List<string>();
            SerializedProperty end = property.GetEndProperty();
            SerializedProperty it = property.Copy();
            bool enter = true;
            while (it.Next(enter) && !SerializedProperty.EqualContents(it, end))
            {
                enter = true;
                switch (it.propertyType)
                {
                    case SerializedPropertyType.Boolean: values.Add(it.boolValue.ToString()); break;
                    case SerializedPropertyType.Vector3: values.Add(it.vector3Value.ToString("F3")); enter = false; break;
                    case SerializedPropertyType.Float: values.Add(it.floatValue.ToString("F3")); break;
                    case SerializedPropertyType.ObjectReference: values.Add(it.objectReferenceValue != null ? it.objectReferenceValue.name : "-"); break;
                }
            }
            return string.Join("|", values);
        }

        // Copies a (nested) value property by walking both in step; the two sides have the same type.
        private static void CopyValue(SerializedProperty from, SerializedProperty to)
        {
            SerializedProperty fromEnd = from.GetEndProperty();
            bool enter = true;
            do
            {
                switch (from.propertyType)
                {
                    case SerializedPropertyType.Boolean: to.boolValue = from.boolValue; break;
                    case SerializedPropertyType.Float: to.floatValue = from.floatValue; break;
                    case SerializedPropertyType.Integer: to.intValue = from.intValue; break;
                    case SerializedPropertyType.Vector3: to.vector3Value = from.vector3Value; break;
                    case SerializedPropertyType.ObjectReference: to.objectReferenceValue = from.objectReferenceValue; break;
                }
                enter = from.propertyType != SerializedPropertyType.Vector3;
            } while (from.Next(enter) && to.Next(enter) && !SerializedProperty.EqualContents(from, fromEnd));
        }

        [System.Serializable]
        private sealed class ModesCopy
        {
            public List<Mode> modes = new List<Mode>();
        }

        // Deep copies of the template's modes (abilities are managed references, so a JSON round trip through Unity's own
        // serializer is the faithful copy), then the same remapping as below.
        private static int CopyModes(MAnimal from, MAnimal to, GameObject template, GameObject character)
        {
            if (from == null || to == null) return 0;
            string json = EditorJsonUtility.ToJson(new ModesCopy { modes = from.modes });
            var copy = new ModesCopy();
            EditorJsonUtility.FromJsonOverwrite(json, copy);
            Undo.RecordObject(to, "Match Super Item template");
            to.modes = copy.modes;
            EditorUtility.SetDirty(to);
            return RemapField(to, "modes", template, character);
        }

        [System.Serializable]
        private sealed class ConditionsCopy
        {
            public MalbersAnimations.Conditions.Conditions2 conditions;
        }

        private static int CopyConditions(SuperItemManager from, SuperItemManager to, GameObject template, GameObject character)
        {
            if (from == null || to == null) return 0;
            string json = EditorJsonUtility.ToJson(new ConditionsCopy { conditions = from.ActionConditions });
            var copy = new ConditionsCopy();
            EditorJsonUtility.FromJsonOverwrite(json, copy);
            Undo.RecordObject(to, "Match Super Item template");
            to.ActionConditions = copy.conditions;
            EditorUtility.SetDirty(to);
            return RemapField(to, "ActionConditions", template, character);
        }

        // Points anything in a copied field that referred to the template's own objects (its collider, a child audio
        // source) at the character's object with the same path and type.
        private static int RemapField(Component to, string field, GameObject template, GameObject character)
        {
            var target = new SerializedObject(to);
            int remapped = 0;
            SerializedProperty copied = target.FindProperty(field);
            SerializedProperty end = copied.GetEndProperty();
            SerializedProperty it = copied.Copy();
            while (it.Next(true) && !SerializedProperty.EqualContents(it, end))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                Object value = it.objectReferenceValue;
                GameObject owner = value as GameObject ?? (value as Component)?.gameObject;
                if (owner == null || owner.transform.root != template.transform) continue;
                it.objectReferenceValue = Remap(value, owner, template, character);
                remapped++;
            }
            target.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(to);
            return remapped;
        }

        private static Object Remap(Object value, GameObject owner, GameObject template, GameObject character)
        {
            string path = AnimationUtility.CalculateTransformPath(owner.transform, template.transform);
            Transform match = string.IsNullOrEmpty(path) ? character.transform : character.transform.Find(path);
            // A child the character keeps elsewhere: the first descendant with that name.
            if (match == null)
                match = character.GetComponentsInChildren<Transform>(true).FirstOrDefault(value2 => value2.name == owner.name);
            if (match == null) return null;
            return value is GameObject ? match.gameObject : (Object)match.GetComponent(value.GetType());
        }
    }
}
