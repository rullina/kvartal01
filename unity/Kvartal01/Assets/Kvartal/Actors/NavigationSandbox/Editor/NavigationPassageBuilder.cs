using System;
using System.IO;
using Kvartal.BenchTools;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kvartal.Actors.Navigation.Sandbox.Editor
{
    public static class NavigationPassageBuilder
    {
        const string Generated = "Assets/Kvartal/Bench/Generated/NavigationPassage";
        const string ScenePath = Generated + "/NavigationPassage.unity";

        [MenuItem("Kvartal/Навигация/Открыть проверку прохода")]
        public static void Open()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                EditorUtility.DisplayDialog("Passage test", "Enable URP with Kvartal → Подготовить проект (URP, настройки игрока).", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SaveNewScene("local");
        }

        [MenuItem("Kvartal/Навигация/Собрать проверку прохода Win64")]
        public static void BuildWin64()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ProjectBootstrap.Apply("urp", false);
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-kvNavigationSource");
            SaveNewScene(index >= 0 && index + 1 < args.Length ? args[index + 1] : "local");

            Directory.CreateDirectory("Build/NavigationPassage");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Build/NavigationPassage/NavigationPassage.exe",
                target = BuildTarget.StandaloneWindows64
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("NavigationPassage Win64: " + report.summary.result);
        }

        static void SaveNewScene(string source)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Populate(scene).buildRevision = source;
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Failed to save " + ScenePath);
        }

        public static NavigationPassage Populate(Scene scene)
        {
            Directory.CreateDirectory(Generated);
            AssetDatabase.Refresh();
            SceneManager.SetActiveScene(scene);
            var passage = new GameObject("Навигация в выставочном зале").AddComponent<NavigationPassage>();
            var geometry = new GameObject("Пол, стены и стенд").transform;
            geometry.SetParent(passage.transform, false);
            passage.geometry = geometry;

            var floor = MaterialAsset("Floor", new Color(.53f, .57f, .56f));
            var panel = MaterialAsset("Panel", new Color(.25f, .32f, .36f));
            var trim = MaterialAsset("Trim", new Color(.68f, .75f, .70f));
            var trolley = MaterialAsset("Trolley", new Color(.90f, .42f, .16f));
            var green = MaterialAsset("Teal", new Color(.12f, .57f, .49f));
            var blue = MaterialAsset("Blue", new Color(.24f, .41f, .79f));

            Box(geometry, "Пол", new Vector3(0, -.13f, 0), new Vector3(10.2f, .26f, 14.2f), floor);
            Box(geometry, "Левая стена", new Vector3(-5.02f, .69f, 0), new Vector3(.22f, 1.38f, 14f), panel);
            Box(geometry, "Правая стена", new Vector3(5.02f, .69f, 0), new Vector3(.22f, 1.38f, 14f), panel);
            Box(geometry, "Задняя стена", new Vector3(0, .69f, 7.02f), new Vector3(10f, 1.38f, .22f), panel);
            Box(geometry, "Передняя стена", new Vector3(0, .27f, -7.02f), new Vector3(10f, .54f, .22f), panel);
            Box(geometry, "Выставочный стенд", new Vector3(0, .73f, 0), new Vector3(3.2f, 1.46f, 3.1f), panel);
            Box(geometry, "Верх стенда", new Vector3(0, 1.48f, 0), new Vector3(3.15f, .04f, 3.05f), trim, false);

            var prop = new GameObject("Передвижная стойка").transform;
            prop.SetParent(passage.transform, false);
            prop.localPosition = new Vector3(-3.28f, 0, 0);
            Box(prop, "Корпус стойки", new Vector3(0, .58f, 0), new Vector3(3.44f, 1.16f, 1.86f), trolley);
            Box(prop, "Ручка стойки", new Vector3(0, 1.24f, 0), new Vector3(3.34f, .12f, .18f), trim, false);
            passage.trolley = prop.gameObject.AddComponent<NavMeshObstacle>();
            passage.trolley.shape = NavMeshObstacleShape.Box;
            passage.trolley.center = new Vector3(0, .58f, 0);
            passage.trolley.size = new Vector3(3.44f, 1.16f, 1.86f);
            passage.trolley.carving = true;
            passage.trolley.carveOnlyStationary = false;
            prop.gameObject.SetActive(false);

            passage.agents = new NavMeshAgent[2];
            passage.starts = new Transform[2];
            passage.goals = new Transform[2];
            AddAgent(passage, 0, -1.22f, green);
            AddAgent(passage, 1, -2.60f, blue);

            var camera = new GameObject("Вид на оба прохода").AddComponent<Camera>();
            camera.transform.SetParent(passage.transform, false);
            camera.transform.position = new Vector3(1.5f, 13.5f, -9.5f);
            camera.transform.LookAt(new Vector3(0f, .20f, 0f));
            camera.orthographic = true;
            camera.orthographicSize = 7.3f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.13f, .18f, .21f);

            var sun = new GameObject("Свет зала").AddComponent<Light>();
            sun.transform.SetParent(passage.transform, false);
            sun.transform.rotation = Quaternion.Euler(52f, -22f, 0f);
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.35f, .38f, .39f);
            return passage;
        }

        static void AddAgent(NavigationPassage passage, int index, float x, Material material)
        {
            Transform root = passage.transform;
            passage.starts[index] = Box(root, $"Старт {index + 1}", new Vector3(x, .014f, -5.4f),
                new Vector3(.86f, .022f, .86f), material, false).transform;
            passage.goals[index] = Box(root, $"Цель {index + 1}", new Vector3(x, .014f, 5.3f),
                new Vector3(1.08f, .024f, 1.08f), material, false).transform;

            var actor = new GameObject($"Агент {index + 1}").transform;
            actor.SetParent(root, false);
            actor.position = passage.starts[index].position;
            actor.gameObject.SetActive(false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Представление агента";
            body.transform.SetParent(actor, false);
            body.transform.localPosition = new Vector3(0f, .86f, 0f);
            body.transform.localScale = new Vector3(.63f, .86f, .63f);
            body.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            Box(actor, "Указатель направления", new Vector3(0f, .99f, .28f),
                new Vector3(.15f, .16f, .17f), material, false);

            var agent = actor.gameObject.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = NavigationPassage.AgentRadius;
            agent.height = 1.75f;
            agent.acceleration = 11f;
            agent.angularSpeed = 480f;
            agent.avoidancePriority = 40 + index * 10;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            passage.agents[index] = agent;
            actor.gameObject.SetActive(true);
        }

        static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            return box;
        }

        static Material MaterialAsset(string name, Color color)
        {
            string path = $"{Generated}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new BuildFailedException("The navigation test requires the URP Lit shader");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .15f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
