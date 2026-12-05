using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Base for every Inventory V3 inspector, in the Malbers Animal Controller style: a description bar, problems only when
    /// there are any, toolbar tabs, untitled helpBox groups and a play-mode readout. The selected tab is remembered per
    /// component type for the editor session, so selecting objects never dirties a scene or prefab.
    /// <para>
    /// Draw fields with <see cref="Field"/>. It honours <see cref="InventoryShowIfAttribute"/>, logs a name that doesn't exist
    /// (never skips it silently), and for editor-side conditions takes <c>show:</c> so the field still counts as drawn.
    /// </para>
    /// </summary>
    public abstract class InventoryV3Inspector : UnityEditor.Editor
    {
        private static readonly HashSet<string> reportedMissing = new HashSet<string>();

        /// <summary>Set by tests: every property name an inspector asks for while drawing.</summary>
        public static HashSet<string> Requested;

        /// <summary>A short phrase in Malbers' voice, with no full stop: "Rolls a loot table when this creature dies".</summary>
        protected abstract string Description { get; }

        /// <summary>The tab names, General first and Events last. Null or one name draws no tab strip.</summary>
        protected virtual string[] Tabs => null;

        /// <summary>Draws the body of one tab.</summary>
        protected abstract void DrawTab(int tab);

        /// <summary>Problems to show under the description bar. Only shown when there are any.</summary>
        protected virtual InventoryV3ValidationResult Validate(Object value) => null;

        /// <summary>Read-only runtime state, drawn in a trailing box during Play Mode. Return false when there is none.</summary>
        protected virtual bool HasRuntime => false;
        protected virtual void DrawRuntime() { }

        /// <summary>Serialized fields this inspector deliberately never draws (legacy or internal), for the coverage test.</summary>
        public virtual IEnumerable<string> Omitted => Array.Empty<string>();

        /// <summary>A grey line under the description bar, for notes such as prefab wiring.</summary>
        protected virtual string Note => null;

        private string TabKey => "InventoryV3.Inspector.Tab." + target.GetType().FullName;

        protected int SelectedTab
        {
            get => SessionState.GetInt(TabKey, 0);
            set => SessionState.SetInt(TabKey, value);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            InventoryV3InspectorStyle.DrawDescription(Description);
            if (!string.IsNullOrEmpty(Note)) Hint(Note);
            DrawProblems();

            string[] tabs = Tabs;
            int tab = 0;
            if (tabs != null && tabs.Length > 1)
            {
                tab = Mathf.Clamp(SelectedTab, 0, tabs.Length - 1);
                int chosen = InventoryV3InspectorStyle.Tabs(tab, tabs);
                if (chosen != tab) SelectedTab = tab = chosen;
            }
            DrawTab(tab);

            if (HasRuntime && Application.isPlaying && !serializedObject.isEditingMultipleObjects)
            {
                using (new GUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField("Runtime", EditorStyles.boldLabel);
                    using (new EditorGUI.DisabledScope(true)) DrawRuntime();
                }
                Repaint();
            }
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>Draws one tab for tests, without the description bar or tab strip.</summary>
        public void DrawTabForTests(int tab)
        {
            serializedObject.Update();
            DrawTab(tab);
            serializedObject.ApplyModifiedProperties();
        }

        public int TabCountForTests => Math.Max(1, Tabs?.Length ?? 1);

        private void DrawProblems()
        {
            foreach (Object value in targets)
            {
                InventoryV3ValidationResult result = Validate(value);
                if (result == null) continue;
                foreach (InventoryV3ValidationIssue issue in result.Issues)
                    EditorGUILayout.HelpBox(issue.Message, Severity(issue.Severity));
            }
        }

        private static MessageType Severity(InventoryV3IssueSeverity severity)
        {
            switch (severity)
            {
                case InventoryV3IssueSeverity.Error: return MessageType.Error;
                case InventoryV3IssueSeverity.Warning: return MessageType.Warning;
                default: return MessageType.Info;
            }
        }

        // ---------------------------------------------------------------- fields

        /// <summary>The property called <paramref name="name"/>. A name that doesn't exist is logged once, never skipped silently.</summary>
        protected SerializedProperty Find(string name)
        {
            Requested?.Add(name);
            SerializedProperty property = serializedObject.FindProperty(name);
            if (property == null && reportedMissing.Add(GetType().Name + "." + name))
                Debug.LogError($"{GetType().Name}: '{target.GetType().Name}' has no serialized field called '{name}'.", target);
            return property;
        }

        /// <summary>
        /// Draws a property with its tooltip. <paramref name="show"/> is for editor-side conditions: pass the condition here
        /// instead of wrapping the call in an if, so the field still counts as reachable.
        /// </summary>
        protected void Field(string name, string label = null, bool show = true)
        {
            SerializedProperty property = Find(name);
            if (property == null || !show) return;
            if (!InventoryShowIf.IsShown(property, out bool greyed)) return;
            using (new EditorGUI.DisabledScope(greyed))
            {
                if (label == null) EditorGUILayout.PropertyField(property, true);
                else EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip), true);
            }
        }

        /// <summary>Several fields in order.</summary>
        protected void Fields(params string[] names)
        {
            foreach (string name in names) Field(name);
        }

        /// <summary>A field shown greyed out, with a note saying what drives it.</summary>
        protected void DrivenField(string name, string reason, bool driven = true, string label = null)
        {
            SerializedProperty property = Find(name);
            if (property == null) return;
            if (!driven) { Field(name, label); return; }
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(property, label == null ? null : new GUIContent(label, property.tooltip), true);
            Hint(reason);
        }

        /// <summary>A field that is filled in automatically when left empty: shows <paramref name="auto"/> as a grey hint while it is.</summary>
        protected void AutoField(string name, string auto, string label = null, bool show = true)
        {
            Field(name, label, show);
            SerializedProperty property = serializedObject.FindProperty(name);
            if (show && property != null && !property.hasMultipleDifferentValues && !InventoryShowIf.IsSet(property)
                && InventoryShowIf.IsShown(property, out _))
                Hint("Empty: " + auto);
        }

        /// <summary>Every visible serialized field not drawn elsewhere, in declaration order.</summary>
        protected void RemainingFields(params string[] except)
        {
            SerializedProperty iterator = serializedObject.GetIterator();
            bool enter = true;
            while (iterator.NextVisible(enter))
            {
                enter = false;
                if (iterator.name == "m_Script" || except.Contains(iterator.name)) continue;
                Field(iterator.name);
            }
        }

        /// <summary>The locked stable-ID row, with Generate and a confirmed Change.</summary>
        protected void StableId(string name, string label = "Stable ID")
        {
            SerializedProperty id = Find(name);
            if (id == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(id, new GUIContent(label, "Persistence identity. It is locked during normal authoring."));
                bool single = !serializedObject.isEditingMultipleObjects;
                if (string.IsNullOrWhiteSpace(id.stringValue))
                {
                    using (new EditorGUI.DisabledScope(!single))
                        if (GUILayout.Button("Generate", EditorStyles.miniButton, GUILayout.Width(66))) NewId(id, "Generate");
                }
                else if (single && GUILayout.Button("Change…", EditorStyles.miniButton, GUILayout.Width(66)) &&
                    EditorUtility.DisplayDialog("Change stable ID?",
                        "This can break saves and every ID-based link. Find References first and update each one.",
                        "Change it", "Cancel"))
                    NewId(id, "Change");
            }
        }

        private void NewId(SerializedProperty id, string verb)
        {
            Undo.RecordObject(target, verb + " Inventory V3 stable ID");
            id.stringValue = Guid.NewGuid().ToString("N");
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>A string field drawn as a popup of <paramref name="options"/>. A value not in the list is kept and shown.</summary>
        protected void StringPopup(string name, IReadOnlyList<string> options, string label = null, bool show = true)
        {
            SerializedProperty property = Find(name);
            if (property == null || !show || !InventoryShowIf.IsShown(property, out _)) return;
            if (options == null || options.Count == 0 || property.hasMultipleDifferentValues) { Field(name, label); return; }
            var list = options.Where(option => !string.IsNullOrEmpty(option)).Distinct().ToList();
            if (!string.IsNullOrEmpty(property.stringValue) && !list.Contains(property.stringValue)) list.Insert(0, property.stringValue);
            list.Insert(0, "(none)");
            int index = Mathf.Max(0, list.IndexOf(property.stringValue));
            var content = new GUIContent(label ?? property.displayName, property.tooltip);
            int chosen = EditorGUILayout.Popup(content, index, list.Select(option => new GUIContent(option)).ToArray());
            if (chosen != index) property.stringValue = chosen == 0 ? string.Empty : list[chosen];
        }

        /// <summary>A string item id drawn as a popup of every Inventory Item Definition in the project.</summary>
        protected void ItemIdPopup(string name, string label = null, bool show = true) =>
            StringPopup(name, InventoryV3InspectorLookups.ItemIds, label, show);

        // ---------------------------------------------------------------- layout

        /// <summary>An untitled helpBox group, as Malbers stacks them.</summary>
        protected static void Group(Action body)
        {
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
                body();
        }

        /// <summary>A helpBox group with a bold sub-label, for a box that holds two kinds of thing.</summary>
        protected static void Group(string label, Action body)
        {
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
                body();
            }
        }

        /// <summary>A Malbers foldout header whose open state lives on <paramref name="anchor"/>'s isExpanded.</summary>
        protected bool Foldout(string anchor, string title)
        {
            SerializedProperty property = Find(anchor);
            if (property == null) return false;
            property.isExpanded = InventoryV3InspectorStyle.Foldout(property.isExpanded, title);
            return property.isExpanded;
        }

        /// <summary>A grey wrapped note.</summary>
        protected static void Hint(string text) => EditorGUILayout.LabelField(text, InventoryV3InspectorStyle.HintStyle);

        protected static void Info(string text) => EditorGUILayout.HelpBox(text, MessageType.Info);
        protected static void Warning(string text) => EditorGUILayout.HelpBox(text, MessageType.Warning);

        /// <summary>A row of small buttons in its own group.</summary>
        protected static void Tools(params (string label, bool enabled, Action action)[] buttons)
        {
            Group(() =>
            {
                using (new GUILayout.HorizontalScope())
                {
                    foreach ((string label, bool enabled, Action action) in buttons)
                    {
                        using (new EditorGUI.DisabledScope(!enabled))
                            if (GUILayout.Button(label, InventoryV3InspectorStyle.ToolButton)) action();
                    }
                }
            });
        }

        /// <summary>A disabled read-only line for play-mode readouts.</summary>
        protected static void Readout(string label, object value) => EditorGUILayout.LabelField(label, value?.ToString() ?? "—");

        /// <summary>A theme field: greyed with a note when a Theme Scope above this object sets it.</summary>
        protected void ThemeField(string name)
        {
            InventoryThemeScope scope = Single && target is Component component ? component.GetComponentInParent<InventoryThemeScope>(true) : null;
            if (scope != null && scope.Theme != null)
                DrivenField(name, $"Set by the Theme Scope on '{scope.name}'.");
            else
                Field(name);
        }

        protected bool Single => !serializedObject.isEditingMultipleObjects;
    }

    /// <summary>Cached project lookups for inspector popups.</summary>
    public static class InventoryV3InspectorLookups
    {
        private static string[] itemIds;

        static InventoryV3InspectorLookups() => EditorApplication.projectChanged += () => itemIds = null;

        public static IReadOnlyList<string> ItemIds => itemIds ??= AssetDatabase.FindAssets("t:InventoryItemDefinition")
            .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(item => item != null && !string.IsNullOrWhiteSpace(item.ItemId))
            .Select(item => item.ItemId).Distinct().OrderBy(id => id).ToArray();
    }
}
