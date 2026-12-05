using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Runtime theme switching on the production UI (v2) prefab: the open window, the HUD and hotbar, toasts, and the
    /// station window recolour on the same frame, and edits to the theme asset follow at once (THEMES_PLAN.md, TH06).
    /// </summary>
    public sealed class InventoryThemePlayModeTests
    {
        private const string PrefabPath = "Assets/Malbers Animations/Integrations/InventorySystemV3/Prefabs/InventoryV3ProductionUI_v2.prefab";

        private IDisposable storageScope;
        private string storageRoot;
        private GameObject instance;
        private Scene scene;
        private readonly List<Object> created = new List<Object>();

        [UnitySetUp]
        public IEnumerator CreateUi()
        {
            string identity = Guid.NewGuid().ToString("N");
            storageRoot = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", identity);
            Directory.CreateDirectory(storageRoot);
            storageScope = InventoryStorageEnvironment.PushScope(storageRoot, $"InventoryV3.Tests.{identity}");
            scene = SceneManager.CreateScene("Inventory V3 Themes " + identity);
            SceneManager.SetActiveScene(scene);
            // Earlier suites can leave the demo scene loaded; one inventory UI at a time.
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene other = SceneManager.GetSceneAt(i);
                if (other != scene && other.isLoaded) yield return SceneManager.UnloadSceneAsync(other);
            }
            new GameObject("Camera", typeof(Camera)).tag = "MainCamera";
            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.That(prefab, Is.Not.Null, "Build the production UI v2 prefab first.");
            instance = Object.Instantiate(prefab);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator DestroyUi()
        {
            if (instance != null) Object.Destroy(instance);
            foreach (Object value in created) if (value != null) Object.Destroy(value);
            created.Clear();
            yield return null;
            if (scene.IsValid()) yield return SceneManager.UnloadSceneAsync(scene);
            storageScope?.Dispose();
            try { if (Directory.Exists(storageRoot)) Directory.Delete(storageRoot, true); } catch (IOException) { }
        }

        private InventoryUITheme Distinct(InventoryUITheme source)
        {
            InventoryUITheme theme = Object.Instantiate(source);
            created.Add(theme);
            int i = 0;
            foreach (InventoryThemeColor role in InventoryThemeColors.All)
            {
                i++;
                theme.SetColor(role, new Color((i * 61 % 251) / 255f, (i * 89 % 241) / 255f, (i * 37 % 233) / 255f,
                    role == InventoryThemeColor.Rule || role == InventoryThemeColor.Dim ? 0.5f : 1f));
            }
            return theme;
        }

        private static List<string> NotFollowing(Component root, InventoryUITheme theme, bool activeOnly)
        {
            var wrong = new List<string>();
            foreach (InventoryThemedColor themed in root.GetComponentsInChildren<InventoryThemedColor>(!activeOnly))
            {
                if (themed.Role == InventoryThemeColor.None || themed.IgnoreTheme || themed.Graphic == null) continue;
                Color expected = themed.Resolve(theme), actual = themed.Graphic.color;
                if (Mathf.Abs(expected.r - actual.r) > 0.004f || Mathf.Abs(expected.g - actual.g) > 0.004f ||
                    Mathf.Abs(expected.b - actual.b) > 0.004f || Mathf.Abs(expected.a - actual.a) > 0.004f)
                    wrong.Add(themed.name + " (" + themed.Role + ")");
            }
            return wrong;
        }

        [UnityTest]
        public IEnumerator SwitchingThemeRecoloursWindowHudToastsAndStationOnTheSameFrame()
        {
            InventoryThemeScope scope = instance.GetComponentInChildren<InventoryThemeScope>(true);
            Assert.That(scope, Is.Not.Null);
            InventoryUITheme original = scope.Theme;
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var manager = instance.GetComponentInChildren<InventoryNotificationManager>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var hud = instance.GetComponentInChildren<InventoryHudLayout>(true);
            var station = instance.GetComponentInChildren<InventoryStationWindowView>(true);

            window.Open();
            manager.Notify(InventoryNotificationKind.Error, "Purchase failed", "Not enough gold");
            yield return null;
            yield return null;
            InventoryKitToast toast = instance.GetComponentsInChildren<InventoryKitToast>(true).First(value => value.gameObject.activeSelf);

            InventoryUITheme next = Distinct(original);
            scope.SetTheme(next);
            // Same frame: no yield between the switch and the checks.
            Assert.That(NotFollowing(scope, next, false), Is.Empty, "Every themed graphic follows the new theme.");
            var main = instance.GetComponentInChildren<InventoryMainWindowScreen>(true);
            Assert.That(main.gameObject.activeInHierarchy, Is.True, "The inventory window is open.");
            Assert.That(NotFollowing(main, next, true), Is.Empty, "The open window follows.");
            Assert.That(NotFollowing(hud, next, true), Is.Empty, "The HUD and hotbar follow.");
            Assert.That(NotFollowing(station, next, false), Is.Empty, "The (closed) station window follows.");
            Assert.That(toast.accent.color, Is.EqualTo(next.LossColor), "Toasts keep their kind's colour.");
            Assert.That(inventory.Theme, Is.SameAs(next), "The controller takes the theme.");
            Assert.That(InventoryMotion.ActiveTheme, Is.SameAs(next), "Motion follows the theme.");
            Assert.That(scope.IsStale, Is.False);

            // Editing the theme asset at runtime follows at once.
            var accent = new Color(0.2f, 0.95f, 0.4f, 1f);
            next.SetColor(InventoryThemeColor.Accent, accent);
            Assert.That(NotFollowing(scope, next, false), Is.Empty, "An edit to the theme recolours at once.");
            InventoryThemedColor accentGraphic = scope.GetComponentsInChildren<InventoryThemedColor>(true)
                .First(value => value.Role == InventoryThemeColor.Accent && !value.OverrideAlpha);
            Assert.That(accentGraphic.Graphic.color, Is.EqualTo(accent));

            // A frame later the screens have redrawn from state and still follow.
            yield return null;
            Assert.That(NotFollowing(main, next, true), Is.Empty, "The window still follows after it redraws.");

            // And back.
            scope.SetTheme(original);
            Assert.That(NotFollowing(scope, original, false), Is.Empty, "Switching back restores the original colours.");
            window.Close();
            yield return null;

            // The demo's Theme button cycles the shipped themes live.
            var developer = instance.GetComponentInChildren<InventoryDeveloperScreen>(true);
            Assert.That(developer.DemoThemes.Count, Is.GreaterThanOrEqualTo(5), "QuestForge and the four samples.");
            InventoryUITheme cycled = developer.CycleTheme();
            Assert.That(cycled, Is.Not.SameAs(original));
            Assert.That(NotFollowing(scope, cycled, false), Is.Empty, "The demo switch recolours everything.");
            scope.SetTheme(original);
        }

        [UnityTest]
        public IEnumerator ScopeRecoloursOnStartWhenTheThemeWasEditedSinceTheBuild()
        {
            InventoryThemeScope scope = instance.GetComponentInChildren<InventoryThemeScope>(true);
            InventoryUITheme edited = Distinct(scope.Theme);
            Object.Destroy(instance);
            yield return null;

            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            // Instantiate under an inactive holder, point the scope at a theme it was not built with, then let it start.
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            created.Add(holder);
            instance = Object.Instantiate(prefab, holder.transform);
            InventoryThemeScope pending = instance.GetComponentInChildren<InventoryThemeScope>(true);
            typeof(InventoryThemeScope).GetField("theme", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(pending, edited);
            holder.SetActive(true);
            yield return null;
            InventoryThemeScope started = instance.GetComponentInChildren<InventoryThemeScope>(true);
            Assert.That(started.IsStale, Is.False, "Start applied the theme.");
            Assert.That(NotFollowing(started, edited, false), Is.Empty, "A UI built with another theme recolours on start.");
        }
    }
}
