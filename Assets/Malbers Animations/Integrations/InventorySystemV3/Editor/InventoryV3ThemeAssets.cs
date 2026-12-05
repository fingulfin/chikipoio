using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Editor workflow for inventory themes: which theme a UI uses, Create my theme, the Create menu, Apply to UI, and
    /// clearing scene colour overrides. Applying never writes colours onto a scene's prefab instance; it changes the prefab
    /// asset, so every scene using the prefab follows.
    /// </summary>
    public static class InventoryV3ThemeAssets
    {
        public static readonly string ThemesFolder = InventoryV3QuestForgeThemeAssets.Root + "/Data/Themes";
        public const string DefaultUserThemeName = "My Inventory Theme";

        // ─── Which theme a UI uses ─────────────────────────────────────────────────────────────────────────────────

        public static InventoryUITheme QuestForgeTheme => AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);

        /// <summary>The theme of the scope on or above <paramref name="target"/>, or the QuestForge theme.</summary>
        public static InventoryUITheme ThemeOf(GameObject target)
        {
            InventoryThemeScope scope = target != null ? target.GetComponentInParent<InventoryThemeScope>(true) : null;
            if (scope == null && target != null) scope = target.GetComponentInChildren<InventoryThemeScope>(true);
            return scope != null && scope.Theme != null ? scope.Theme : QuestForgeTheme;
        }

        /// <summary>The theme the prefab at <paramref name="path"/> is set to, or the QuestForge theme.</summary>
        public static InventoryUITheme PrefabTheme(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            InventoryThemeScope scope = prefab != null ? prefab.GetComponentInChildren<InventoryThemeScope>(true) : null;
            return scope != null && scope.Theme != null ? scope.Theme : QuestForgeTheme;
        }

        /// <summary>Every theme asset in the project, the QuestForge theme first.</summary>
        public static List<InventoryUITheme> FindThemes()
        {
            List<InventoryUITheme> themes = AssetDatabase.FindAssets("t:" + nameof(InventoryUITheme))
                .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryUITheme>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(theme => theme != null)
                .OrderBy(theme => theme == QuestForgeTheme ? 0 : IsSample(theme) ? 1 : 2)
                .ThenBy(theme => theme.name)
                .ToList();
            return themes;
        }

        /// <summary>The v1 Field theme belongs to the frozen v1 prefab and is not offered for the production UI.</summary>
        public static bool IsLegacy(InventoryUITheme theme) =>
            theme != null && AssetDatabase.GetAssetPath(theme) == InventoryV3QuestForgeThemeAssets.FieldThemePath;

        /// <summary>True for the shipped themes that should be copied rather than edited.</summary>
        public static bool IsShipped(InventoryUITheme theme) => theme != null && (theme == QuestForgeTheme || IsSample(theme) || IsLegacy(theme));

        public static bool IsSample(InventoryUITheme theme) =>
            theme != null && AssetDatabase.GetAssetPath(theme).StartsWith(InventoryV3SampleThemes.Folder + "/");

        /// <summary>
        /// The scope the Helper works on: the selected object's, else the open scene's production UI, else null.
        /// </summary>
        public static InventoryThemeScope FindSceneScope()
        {
            GameObject selected = Selection.activeGameObject;
            InventoryThemeScope scope = selected != null ? selected.GetComponentInParent<InventoryThemeScope>(true) : null;
            if (scope == null && selected != null) scope = selected.GetComponentInChildren<InventoryThemeScope>(true);
            if (scope != null) return scope;
            return Object.FindObjectsByType<InventoryThemeScope>(FindObjectsInactive.Include).FirstOrDefault();
        }

        // ─── Creating themes ───────────────────────────────────────────────────────────────────────────────────────

        [MenuItem("Assets/Create/Malbers/Inventory V3/UI Theme", false, 120)]
        private static void CreateFromMenu()
        {
            string folder = SelectedFolder();
            InventoryUITheme created = Duplicate(QuestForgeTheme, folder, "Inventory UI Theme");
            if (created == null) return;
            ProjectWindowUtil.ShowCreatedAsset(created);
            EditorGUIUtility.PingObject(created);
        }

        /// <summary>
        /// Copies <paramref name="source"/> (the QuestForge theme when null) into <paramref name="folder"/>, including its
        /// sprites, font, and control prompts, and returns the copy.
        /// </summary>
        public static InventoryUITheme Duplicate(InventoryUITheme source, string folder, string name)
        {
            if (source == null) source = QuestForgeTheme;
            if (source == null)
            {
                InventoryV3QuestForgeThemeAssets.EnsureAll();
                source = QuestForgeTheme;
            }
            if (source == null) return null;
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) folder = "Assets";
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".asset");
            InventoryUITheme copy = ScriptableObject.CreateInstance<InventoryUITheme>();
            EditorUtility.CopySerialized(source, copy);
            copy.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(copy, path);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<InventoryUITheme>(path);
        }

        /// <summary>
        /// Create my theme: copies the UI's current theme to <c>Assets/My Inventory Theme.asset</c> (or the next free
        /// name), assigns it to the UI, and applies it. Returns the new theme.
        /// </summary>
        public static InventoryUITheme CreateMyTheme(InventoryThemeScope scope, string folder = "Assets")
        {
            InventoryUITheme source = scope != null && scope.Theme != null ? scope.Theme : QuestForgeTheme;
            InventoryUITheme created = Duplicate(source, folder, DefaultUserThemeName);
            if (created != null && scope != null) ApplyToUI(scope, created);
            return created;
        }

        private static string SelectedFolder()
        {
            Object selected = Selection.activeObject;
            string path = selected != null ? AssetDatabase.GetAssetPath(selected) : null;
            if (string.IsNullOrEmpty(path)) return "Assets";
            return AssetDatabase.IsValidFolder(path) ? path : Path.GetDirectoryName(path)?.Replace('\\', '/');
        }

        // ─── Applying ──────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Sets <paramref name="theme"/> (the scope's current one when null) on the UI and recolours it. A UI inside a
        /// prefab instance is changed in the prefab asset, and the instance's theme and colour overrides are removed, so
        /// the scene never pins old colours. In Play mode the scope switches live and nothing is saved.
        /// </summary>
        public static string ApplyToUI(InventoryThemeScope scope, InventoryUITheme theme = null)
        {
            if (scope == null) return "No inventory UI with a theme scope was found.";
            if (theme == null) theme = scope.Theme;
            if (theme == null) return "Pick a theme first.";

            if (Application.isPlaying)
            {
                scope.SetTheme(theme);
                return $"Switched to {theme.name} for this Play session. Apply again outside Play mode to keep it.";
            }

            GameObject instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(scope.gameObject);
            string prefabPath = instanceRoot != null ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(scope.gameObject) : null;
            if (!string.IsNullOrEmpty(prefabPath) && !prefabPath.EndsWith(".unity"))
            {
                string report = ApplyToPrefabAsset(prefabPath, theme);
                int cleared = ClearThemeOverrides(instanceRoot);
                if (scope.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
                return $"{report} {cleared} scene override(s) removed.";
            }

            Undo.RecordObject(scope, "Apply inventory theme");
            InventoryThemeApplyReport result = ApplyAndMarkDirty(scope, theme);
            if (scope.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
            return $"Applied {theme.name}: {result}.";
        }

        /// <summary>Opens the prefab at <paramref name="path"/>, applies <paramref name="theme"/> to its scope, and saves it.</summary>
        public static string ApplyToPrefabAsset(string path, InventoryUITheme theme)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                InventoryThemeScope scope = root.GetComponentInChildren<InventoryThemeScope>(true);
                if (scope == null) return $"{Path.GetFileNameWithoutExtension(path)} has no Inventory Theme Scope.";
                InventoryThemeApplyReport result = ApplyAndMarkDirty(scope, theme);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return $"Applied {theme.name} to {Path.GetFileNameWithoutExtension(path)}: {result}.";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static InventoryThemeApplyReport ApplyAndMarkDirty(InventoryThemeScope scope, InventoryUITheme theme)
        {
            // The same path as runtime switching, so the editor result matches Play mode.
            InventoryThemeApplyReport report = scope.Apply(theme);
            foreach (Component component in scope.GetComponentsInChildren<Component>(true))
                if (component != null && !(component is Transform)) EditorUtility.SetDirty(component);
            return report;
        }

        /// <summary>
        /// Removes a scene instance's overrides of theme-owned values: themed graphics' colours and fonts, and the scope's
        /// theme, so the instance shows the prefab. Returns how many were removed.
        /// </summary>
        public static int ClearThemeOverrides(GameObject instanceRoot)
        {
            if (instanceRoot == null || !PrefabUtility.IsPartOfPrefabInstance(instanceRoot)) return 0;
            int cleared = 0;
            PropertyModification[] modifications = PrefabUtility.GetPropertyModifications(instanceRoot) ?? new PropertyModification[0];
            bool Owned(PropertyModification modification) =>
                modification.target is Component source &&
                (IsThemeOwnedProperty(source, modification.propertyPath) || source is InventoryThemeScope && modification.propertyPath == "theme");
            cleared = modifications.Count(Owned);
            if (cleared == 0) return 0;

            PropertyModification[] kept = modifications.Where(modification => !Owned(modification)).ToArray();
            PrefabUtility.SetPropertyModifications(instanceRoot, kept);
            return cleared;
        }

        /// <summary>
        /// True for a property whose value the theme owns: the colour (and TMP colours and font) of a graphic with a themed
        /// role, and a scope's applied-theme bookkeeping.
        /// </summary>
        public static bool IsThemeOwnedProperty(Component component, string propertyPath)
        {
            if (component == null || string.IsNullOrEmpty(propertyPath)) return false;
            if (component is InventoryThemeScope)
                return propertyPath == "appliedFingerprint" || propertyPath.StartsWith("appliedFont");
            if (!(component is Graphic)) return false;
            InventoryThemedColor themed = component.GetComponent<InventoryThemedColor>();
            if (themed == null || themed.Role == InventoryThemeColor.None || themed.IgnoreTheme) return false;
            return propertyPath.StartsWith("m_Color") || propertyPath.StartsWith("m_fontColor") ||
                   propertyPath.StartsWith("m_faceColor") || propertyPath.StartsWith("m_fontAsset") ||
                   propertyPath.StartsWith("m_sharedMaterial");
        }

        /// <summary>How many of a scene instance's overrides the theme owns (the health check reports these).</summary>
        public static int CountThemeOverrides(GameObject instanceRoot)
        {
            if (instanceRoot == null || !PrefabUtility.IsPartOfPrefabInstance(instanceRoot)) return 0;
            return (PrefabUtility.GetPropertyModifications(instanceRoot) ?? new PropertyModification[0])
                .Count(modification => modification.target is Component source && IsThemeOwnedProperty(source, modification.propertyPath));
        }
    }
}
