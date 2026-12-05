using System;
using UnityEditor;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Where the Inventory V3 package lives. It is found from the package's editor assembly definition, whose GUID
    /// ships in its .meta file and is the same in every project, so the package keeps working if its folder is moved.
    /// </summary>
    public static class InventoryV3PackagePaths
    {
        /// <summary>The GUID of MalbersAnimations.InventoryV3.Editor.asmdef.</summary>
        public const string EditorAssemblyGuid = "e13eae76a45a32742a3a7cb253fb1a91";

        /// <summary>Where the package is installed by default.</summary>
        public const string DefaultRoot = "Assets/Malbers Animations/Integrations/InventorySystemV3";

        /// <summary>The package folder, for example "Assets/Malbers Animations/Integrations/InventorySystemV3".</summary>
        public static string Root
        {
            get
            {
                string assembly = AssetDatabase.GUIDToAssetPath(EditorAssemblyGuid);
                int editor = string.IsNullOrEmpty(assembly) ? -1 : assembly.LastIndexOf("/Editor/", StringComparison.Ordinal);
                return editor > 0 ? assembly.Substring(0, editor) : DefaultRoot;
            }
        }

        /// <summary>A path inside the package, for example Combine("Data/Items").</summary>
        public static string Combine(string relative) => Root + "/" + relative.TrimStart('/');
    }
}
