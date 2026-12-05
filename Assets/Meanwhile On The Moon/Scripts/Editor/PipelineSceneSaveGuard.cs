using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MeanwhileOnTheMoon.StylizedRocksPack
{
    public class PipelineSceneSaveGuard : AssetModificationProcessor
    {
        private static readonly HashSet<string> ApprovedSaves = new HashSet<string>();

        private static string[] OnWillSaveAssets(string[] paths)
        {
            List<string> pathsToSave = new List<string>(paths);

            foreach (string path in paths)
            {
                if (!path.EndsWith(".unity"))
                    continue;

                Scene scene = SceneManager.GetSceneByPath(path);

                if (!scene.IsValid())
                    continue;

                PipelineSceneMarker marker = FindMarker(scene);

                if (marker == null)
                    continue;

                if (ApprovedSaves.Contains(path))
                {
                    ApprovedSaves.Remove(path);
                    continue;
                }

                if (IsPipelineCorrect(marker.ExpectedPipeline))
                    continue;

                string expected = GetPipelineName(marker.ExpectedPipeline);
                string current = GetCurrentPipelineName();

                bool saveAnyway = EditorUtility.DisplayDialog(
                    "Pipeline Mismatch",
                    $"This scene is configured for the {expected}, " +
                    $"but your project is currently using the {current}.\n\n" +
                    "Saving the scene with the wrong render pipeline may cause " +
                    "materials and rendering settings to behave incorrectly.\n\n" +
                    "Do you want to save the scene anyway?",
                    "Save Anyway",
                    "Cancel");

                if (!saveAnyway)
                {
                    pathsToSave.Remove(path);
                }
                else
                {
                    ApprovedSaves.Add(path);
                }
            }

            return pathsToSave.ToArray();
        }

        private static PipelineSceneMarker FindMarker(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();

            foreach (GameObject root in roots)
            {
                PipelineSceneMarker marker =
                    root.GetComponentInChildren<PipelineSceneMarker>(true);

                if (marker != null)
                    return marker;
            }

            return null;
        }

        private static bool IsPipelineCorrect(
            PipelineSceneMarker.SupportedPipeline expectedPipeline)
        {
            bool isBuiltIn = GraphicsSettings.currentRenderPipeline == null;

            return expectedPipeline ==
                   (isBuiltIn
                       ? PipelineSceneMarker.SupportedPipeline.BuiltIn
                       : PipelineSceneMarker.SupportedPipeline.URP);
        }

        private static string GetCurrentPipelineName()
        {
            return GraphicsSettings.currentRenderPipeline == null
                ? "Built-in Render Pipeline"
                : "Universal Render Pipeline (URP)";
        }

        private static string GetPipelineName(
            PipelineSceneMarker.SupportedPipeline pipeline)
        {
            return pipeline ==
                   PipelineSceneMarker.SupportedPipeline.BuiltIn
                ? "Built-in Render Pipeline"
                : "Universal Render Pipeline (URP)";
        }
    }
}