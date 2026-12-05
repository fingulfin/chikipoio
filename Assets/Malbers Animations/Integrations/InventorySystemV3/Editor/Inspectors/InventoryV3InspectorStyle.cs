using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The Malbers Animal Controller inspector look for Inventory V3: the blue description bar, toolbar tabs, untitled
    /// helpBox groups and foldout headers. Colours come from <see cref="MTools"/>, so V3 follows Malbers if they change.
    /// Unlike <c>MTools.Style</c>, every style is built once (Malbers builds a new texture on each repaint).
    /// </summary>
    public static class InventoryV3InspectorStyle
    {
        private static GUIStyle description;
        private static Texture2D descriptionTexture;
        private static GUIStyle tools;

        /// <summary>Bold white text on Malbers' translucent blue, as <c>MalbersEditor.DrawDescription</c> draws it.</summary>
        public static GUIStyle Description
        {
            get
            {
                if (description != null && descriptionTexture != null) return description;
                descriptionTexture = Solid(MTools.MBlue);
                description = new GUIStyle(GUI.skin.box)
                {
                    border = new RectOffset(-1, -1, -1, -1),
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    stretchWidth = true,
                    wordWrap = true
                };
                description.normal.background = descriptionTexture;
                description.normal.scaledBackgrounds = new Texture2D[0];
                description.normal.textColor = Color.white;
                return description;
            }
        }

        /// <summary>The small buttons in a tools row.</summary>
        public static GUIStyle ToolButton => tools ??= new GUIStyle(EditorStyles.miniButton) { fixedHeight = 20f };

        private static GUIStyle hint;

        /// <summary>Grey wrapped mini text for notes and "empty means automatic" hints.</summary>
        public static GUIStyle HintStyle => hint ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel)
        {
            normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.62f, 0.62f, 0.62f) : new Color(0.35f, 0.35f, 0.35f) }
        };

        public static void DrawDescription(string text) => EditorGUILayout.LabelField(text, Description);

        /// <summary>Malbers' tab strip. Returns the selected index.</summary>
        public static int Tabs(int selected, string[] tabs) => GUILayout.Toolbar(selected, tabs);

        /// <summary>Malbers' foldout header (<see cref="EditorStyles.foldoutHeader"/>).</summary>
        public static bool Foldout(bool open, string title) => MalbersEditor.Foldout(open, title);

        private static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(new Color32[] { color });
            texture.Apply();
            return texture;
        }
    }
}
