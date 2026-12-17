using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

public static class Build203 {
    [MenuItem("Kvartal/Import 203")]
    public static void Import() {
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var folder="Assets/Generated203";
        if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","Generated203");
        int i=0;
        var room=SliceImport.Create(obj=>{
            string ext=obj is Material?".mat":".asset";
            string name = obj is Texture2D ? obj.name : "Data"+(i++);
            AssetDatabase.CreateAsset(obj,folder+"/"+name+ext);
        });
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.43f,.45f,.49f);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,folder+"/Room203.unity")) throw new IOException("Scene save failed");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scene.path,true)};
        Debug.Log("Imported room 203: "+room.GetComponentsInChildren<MeshRenderer>().Length+" renderers");
    }

    public static void Run() {
        try {
            string output=Environment.GetEnvironmentVariable("KV203_RUN");
            if(string.IsNullOrEmpty(output)) throw new ArgumentException("KV203_RUN required");
            Import();
            var report=BuildPipeline.BuildPlayer(new[]{"Assets/Generated203/Room203.unity"},
                Path.Combine(output,"Room203.exe"),BuildTarget.StandaloneWindows64,BuildOptions.None);
            if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Build "+report.summary.result);
            File.WriteAllText(Path.Combine(output,"build.txt"),Application.unityVersion+" Win64 OK");
            EditorApplication.Exit(0);
        } catch(Exception e) {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }
}
