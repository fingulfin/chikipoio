using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The shared automatic inspector, for prefab wiring and small helpers. Fields are split into tabs by type: object
    /// references go to References, UnityEvents to Events, everything else to Settings. Empty tabs are not shown, and with
    /// six fields or fewer there are no tabs. Each [Header] starts a new group. A <c>theme</c> set by a Theme Scope is
    /// shown greyed. The description comes from <see cref="InventoryDescriptionAttribute"/>.
    /// <para>Use: <c>[CustomEditor(typeof(MyComponent)), CanEditMultipleObjects] sealed class MyComponentEditor : InventoryV3AutoInspector {}</c></para>
    /// </summary>
    public abstract class InventoryV3AutoInspector : InventoryV3Inspector
    {
        private enum Kind { Settings, References, Events }

        private const int TabThreshold = 6;
        private List<(string name, Kind kind, bool header)> layout;
        private string[] tabs;
        private Kind[] tabKinds;

        /// <summary>Fields set by the Production UI builder at runtime: shown read-only in an Advanced foldout.</summary>
        protected virtual string[] BuilderSet => Array.Empty<string>();

        private InventoryDescriptionAttribute Attribute => target.GetType().GetCustomAttribute<InventoryDescriptionAttribute>(false);

        protected override string Description =>
            Attribute?.Text ?? ObjectNames.NicifyVariableName(target.GetType().Name.Replace("Inventory", string.Empty));

        protected override string Note => Attribute != null && Attribute.PrefabWiring
            ? "Built by the Production UI builder. Rebuild the prefab rather than editing these by hand."
            : null;

        protected override string[] Tabs
        {
            get
            {
                Build();
                return tabs;
            }
        }

        private void Build()
        {
            if (layout != null) return;
            layout = new List<(string, Kind, bool)>();
            Type type = target.GetType();
            SerializedProperty iterator = serializedObject.GetIterator();
            bool enter = true;
            while (iterator.NextVisible(enter))
            {
                enter = false;
                if (iterator.name == "m_Script" || BuilderSet.Contains(iterator.name)) continue;
                FieldInfo field = InventoryShowIf.FieldOf(iterator);
                bool header = field?.GetCustomAttribute<HeaderAttribute>() != null;
                layout.Add((iterator.name, KindOf(iterator, field), header));
            }
            var used = new List<Kind>();
            foreach (Kind kind in new[] { Kind.Settings, Kind.References, Kind.Events })
                if (layout.Any(entry => entry.kind == kind)) used.Add(kind);
            tabKinds = layout.Count <= TabThreshold ? null : used.ToArray();
            tabs = tabKinds == null || tabKinds.Length < 2 ? null : tabKinds.Select(kind => kind.ToString()).ToArray();
            if (tabs != null && tabKinds[0] == Kind.Settings) tabs[0] = "General";
        }

        private static Kind KindOf(SerializedProperty property, FieldInfo field)
        {
            Type type = field?.FieldType;
            if (type != null && typeof(UnityEventBase).IsAssignableFrom(type)) return Kind.Events;
            if (property.propertyType == SerializedPropertyType.ObjectReference) return Kind.References;
            if (property.isArray && property.propertyType != SerializedPropertyType.String && type != null)
            {
                Type element = type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : null;
                if (element != null && typeof(UnityEngine.Object).IsAssignableFrom(element)) return Kind.References;
            }
            return Kind.Settings;
        }

        protected override void DrawTab(int tab)
        {
            Build();
            if (layout.Count == 0 && BuilderSet.Length == 0)
            {
                Hint("Nothing to set up. This component works on its own.");
                return;
            }

            IEnumerable<(string name, Kind kind, bool header)> shown = tabKinds == null
                ? layout
                : layout.Where(entry => entry.kind == tabKinds[Mathf.Clamp(tab, 0, tabKinds.Length - 1)]);
            var group = new List<string>();
            foreach ((string name, Kind kind, bool header) in shown)
            {
                if (header && group.Count > 0) { DrawGroup(group); group = new List<string>(); }
                group.Add(name);
            }
            if (group.Count > 0) DrawGroup(group);

            if (BuilderSet.Length > 0 && (tabKinds == null || tab == 0) && Foldout(BuilderSet[0], "Advanced"))
                Group(() =>
                {
                    Hint("Set by the Production UI builder at runtime.");
                    using (new EditorGUI.DisabledScope(true))
                        foreach (string name in BuilderSet) Field(name);
                });
        }

        private void DrawGroup(List<string> names) => Group(() =>
        {
            foreach (string name in names)
            {
                if (name == "theme") ThemeField(name);
                else Field(name);
            }
        });
    }
}
