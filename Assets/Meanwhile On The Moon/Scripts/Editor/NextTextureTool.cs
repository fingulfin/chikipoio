using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MeanwhileOnTheMoon.StylizedRocksPack;

namespace MeanwhileOnTheMoon.StylizedRocksPack
{
    public class TextureVariantToolWindow : EditorWindow
    {
        [MenuItem("Tools/Meanwhile On The Moon/Next Texture Tool")]
        private static void Open()
        {
            GetWindow<TextureVariantToolWindow>("Next Texture Tool");
        }

        private void OnGUI()
        {
            GUILayout.Space(10);

            EditorGUILayout.LabelField("Next Texture Tool", EditorStyles.boldLabel);

            GUILayout.Space(8);

            EditorGUILayout.HelpBox(
                "Cycles material variants on selected objects.\n\n" +
                "The tool searches the selected GameObjects and all their children.\n\n" +
                "Only objects with a Variant Marker component are processed.\n\n" +
                "Changes are applied only to scene instances. Prefab assets remain unchanged.",
                MessageType.Info);

            GUILayout.Space(10);

            GUI.enabled = Selection.gameObjects.Length > 0;

            if (GUILayout.Button("Next", GUILayout.Height(35)))
            {
                NextTexture();
            }

            GUI.enabled = true;
        }

        private static void NextTexture()
        {
            GameObject[] selection = Selection.gameObjects;

            if (selection.Length == 0)
                return;

            Undo.SetCurrentGroupName("Next Texture");

            HashSet<VariantMarker> processed = new HashSet<VariantMarker>();

            foreach (GameObject root in selection)
            {
                VariantMarker[] markers = root.GetComponentsInChildren<VariantMarker>(true);

                foreach (VariantMarker marker in markers)
                {
                    if (!processed.Add(marker))
                        continue;

                    ProcessMarker(marker);
                }
            }
        }

        private static void ProcessMarker(VariantMarker marker)
        {
            if (marker.Variants == null || marker.Variants.Length < 2)
                return;

            Renderer[] renderers = marker.GetComponentsInChildren<Renderer>(true);

            foreach (Renderer renderer in renderers)
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;

                foreach (int slot in marker.MaterialSlots)
                {
                    if (slot < 0 || slot >= materials.Length)
                        continue;

                    Material current = materials[slot];

                    int index = Array.IndexOf(marker.Variants, current);

                    if (index < 0)
                    {
                        materials[slot] = marker.Variants[0];
                        changed = true;
                        continue;
                    }

                    index = (index + 1) % marker.Variants.Length;
                    materials[slot] = marker.Variants[index];
                    changed = true;
                }

                if (!changed)
                    continue;

                Undo.RecordObject(renderer, "Next Texture");

                renderer.sharedMaterials = materials;

                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);

                EditorUtility.SetDirty(renderer);
            }
        }
    }
}