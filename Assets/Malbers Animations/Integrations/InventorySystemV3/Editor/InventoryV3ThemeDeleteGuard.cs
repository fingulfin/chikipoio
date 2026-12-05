using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Deleting a theme the screens use would leave every themed part of the UI pointing at nothing, and the screens would
    /// fall back to Unity's default font and sizes. Before a theme (or a folder holding one) is deleted, this notes whether
    /// the production UI template or an open scene's screens use it, and once it is gone gives them the QuestForge theme.
    /// </summary>
    public sealed class InventoryV3ThemeDeleteGuard : AssetModificationProcessor
    {
        private static AssetDeleteResult OnWillDeleteAsset(string path, RemoveAssetOptions options)
        {
            var deleting = new List<InventoryUITheme>();
            if (AssetDatabase.IsValidFolder(path))
                deleting.AddRange(AssetDatabase.FindAssets("t:InventoryUITheme", new[] { path })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryUITheme>(AssetDatabase.GUIDToAssetPath(guid))).Where(theme => theme != null));
            else if (AssetDatabase.LoadAssetAtPath<InventoryUITheme>(path) is InventoryUITheme theme)
                deleting.Add(theme);

            InventoryUITheme questForge = InventoryV3ThemeAssets.QuestForgeTheme;
            deleting.Remove(questForge);
            if (deleting.Count == 0 || questForge == null) return AssetDeleteResult.DidNotDelete;

            // Only note what uses it now: the theme must still exist to be recognised, and assets are not saved mid-delete.
            bool template = deleting.Contains(InventoryV3ThemeAssets.PrefabTheme(InventoryV3ProductionUIv2Setup.V2Path));
            var scopes = new List<InventoryThemeScope>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                scopes.AddRange(InventoryV3HelperStatus.FindInScene<InventoryThemeScope>(scene).Where(scope => deleting.Contains(scope.Theme)));
            }
            if (!template && scopes.Count == 0) return AssetDeleteResult.DidNotDelete;

            string names = string.Join(", ", deleting.Select(theme => theme.name));
            EditorApplication.delayCall += () =>
            {
                if (template) InventoryV3ThemeAssets.ApplyToPrefabAsset(InventoryV3ProductionUIv2Setup.V2Path, questForge);
                foreach (InventoryThemeScope scope in scopes)
                    if (scope != null) InventoryV3ThemeAssets.ApplyToUI(scope, questForge);
                Debug.Log($"[Inventory V3] {names} was in use, so the inventory screens now use the QuestForge theme.");
            };
            return AssetDeleteResult.DidNotDelete;
        }
    }
}
