// Temporary adapter of 01-B for a paired GameCI run only. Excluded from the F1 handoff.
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoYard.Editor
{
    static class YardReviewBuild
    {
        [InitializeOnLoadMethod]
        static void Register()
        {
            if (Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-kvRouteSource") >= 0)
                EditorSceneManager.sceneSaving += BeforeSave;
        }

        static void BeforeSave(Scene scene, string path)
        {
            if (path != "Assets/Kvartal/Vehicles/NivaPilot/Generated/CourtyardNiva.unity") return;
            EditorSceneManager.sceneSaving -= BeforeSave;
            var root = GameObject.Find("Дневной двор");
            if (root == null || root.scene != scene) throw new BuildFailedException("Missing courtyard");
            DemoYardBuilder.Install(root.transform);
        }
    }
}
