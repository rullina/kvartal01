using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static Kvartal.Route.RouteAssets;

namespace Kvartal.Route
{
    public static class BuildRoute
    {
        const string Menu = Folder+"/RouteMenu.unity";
        const string Play = Folder+"/"+RouteGame.Level+".unity";

        [MenuItem("Kvartal/Import first route")]
        public static void Import()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var level = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var assets = new RouteAssets();
            MakeWorld(assets);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(level,Play)) throw new IOException(Play);
            CreateMenu();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(Menu,true),new EditorBuildSettingsScene(Play,true)
            };
            AssetDatabase.SaveAssets();
            Debug.Log("Imported first route: "+Menu+" and "+Play);
        }

        static void CreateMenu()
        {
            // Start with the menu active for object creation and RenderSettings.
            // Reopen the saved level to use its geometry while the menu is built.
            var title = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var level = EditorSceneManager.OpenScene(Play,OpenSceneMode.Additive);
            if (!title.isLoaded ||
                (SceneManager.GetActiveScene()!=title && !SceneManager.SetActiveScene(title)))
                throw new InvalidOperationException("Menu scene is not active");
            MakeTitle(RequireRoot<RouteScene>(level,Play));
            RequireRoot<RouteGame>(title,Menu);
            RequireRoot<RouteScene>(level,Play);
            if (!EditorSceneManager.CloseScene(level,true)) throw new IOException("Cannot close "+Play);
            if (!EditorSceneManager.SaveScene(title,Menu)) throw new IOException(Menu);
        }

        static T RequireRoot<T>(Scene scene, string path) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            if (roots.Length!=1 || !roots[0].TryGetComponent<T>(out var component))
                throw new InvalidDataException(path+" must have one root with "+typeof(T).Name);
            return component;
        }

        static RouteDoor Door(Transform leaf, float y, float z, RouteAssets assets)
        {
            var door = new RouteDoor
            {
                leaf = leaf, panel = leaf.GetComponentInChildren<BoxCollider>(),
                hinge = new Vector3(.92f,y,-z), source = Sound(leaf),
                opening = assets.Local<AudioClip>("audio/sfx/door_open.ogg"),
                creak = assets.Local<AudioClip>("audio/sfx/door_creak.ogg"),
                shut = assets.Local<AudioClip>("audio/sfx/door_shut.ogg")
            };
            if (!door.panel) throw new InvalidDataException("Classroom door panel");
            return door;
        }

        static void MakeWorld(RouteAssets assets)
        {
            // Use the actual import, layout, finishes, pushable chairs, labels
            // and camera of #6. Its standalone player resets below y=3, so it
            // must not be a second controller in the route scene.
            var room = SliceImport.Create(assets.RoomAsset);
            var root = room.transform;
            root.name = "Block A";
            var scene = root.gameObject.AddComponent<RouteScene>();
            scene.eye = room.eye;
            scene.eye.nearClipPlane = .035f;
            scene.eye.farClipPlane = 1200;
            scene.eye.gameObject.AddComponent<AudioListener>();
            scene.eye.clearFlags = CameraClearFlags.Skybox;
            scene.eye.gameObject.SetActive(false);
            scene.capsule = room.cc;
            scene.capsule.enabled = false;
            scene.capsule.slopeLimit = 50;
            scene.capsule.stepOffset = RouteRun.Step;
            if (scene.capsule.radius!=RouteRun.Radius || scene.capsule.height!=RouteRun.Height ||
                scene.capsule.skinWidth!=RouteRun.Skin) throw new InvalidDataException("Unexpected capsule in #6");
            scene.labelFont = room.labelFont;
            scene.labelMaterial = room.labelMaterial;
            var other = Object.Instantiate(room.leaf,root,false);
            other.localPosition += new Vector3(0,-3.75f,1);
            other.name = "Door103";
            room.leaf.name = "Door203";
            scene.lower = Door(other,1.75f,5,assets);
            scene.upper = Door(room.leaf,5.50f,6,assets);
            Object.DestroyImmediate(room);

            scene.footsteps = Sound(scene.capsule.transform,false);
            scene.boots = Array.ConvertAll(new[]{"boot0.mp3","boot1.mp3","step_grass0.wav",
                "step_grass1.wav","step_grass2.wav"}, name=>assets.Local<AudioClip>("audio/sfx/"+name));
            scene.car = NivaImport.Build(root,assets);
            SchoolImport.Build(scene,assets);
            SchoolImport.Lighting(root,assets);
        }

        static void MakeTitle(RouteScene scene)
        {
            // Live menu view. Share mesh and material references, not a second
            // simulation, a screenshot or a preload of the playable room.
            var game = new GameObject("FirstRoute").AddComponent<RouteGame>();
            var backdrop = Child(game.transform,"TitleView").transform;
            game.backdrop = backdrop.gameObject;
            var district = Object.Instantiate(scene.transform.Find("RouteVisual"),backdrop,false);
            foreach (var text in district.GetComponentsInChildren<TextMesh>()) Object.DestroyImmediate(text.gameObject);
            foreach (Transform item in scene.transform.Find("Visual"))
                if (item.name=="South" || item.name=="Glass" || item.name=="drape" || item.name=="tulle")
                    Object.Instantiate(item,backdrop,false);
            var car = Object.Instantiate(scene.car.root,backdrop,false);
            foreach (var collider in car.GetComponentsInChildren<BoxCollider>()) Object.DestroyImmediate(collider);
            foreach (var source in car.GetComponentsInChildren<AudioSource>()) Object.DestroyImmediate(source);
            foreach (var light in car.GetComponentsInChildren<Light>()) if (light.name!="Boot") light.intensity = .95f;
            game.titleCamera = Child(backdrop,"TitleCamera").AddComponent<Camera>();
            game.titleCamera.gameObject.AddComponent<AudioListener>();
            game.titleCamera.fieldOfView = 48;
            game.titleCamera.clearFlags = CameraClearFlags.Skybox;
            game.titleCamera.transform.position = new Vector3(19,2.1f,-28);
            game.titleCamera.transform.LookAt(new Vector3(11,3.3f,-17));
            var sun = Child(backdrop,"Evening").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(22,34,0);
            sun.color = new Color(1,.77f,.55f);
            sun.intensity = .8f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.40f,.44f,.58f);
            var sky = new Material(AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Overcast.mat"));
            sky.SetFloat("_Exposure",.24f);
            sky.SetColor("_Tint", new Color(.76f,.54f,.52f));
            AssetDatabase.CreateAsset(sky,Folder+"/Evening.mat");
            RenderSettings.skybox = sky;
            Lamp(backdrop,"Vestibule",new Vector3(15,2.75f,-13),new Color(1,.75f,.50f),8,3.1f);
            Lamp(backdrop,"Car",new Vector3(14.95f,3.45f,-23.65f),new Color(.89f,.88f,1),7,1.85f);
        }

        public static void Run()
        {
            try
            {
                string output = Environment.GetEnvironmentVariable("KV_ROUTE_RUN");
                if (string.IsNullOrEmpty(output) || !Directory.Exists(output))
                    throw new ArgumentException("KV_ROUTE_RUN directory required");
                Import();
                var report = BuildPipeline.BuildPlayer(new[]{Menu,Play},Path.Combine(output,"KvartalRoute.exe"),
                    BuildTarget.StandaloneWindows64,BuildOptions.None);
                if (report.summary.result!=BuildResult.Succeeded || report.summary.totalErrors!=0)
                    throw new Exception("Build "+report.summary.result);
                File.WriteAllText(Path.Combine(output,"build.txt"),Application.unityVersion+" Win64 OK");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }
    }
}
