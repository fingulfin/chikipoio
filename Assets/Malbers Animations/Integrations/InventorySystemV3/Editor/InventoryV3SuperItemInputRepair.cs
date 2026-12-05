using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Items;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Super Item connects each item action to an input button by name (the Super Item Manager's Actions Input table,
    /// for example "Attack Light" → "Light Attack"). A character set up before Super Item may lack those buttons, and
    /// then its weapons cannot attack. This finds such gaps and copies the missing buttons and table rows from the
    /// Animal Controller's "Human Player (Super Item)" template. Only the character's own components change.
    /// </summary>
    public static class InventoryV3SuperItemInputRepair
    {
        public const string TemplatePath = "Assets/Malbers Animations/Animal Controller/Human/Human Player (Super Item).prefab";
        private const string DemoPlayerName = "Steve Player (Inventory V3)";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Repair Super Item Inputs On Selected Player")]
        private static void RepairSelected()
        {
            GameObject player = Selection.activeGameObject != null ? Selection.activeGameObject : GameObject.Find(DemoPlayerName);
            Debug.Log("[Inventory V3] " + Repair(player));
        }

        /// <summary>Input names the character's Super Item actions use that its input buttons do not provide.</summary>
        public static List<string> MissingInputs(GameObject player)
        {
            var missing = new List<string>();
            SuperItemManager manager = player != null ? player.GetComponent<SuperItemManager>() : null;
            if (manager == null || manager.ActionsInput == null) return missing;
            HashSet<string> buttons = ButtonNames(InputLink(player));
            foreach (var row in manager.ActionsInput)
            {
                string input = row?.value?.Value;
                if (!string.IsNullOrEmpty(input) && !buttons.Contains(input) && !missing.Contains(input)) missing.Add(input);
            }
            return missing;
        }

        /// <summary>Copies missing input buttons and Actions Input rows from the Super Item template. Returns a summary.</summary>
        public static string Repair(GameObject player)
        {
            if (player == null) return "no player selected.";
            SuperItemManager manager = player.GetComponent<SuperItemManager>();
            MonoBehaviour link = InputLink(player);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePath);
            if (manager == null || link == null || template == null) return "the player needs a Super Item Manager and an MInputLink, and the template must exist.";
            MonoBehaviour templateLink = InputLink(template);
            SuperItemManager templateManager = template.GetComponent<SuperItemManager>();
            var added = new List<string>();

            // Actions Input rows the template has and the player lacks (by action ID).
            var managerSo = new SerializedObject(manager);
            var templateManagerSo = new SerializedObject(templateManager);
            SerializedProperty rows = managerSo.FindProperty("ActionsInput");
            SerializedProperty templateRows = templateManagerSo.FindProperty("ActionsInput");
            for (int i = 0; i < templateRows.arraySize; i++)
            {
                SerializedProperty source = templateRows.GetArrayElementAtIndex(i);
                Object id = source.FindPropertyRelative("ID").objectReferenceValue;
                bool present = false;
                for (int j = 0; j < rows.arraySize && !present; j++)
                    present = rows.GetArrayElementAtIndex(j).FindPropertyRelative("ID").objectReferenceValue == id;
                if (present || id == null) continue;
                rows.InsertArrayElementAtIndex(rows.arraySize);
                Copy(source, rows.GetArrayElementAtIndex(rows.arraySize - 1));
                added.Add("row " + id.name);
            }
            managerSo.ApplyModifiedProperties();

            // Input buttons the player's rows now name but its input link lacks.
            var linkSo = new SerializedObject(link);
            var templateLinkSo = new SerializedObject(templateLink);
            SerializedProperty buttons = linkSo.FindProperty("m_MapButtons").GetArrayElementAtIndex(0).FindPropertyRelative("buttons");
            SerializedProperty templateButtons = templateLinkSo.FindProperty("m_MapButtons").GetArrayElementAtIndex(0).FindPropertyRelative("buttons");
            foreach (string input in MissingInputs(player))
            {
                for (int i = 0; i < templateButtons.arraySize; i++)
                {
                    SerializedProperty source = templateButtons.GetArrayElementAtIndex(i);
                    if (source.FindPropertyRelative("name").stringValue != input) continue;
                    buttons.InsertArrayElementAtIndex(buttons.arraySize);
                    Copy(source, buttons.GetArrayElementAtIndex(buttons.arraySize - 1));
                    added.Add("button " + input);
                    break;
                }
            }
            linkSo.ApplyModifiedProperties();
            if (WidenLightAttackWindow(player)) added.Add("light-attack release window");

            if (added.Count > 0) EditorUtility.SetDirty(player);
            List<string> still = MissingInputs(player);
            return (added.Count == 0 ? "Super Item inputs already match." : "added " + string.Join(", ", added) + ".") +
                   (still.Count > 0 ? " Still missing: " + string.Join(", ", still) : string.Empty);
        }

        /// <summary>
        /// The template's Light Attack fires only when Action1 is released within 0.15 s. A mouse click is that quick;
        /// a trigger pull usually is not, so on a gamepad most light attacks were dropped (anything between 0.15 s and the
        /// Heavy Attack's 0.5 s hold did nothing). Widen the window to just under the heavy hold: release before it for a
        /// light attack, hold through it for a heavy one. Returns true when the value changed.
        /// </summary>
        public static bool WidenLightAttackWindow(GameObject player)
        {
            MonoBehaviour link = InputLink(player);
            if (link == null) return false;
            var so = new SerializedObject(link);
            SerializedProperty buttons = so.FindProperty("m_MapButtons").GetArrayElementAtIndex(0).FindPropertyRelative("buttons");
            SerializedProperty light = null, heavy = null;
            for (int i = 0; i < buttons.arraySize; i++)
            {
                SerializedProperty button = buttons.GetArrayElementAtIndex(i);
                string name = button.FindPropertyRelative("name").stringValue;
                if (name == "Light Attack") light = button;
                else if (name == "Heavy Attack") heavy = button;
            }
            if (light == null) return false;
            float heavyHold = heavy != null ? heavy.FindPropertyRelative("LongPressTime.ConstantValue").floatValue : 0.5f;
            float window = Mathf.Max(0.15f, heavyHold - 0.05f);
            SerializedProperty upFailed = light.FindPropertyRelative("InputUpFailed.ConstantValue");
            light.FindPropertyRelative("InputUpFailed.UseConstant").boolValue = true;
            if (Mathf.Approximately(upFailed.floatValue, window)) return false;
            upFailed.floatValue = window;
            so.ApplyModifiedProperties();
            return true;
        }

        private static MonoBehaviour InputLink(GameObject target) =>
            target != null ? target.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "MInputLink") : null;

        private static HashSet<string> ButtonNames(MonoBehaviour link)
        {
            var names = new HashSet<string>();
            if (link == null) return names;
            SerializedProperty maps = new SerializedObject(link).FindProperty("m_MapButtons");
            for (int m = 0; m < maps.arraySize; m++)
            {
                SerializedProperty buttons = maps.GetArrayElementAtIndex(m).FindPropertyRelative("buttons");
                for (int b = 0; b < buttons.arraySize; b++) names.Add(buttons.GetArrayElementAtIndex(b).FindPropertyRelative("name").stringValue);
            }
            return names;
        }

        /// <summary>Copies a serialized value tree from one object to another, field by field.</summary>
        private static void Copy(SerializedProperty source, SerializedProperty target)
        {
            SerializedProperty it = source.Copy();
            SerializedProperty end = source.GetEndProperty();
            string root = source.propertyPath;
            bool enter = true;
            while (it.Next(enter) && !SerializedProperty.EqualContents(it, end))
            {
                enter = true;
                SerializedProperty to = target.serializedObject.FindProperty(target.propertyPath + it.propertyPath.Substring(root.Length));
                if (to == null) continue;
                switch (it.propertyType)
                {
                    case SerializedPropertyType.ArraySize: to.intValue = it.intValue; break;
                    case SerializedPropertyType.Integer: to.longValue = it.longValue; break;
                    case SerializedPropertyType.Boolean: to.boolValue = it.boolValue; break;
                    case SerializedPropertyType.Float: to.doubleValue = it.doubleValue; break;
                    case SerializedPropertyType.String: to.stringValue = it.stringValue; break;
                    case SerializedPropertyType.Enum: to.enumValueIndex = it.enumValueIndex; break;
                    case SerializedPropertyType.ObjectReference: to.objectReferenceValue = it.objectReferenceValue; break;
                    case SerializedPropertyType.ManagedReference: to.managedReferenceValue = it.managedReferenceValue; enter = false; break;
                }
            }
        }
    }
}
