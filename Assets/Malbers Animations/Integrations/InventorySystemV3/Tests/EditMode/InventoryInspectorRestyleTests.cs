using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Inspector restyle (IR): show-if rules, one Malbers-style inspector per type, every field reachable, no dirtying.</summary>
    public sealed class InventoryInspectorRestyleTests
    {
        public enum ProbeMode { First, Second, Third }

        [Serializable]
        public sealed class ProbeRow
        {
            public ProbeMode mode;
            [InventoryShowIf(nameof(mode), ProbeMode.Second)] public int onlySecond;
        }

        public sealed class ShowIfProbe : ScriptableObject
        {
            public bool toggle;
            public ProbeMode mode;
            public Object reference;
            public string text;
            public int count;
            public float amount;
            public List<int> list = new List<int>();
            public List<ProbeRow> rows = new List<ProbeRow>();
            [InventoryShowIf(nameof(toggle))] public int whenToggle;
            [InventoryShowIf(nameof(toggle), false)] public int whenNotToggle;
            [InventoryShowIf(nameof(mode), ProbeMode.Second, ProbeMode.Third)] public int whenSecondOrThird;
            [InventoryShowIf(nameof(mode), ProbeMode.First, Not = true)] public int whenNotFirst;
            [InventoryShowIf(nameof(reference), InventoryShowWhen.NotSet)] public int whenNoReference;
            [InventoryShowIf(nameof(text))] public int whenText;
            [InventoryShowIf(nameof(count))] public int whenCount;
            [InventoryShowIf(nameof(amount))] public int whenAmount;
            [InventoryShowIf(nameof(list))] public int whenList;
            [InventoryShowIf(nameof(toggle)), InventoryShowIf(nameof(count))] public int whenBoth;
            [InventoryShowIf(nameof(toggle), Grey = true)] public int greyUnlessToggle;
            [InventoryShowIf(nameof(toggle)), UnityEngine.Range(1f, 5f)] public float ranged = 2f;
        }

        private static readonly string[] HiddenRuntimeHelpers =
        {
            "InventoryQuestForgeObjectiveWatcher", "Watcher", "InventoryHoldButton"
        };

        private readonly List<Object> cleanup = new List<Object>();
        private Scene scene;

        [SetUp]
        public void SetUp() => scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [TearDown]
        public void TearDown()
        {
            InventoryV3Inspector.Requested = null;
            foreach (GameObject root in scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects() : Array.Empty<GameObject>())
                if (root != null) Object.DestroyImmediate(root);
            foreach (Object value in cleanup.AsEnumerable().Reverse()) if (value != null) Object.DestroyImmediate(value);
            cleanup.Clear();
        }

        private T Track<T>(T value) where T : Object { cleanup.Add(value); return value; }

        private bool Shown(SerializedObject so, string name) => InventoryShowIf.IsShown(so.FindProperty(name), out _);

        [Test]
        public void ShowIf_EverySourceKind()
        {
            var probe = Track(ScriptableObject.CreateInstance<ShowIfProbe>());
            var so = new SerializedObject(probe);
            Assert.That(Shown(so, "whenToggle"), Is.False);
            Assert.That(Shown(so, "whenNotToggle"), Is.True);
            Assert.That(Shown(so, "whenSecondOrThird"), Is.False);
            Assert.That(Shown(so, "whenNotFirst"), Is.False);
            Assert.That(Shown(so, "whenNoReference"), Is.True);
            Assert.That(Shown(so, "whenText"), Is.False);
            Assert.That(Shown(so, "whenCount"), Is.False);
            Assert.That(Shown(so, "whenAmount"), Is.False);
            Assert.That(Shown(so, "whenList"), Is.False);

            probe.toggle = true; probe.mode = ProbeMode.Third; probe.reference = probe; probe.text = "x";
            probe.count = 2; probe.amount = 0.5f; probe.list.Add(1);
            so.Update();
            Assert.That(Shown(so, "whenToggle"), Is.True);
            Assert.That(Shown(so, "whenNotToggle"), Is.False);
            Assert.That(Shown(so, "whenSecondOrThird"), Is.True);
            Assert.That(Shown(so, "whenNotFirst"), Is.True);
            Assert.That(Shown(so, "whenNoReference"), Is.False);
            Assert.That(Shown(so, "whenText"), Is.True);
            Assert.That(Shown(so, "whenCount"), Is.True);
            Assert.That(Shown(so, "whenAmount"), Is.True);
            Assert.That(Shown(so, "whenList"), Is.True);
        }

        [Test]
        public void ShowIf_SeveralRulesAreAnded_AndGreyKeepsTheFieldVisible()
        {
            var probe = Track(ScriptableObject.CreateInstance<ShowIfProbe>());
            probe.toggle = true;
            var so = new SerializedObject(probe);
            Assert.That(Shown(so, "whenBoth"), Is.False, "count is still 0");
            probe.count = 1; so.Update();
            Assert.That(Shown(so, "whenBoth"), Is.True);

            probe.toggle = false; so.Update();
            Assert.That(InventoryShowIf.IsShown(so.FindProperty("greyUnlessToggle"), out bool greyed), Is.True);
            Assert.That(greyed, Is.True);
        }

        [Test]
        public void ShowIf_WorksInsideListRows()
        {
            var probe = Track(ScriptableObject.CreateInstance<ShowIfProbe>());
            probe.rows.Add(new ProbeRow { mode = ProbeMode.First });
            probe.rows.Add(new ProbeRow { mode = ProbeMode.Second });
            var so = new SerializedObject(probe);
            Assert.That(Shown(so, "rows.Array.data[0].onlySecond"), Is.False);
            Assert.That(Shown(so, "rows.Array.data[1].onlySecond"), Is.True);
        }

        [Test]
        public void ShowIf_DrawerRunsFirst_SoRangeAndMinStillApply()
        {
            var probe = Track(ScriptableObject.CreateInstance<ShowIfProbe>());
            var so = new SerializedObject(probe);
            Type utility = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.ScriptAttributeUtility");
            MethodInfo getHandler = utility?.GetMethod("GetHandler", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                null, new[] { typeof(SerializedProperty) }, null);
            if (getHandler == null) Assert.Ignore("Unity's drawer lookup is not reachable in this version.");
            object handler = getHandler.Invoke(null, new object[] { so.FindProperty("ranged") });
            FieldInfo drawers = handler.GetType().GetField("m_PropertyDrawers", BindingFlags.Instance | BindingFlags.NonPublic);
            if (drawers == null) Assert.Ignore("Unity's drawer list is not reachable in this version.");
            var list = ((System.Collections.IEnumerable)drawers.GetValue(handler)).Cast<object>().ToList();
            Assert.That(list.First(), Is.InstanceOf<InventoryShowIfDrawer>());
        }

        private static IEnumerable<Type> V3Types() => AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.GetName().Name.Contains("Tests"))
            .SelectMany(assembly => { try { return assembly.GetTypes(); } catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); } })
            .Where(type => type.Namespace != null && type.Namespace.StartsWith("MalbersAnimations.InventorySystem.V3", StringComparison.Ordinal)
                && !type.Namespace.Contains(".Editor") && !type.Namespace.Contains(".Dev.") /* development tools never ship */ && !type.IsAbstract && !type.IsGenericTypeDefinition
                && (typeof(MonoBehaviour).IsAssignableFrom(type) || typeof(ScriptableObject).IsAssignableFrom(type))
                && !HiddenRuntimeHelpers.Contains(type.Name));

        private Object Create(Type type)
        {
            if (typeof(ScriptableObject).IsAssignableFrom(type)) return Track(ScriptableObject.CreateInstance(type));
            var host = new GameObject(type.Name);
            Component component = host.AddComponent(type);
            if (component != null) return component;
            // A [RequireComponent] on an abstract type (Graphic) can't be met automatically: give it an Image first.
            Type image = Type.GetType("UnityEngine.UI.Image, UnityEngine.UI");
            if (image != null) host.AddComponent(image);
            return host.AddComponent(type);
        }

        [Test]
        public void EveryComponentAndAsset_HasAMalbersStyleInspector()
        {
            var missing = new List<string>();
            foreach (Type type in V3Types())
            {
                Object value = Create(type);
                if (value == null) { missing.Add(type.Name + " (could not be created)"); continue; }
                UnityEditor.Editor editor = Track(UnityEditor.Editor.CreateEditor(value));
                if (!(editor is InventoryV3Inspector)) missing.Add($"{type.Name} → {editor?.GetType().Name ?? "none"}");
            }
            Assert.That(missing, Is.Empty, string.Join("\n", missing));
        }

        [Test]
        public void EveryInspector_DrawsEveryTab_ReachesEveryField_AndNeverDirtiesItsTarget()
        {
            var problems = new List<string>();
            int drawn = 0;
            var window = Track(ScriptableObject.CreateInstance<InspectorHarnessWindow>());
            window.ShowUtility();
            window.position = new Rect(-4000, -4000, 420, 600);
            try
            {
                foreach (Type type in V3Types())
                {
                    Object value = Create(type);
                    if (value == null) continue;
                    if (!(UnityEditor.Editor.CreateEditor(value) is InventoryV3Inspector editor)) continue;
                    Track(editor);

                    SerializedProperty expand = editor.serializedObject.GetIterator();
                    while (expand.NextVisible(true)) expand.isExpanded = true;
                    EditorUtility.ClearDirty(value);

                    InventoryV3Inspector.Requested = new HashSet<string>();
                    window.Editor = editor;
                    window.Failure = null;
                    for (int tab = 0; tab < editor.TabCountForTests; tab++)
                    {
                        window.Tab = tab;
                        window.SendEvent(new Event { type = EventType.Layout });
                        window.SendEvent(new Event { type = EventType.Repaint });
                        if (window.Failure != null) problems.Add($"{type.Name} tab {tab}: {window.Failure}");
                    }

                    if (InventoryV3Inspector.Requested.Count > 0) drawn++;
                    var unreachable = new List<string>();
                    SerializedProperty iterator = editor.serializedObject.GetIterator();
                    bool enter = true;
                    while (iterator.NextVisible(enter))
                    {
                        enter = false;
                        if (iterator.name == "m_Script") continue;
                        if (!InventoryV3Inspector.Requested.Contains(iterator.name) && !editor.Omitted.Contains(iterator.name))
                            unreachable.Add(iterator.name);
                    }
                    if (unreachable.Count > 0) problems.Add($"{type.Name} never draws: {string.Join(", ", unreachable)}");
                    if (EditorUtility.IsDirty(value)) problems.Add($"{type.Name}: drawing the inspector dirtied it");
                }
            }
            finally
            {
                window.Close();
            }
            Assert.That(drawn, Is.GreaterThan(100), "The harness must actually run each inspector's GUI.");
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        /// <summary>Hosts an inspector so its IMGUI can run inside a test.</summary>
        public sealed class InspectorHarnessWindow : EditorWindow
        {
            public InventoryV3Inspector Editor;
            public int Tab;
            public string Failure;

            private void OnGUI()
            {
                if (Editor == null) return;
                try { Editor.DrawTabForTests(Tab); }
                catch (ExitGUIException) { throw; }
                catch (Exception e) { Failure = e.GetType().Name + ": " + e.Message; }
            }
        }
    }
}
