using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Kvartal.BenchTools;
using Kvartal.Contracts;
using Kvartal.DemoRange.Editor;
using Kvartal.DemoYard.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kvartal.Vehicles.Pilot.Editor
{
    public static class NivaPilotBuild
    {
        const string PilotPath = "Assets/Kvartal/Vehicles/NivaPilot";
        const string DirectoryPath = PilotPath + "/Generated";
        const string GlbPath = DirectoryPath + "/niva_v2.glb";
        const string ScenePath = DirectoryPath + "/NivaPilot.unity";
        const string CourtyardPath = DirectoryPath + "/CourtyardNiva.unity";
        const string ReactionPath = "Assets/Kvartal/CharacterReactionDemo/CharacterReactionDemo.unity";
        const string OfficerLabPath = "Assets/Kvartal/OfficerImpactLab/OfficerImpactLab.unity";
        const string CourtyardReference = "Assets/Kvartal/VisualDemo/Courtyard.unity";
        const string CourtyardMaterials = "Assets/Kvartal/VisualDemo/Materials/";
        static readonly int WorldLayer = CollisionLayers.ToUnityLayer(CollisionLayers.World);

        [MenuItem("Kvartal/Нива/Открыть полигон")]
        public static void Open()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                EditorUtility.DisplayDialog("Полигону Нивы нужен URP",
                    "Выберите уровень качества с URP или отдельно выполните " +
                    "Kvartal → Подготовить проект (URP, настройки игрока), затем снова откройте полигон.", "OK");
                return;
            }
            string source = SourceGlbPath();
            if (!File.Exists(source))
            {
                EditorUtility.DisplayDialog("Не найден GLB Нивы",
                    "Откройте Unity-проект из полного клона rullina/kvartal01 с файлом assets/vehicles/niva/niva_v2.glb.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateScene(source);
        }

        public static void BuildWin64() => Build(BuildTarget.StandaloneWindows64, "Build/NivaPilot/Win64/NivaPilot.exe");

        // The shared EXE opens the courtyard itself; the standalone Niva entry remains separate.
        public static void BuildCourtyardWin64() =>
            Build(BuildTarget.StandaloneWindows64, "Build/Win64/Kvartal01.exe", courtyard: true);

        static void Build(BuildTarget target, string output, bool courtyard = false)
        {
            string revision = courtyard ? ReadSourceRevision() : "local";
            ProjectBootstrap.Apply("urp", false);
            if (courtyard) PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
            CreateScene(SourceGlbPath(), courtyard, revision);
            string scene = courtyard ? CourtyardPath : ScenePath;
            var scenes = new List<string> { scene };
            string[] args = Environment.GetCommandLineArgs();
            if (courtyard && Array.IndexOf(args, "-kvReactionBuild") >= 0) scenes.Add(ReactionPath);
            if (courtyard && Array.IndexOf(args, "-kvOfficerBuild") >= 0) scenes.Add(OfficerLabPath);
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = output,
                target = target,
                options = BuildOptions.StrictMode
            };
            // Opt-in training scene. Index zero and the default route stay unchanged.
            if (courtyard)
            {
                var duelScenes = new List<string>(options.scenes) { "Assets/Kvartal/StandingDuel/StandingDuel.unity" };
                options.scenes = duelScenes.ToArray();
            }
            string directory = Path.GetDirectoryName(output);
            Directory.CreateDirectory(directory);
            var result = BuildPipeline.BuildPlayer(options).summary;
            if (result.result != BuildResult.Succeeded)
                throw new BuildFailedException($"KV-NIVA BUILD {result.result}, errors={result.totalErrors}");
            File.Copy(RepositoryFile("credits/niva-pilot.txt"), Path.Combine(directory, "niva-pilot.txt"), true);
            if (courtyard)
            {
                File.Copy(RepositoryFile("credits/visual-demo.md"), Path.Combine(directory, "courtyard-credits.md"), true);
                DemoRangeBuilder.CopyNotices(directory);
                File.WriteAllText(Path.Combine(directory, "build.txt"), $"Win64 Succeeded — {scene} sha={revision}\n");
            }
            Debug.Log($"KV-NIVA BUILD PASS {target} {result.totalSize} bytes: {output}");
        }

        static string RepositoryFile(string relativePath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", relativePath));

        static string SourceGlbPath() => RepositoryFile("assets/vehicles/niva/niva_v2.glb");

        static string ReadSourceRevision()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-kvRouteSource");
            if (index < 0) return "local";
            if (index + 1 >= args.Length || !Regex.IsMatch(args[index + 1], @"\A[0-9a-f]{40}\z"))
                throw new BuildFailedException("-kvRouteSource ожидает полный SHA из git rev-parse HEAD.");
            return args[index + 1];
        }

        static void CreateScene(string source, bool courtyard = false, string revision = "local")
        {
            if (!File.Exists(source)) throw new FileNotFoundException("Нужен GLB из корня rullina/kvartal01.", source);
            Directory.CreateDirectory(DirectoryPath);
            File.Copy(source, GlbPath, true);
            AssetDatabase.ImportAsset(GlbPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
            if (model == null) throw new BuildFailedException("niva_v2.glb: glTFast не создал модель.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var course = new GameObject(courtyard ? "Дневной двор" : "Полигон");
            if (courtyard) BuildCourtyard(course.transform);
            else BuildCourse(course.transform);
            LightCourse(course.transform, courtyard);

            var carObject = new GameObject("Нива");
            carObject.transform.position = new Vector3(0f, .01f, courtyard ? -9f : -12f);
            carObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
            var body = carObject.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = courtyard
                ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.ContinuousSpeculative;
            var collider = carObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, .86f, 0f);
            collider.size = new Vector3(1.58f, 1.18f, 3.53f);
            var car = carObject.AddComponent<NivaPilotCar>();

            var imported = (GameObject)PrefabUtility.InstantiatePrefab(model, carObject.transform);
            // glTFast отражает X. Поворот на 180° даёт в кузове исходный X и перед по +Z.
            imported.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            car.SetModel(imported.transform);
            Material glass = SetVehicleMaterials(imported.transform);
            PrepareCabin(imported.transform);
            if (courtyard) car.EnableDamage(glass, MakeDamagedGlass(glass, false), MakeDamagedGlass(glass, true));
            AddLight("Свет приборов", carObject.transform, LightType.Point, new Color(.94f, .96f, 1f), .38f,
                new Vector3(-.32f, 1.22f, -.17f), Vector3.zero).range = .95f;

            var player = new GameObject("Игрок");
            player.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            player.transform.SetPositionAndRotation(
                courtyard ? new Vector3(-5.6f, .035f, -8.95f) : new Vector3(-2.12f, .035f, -10.88f),
                Quaternion.Euler(0f, courtyard ? 90f : 111f, 0f));
            var walker = player.AddComponent<CharacterController>();
            walker.radius = .3f;
            walker.height = 1.8f;
            walker.center = new Vector3(0f, .9f, 0f);
            walker.stepOffset = .3f;
            walker.minMoveDistance = 0f;

            var camera = new GameObject("Камера игрока");
            camera.tag = "MainCamera";
            var view = camera.AddComponent<Camera>();
            view.farClipPlane = 180f;
            camera.AddComponent<AudioListener>();

            var session = new GameObject("Заезд Нивы");
            var pilot = session.AddComponent<NivaPilot>();
            pilot.Configure(car, walker, view, courtyard, revision);
            session.AddComponent<NivaPilotSmoke>();
            if (courtyard)
            {
                Transform yard = DemoYardBuilder.Install(course.transform, carObject.transform);
                DemoRangeBuilder.Install(yard, pilot, walker, view, DirectoryPath);
            }
            string path = courtyard ? CourtyardPath : ScenePath;
            if (!EditorSceneManager.SaveScene(scene, path)) throw new BuildFailedException($"Не записалась {path}.");
            AssetDatabase.SaveAssets();
            Debug.Log($"KV-NIVA SCENE {path}");
        }

        static Material SetVehicleMaterials(Transform imported)
        {
            const string shaderPath = "Packages/com.unity.cloud.gltfast/Runtime/Shader/glTF-pbrMetallicRoughness.shadergraph";
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shader == null) throw new BuildFailedException("niva_v2.glb: недоступен glTFast PBR Shader Graph.");

            var remapped = new Dictionary<Material, Material>();
            Renderer[] renderers = imported.GetComponentsInChildren<Renderer>(true);
            Material glass = null;
            foreach (Renderer renderer in renderers)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int index = 0; index < materials.Length; index++)
                {
                    Material source = materials[index];
                    if (source == null || !source.HasProperty("baseColorTexture") || source.GetTexture("baseColorTexture") == null)
                        throw new BuildFailedException($"niva_v2.glb: не импортирована текстура {renderer.name}.");
                    if (!remapped.TryGetValue(source, out Material material))
                    {
                        material = MakeVehicleMaterial(source, shader);
                        remapped.Add(source, material);
                        if (source.name == "niva_glass") glass = material;
                    }
                    materials[index] = material;
                }
                renderer.sharedMaterials = materials;
            }
            if (!glass) throw new BuildFailedException("niva_v2.glb: не импортировано стекло.");
            Debug.Log($"KV-NIVA MODEL renderers={renderers.Length} materials={remapped.Count} shader={shader.name}");
            return glass;
        }

        static Material MakeDamagedGlass(Material original, bool laminated)
        {
            string name = laminated ? "niva_glass_laminated" : "niva_glass_cracked";
            string texturePath = $"{DirectoryPath}/{name}.asset";
            const int size = 256;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            bool create = !texture;
            if (create) texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name };
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;

            var pixels = new Color32[size * size];
            var glass = new Color(.76f, .86f, .9f, laminated ? .24f : .10f);
            var fissure = new Color(.95f, .98f, 1f, laminated ? .86f : .72f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var uv = new Vector2((x + .5f) / size, (y + .5f) / size);
                // The windshield occupies a narrow strip of the GLB's shared UV atlas.
                float windshield = GlassCracks(new Vector2((uv.x - .078f) / .074f, (uv.y - .47f) / .36f), laminated);
                float side = GlassCracks(new Vector2((uv.x - .61f) / .35f, (uv.y - .39f) / .33f), laminated);
                float rear = GlassCracks(new Vector2((uv.x - .64f) / .32f, (uv.y - .83f) / .13f), laminated);
                pixels[y * size + x] = Color.Lerp(glass, fissure, Mathf.Max(windshield, Mathf.Max(side, rear)));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            if (create) AssetDatabase.CreateAsset(texture, texturePath);
            else EditorUtility.SetDirty(texture);

            Material material = MaterialAsset(name, original.shader, Color.white);
            material.CopyPropertiesFromMaterial(original);
            material.SetTexture("baseColorTexture", texture);
            material.SetColor("baseColorFactor", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        static float GlassCracks(Vector2 point, bool laminated)
        {
            float radius = point.magnitude;
            if (radius > 1f) return 0f;
            float angle = Mathf.Atan2(point.y, point.x);
            float spokes = Mathf.Abs(Mathf.Sin(angle * (laminated ? 9f : 5f) + Mathf.Sin(radius * 11f + angle * 3f) * .26f));
            float rings = Mathf.Abs(Mathf.Sin(radius * (laminated ? 27f : 15f) + Mathf.Cos(angle * 5f) * .6f));
            float line = 1f - Mathf.InverseLerp(.04f, .13f, Mathf.Min(spokes, radius > .12f ? rings : 1f));
            return line * (1f - Mathf.InverseLerp(.82f, 1f, radius));
        }

        static Material MakeVehicleMaterial(Material source, Shader shader)
        {
            // Импортёр может выбрать Built-in в пакетном редакторе. У обоих шейдеров glTFast
            // общие свойства PBR. Копируем текстуры и факторы и явно задаём состояния URP.
            const string baseColor = "baseColorFactor";
            Material material = MaterialAsset(source.name, shader, Color.white);
            material.CopyMatchingPropertiesFromMaterial(source);
            bool glass = source.name == "niva_glass";
            bool masked = source.name == "niva_needle";
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_AlphaClip", masked ? 1f : 0f);
            material.SetFloat("alphaCutoff", masked ? .5f : 0f);
            material.SetFloat("_Surface", glass ? 1f : 0f);
            material.SetFloat("_SrcBlend", (float)(glass ? BlendMode.SrcAlpha : BlendMode.One));
            material.SetFloat("_DstBlend", (float)(glass ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            material.SetFloat("_AlphaDstBlend", (float)(glass ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            material.SetFloat("_ZWrite", glass ? 0f : 1f);
            material.SetOverrideTag("RenderType", glass ? "Transparent" : masked ? "TransparentCutout" : "Opaque");
            SetKeyword(material, "_ALPHATEST_ON", masked);
            SetKeyword(material, "_SURFACE_TYPE_TRANSPARENT", glass);
            SetKeyword(material, "_OCCLUSION", source.GetTexture("occlusionTexture") != null);
            SetKeyword(material, "_EMISSIVE", masked);
            material.SetShaderPassEnabled("DepthOnly", !glass);
            material.SetShaderPassEnabled("ShadowCaster", !glass);
            material.renderQueue = (int)(glass ? RenderQueue.Transparent : masked ? RenderQueue.AlphaTest : RenderQueue.Geometry);
            if (glass)
            {
                Color tint = source.GetColor(baseColor);
                tint.a *= .54f;
                material.SetColor(baseColor, tint);
            }
            if (masked) material.SetColor("emissiveFactor", new Color(.78f, .11f, .025f));
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SetKeyword(Material material, string keyword, bool enabled)
        {
            if (enabled) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        static void PrepareCabin(Transform imported)
        {
            Transform[] nodes = imported.GetComponentsInChildren<Transform>(true);
            foreach (string detail in new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR", "SteeringWheel" })
                if (Array.Find(nodes, node => node.name == detail) == null) throw new BuildFailedException($"niva_v2.glb: нет {detail}.");

            Shader dialShader = AssetDatabase.LoadAssetAtPath<Shader>(PilotPath + "/NivaInstruments.shader");
            if (dialShader == null) throw new BuildFailedException("Недоступен шейдер приборов Нивы.");
            Material pointer = MaterialAsset("Стрелка", dialShader, new Color(1f, .25f, .10f));
            Vector3 normal = imported.parent.TransformDirection(new Vector3(0f, .342f, -.94f).normalized);
            AddDial("DialRpm", "GaugeNeedle1", nodes, pointer, normal);
            AddDial("DialSpeed", "GaugeNeedle2", nodes, pointer, normal);
        }

        static void AddDial(string name, string pivotName, Transform[] nodes, Material pointer, Vector3 faceNormal)
        {
            Transform pivot = Array.Find(nodes, node => node.name == pivotName);
            if (pivot == null) throw new BuildFailedException($"Не найдена ось прибора {name}.");

            Material plate = MaterialAsset(name, pointer.shader, new Color(.94f, .98f, .68f));
            plate.SetTexture("_BaseMap", DialMask(name));
            EditorUtility.SetDirty(plate);

            // Перед исходной осью есть ещё слой штатной панели (~2,3 мм).
            // Шкала и стрелка должны лежать перед ним в порядке от панели к глазам.
            Vector3 center = pivot.position;
            Quaternion rotation = Quaternion.LookRotation(-faceNormal, Vector3.up);
            pivot.position = center + faceNormal * .008f;
            InstrumentQuad(name, pivot.parent, plate, center + faceNormal * .0055f, rotation, new Vector2(.074f, .074f));
            // В исходной альфа-текстуре только круг у оси. Продлеваем его указателем.
            Vector3 needleCenter = pivot.position + rotation * Vector3.up * .014f;
            InstrumentQuad(name + " · стрелка", pivot, pointer, needleCenter, rotation, new Vector2(.0026f, .029f));
        }

        static Texture2D DialMask(string name)
        {
            string path = $"{DirectoryPath}/{name}.asset";
            Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool create = mask == null;
            if (create) mask = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = name };
            if (!ImageConversion.LoadImage(mask, File.ReadAllBytes($"{PilotPath}/Textures/{name}.png")))
                throw new BuildFailedException($"Не загружен рисунок прибора {name}.");

            Color32[] pixels = mask.GetPixels32();
            int marks = 0;
            for (int index = 0; index < pixels.Length; index++)
            {
                Color32 pixel = pixels[index];
                float ink = Mathf.InverseLerp(55f, 210f, Mathf.Min(pixel.r, pixel.g));
                if (pixel.a >= 128 && ink > .9f) marks++;
                byte alpha = pixel.a < 128 ? (byte)0 : (byte)Mathf.RoundToInt(Mathf.Lerp(64f, 255f, ink));
                pixels[index] = new Color32(255, 255, 255, alpha);
            }
            if (marks < 100) throw new BuildFailedException($"Маска прибора {name} лишилась делений.");

            mask.SetPixels32(pixels);
            mask.wrapMode = TextureWrapMode.Clamp;
            mask.filterMode = FilterMode.Trilinear;
            mask.Apply();
            if (create) AssetDatabase.CreateAsset(mask, path);
            else EditorUtility.SetDirty(mask);
            Debug.Log($"KV-NIVA DIAL {name} marks={marks}");
            return mask;
        }

        static void InstrumentQuad(string name, Transform parent, Material material, Vector3 center, Quaternion rotation, Vector2 size)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Quad);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.SetPositionAndRotation(center, rotation);
            item.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = item.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            UnityEngine.Object.DestroyImmediate(item.GetComponent<Collider>());
        }

        static void BuildCourse(Transform root)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new BuildFailedException("Полигон: недоступен URP Lit.");
            Material asphalt = MaterialAsset("Асфальт", lit, new Color(.23f, .24f, .25f));
            Material grass = MaterialAsset("Трава", lit, new Color(.34f, .43f, .29f));
            Material markings = MaterialAsset("Разметка", lit, new Color(.89f, .87f, .73f));
            Material curb = MaterialAsset("Бетон", lit, new Color(.52f, .51f, .47f));
            Material cones = MaterialAsset("Оранжевый", lit, new Color(.94f, .39f, .14f));

            Box("Газон", root, grass, new Vector3(0f, -.33f, 15f), new Vector3(148f, .5f, 180f), true);
            Box("Асфальт", root, asphalt, new Vector3(0f, -.1f, 15f), new Vector3(22f, .2f, 68f), true);
            Box("Левый бордюр", root, curb, new Vector3(-10.95f, .06f, 15f), new Vector3(.28f, .12f, 68f), true);
            Box("Правый бордюр", root, curb, new Vector3(10.95f, .06f, 15f), new Vector3(.28f, .12f, 68f), true);
            for (int i = 0; i < 10; i++)
            {
                float z = -13f + i * 6f;
                Box("Пунктир", root, markings, new Vector3(2.1f, .009f, z), new Vector3(.13f, .012f, 2.9f), false);
                Box("Ориентир слева", root, cones, new Vector3(-4.25f, .23f, z + 2.5f), new Vector3(.23f, .46f, .23f), false);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Край полосы", root, markings, new Vector3(side * 9.4f, .009f, 15f), new Vector3(.12f, .012f, 64f), false);
                Box("Парковочное место", root, markings, new Vector3(side * 1.34f, .009f, -12f), new Vector3(.08f, .012f, 4.55f), false);
            }
            for (int i = 0; i < 6; i++)
            {
                float z = -10f + i * 11f;
                Box("Стойка ограждения", root, curb, new Vector3(11.7f, .48f, z), new Vector3(.16f, .96f, .16f), true);
            }
            Box("Ограждение", root, curb, new Vector3(11.7f, .66f, 17.5f), new Vector3(.12f, .18f, 55f), true);
        }

        static void BuildCourtyard(Transform root)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new BuildFailedException("Двор: недоступен URP/Lit.");
            Material asphalt = MaterialAsset("Двор — асфальт", lit, new Color(.26f, .27f, .26f));
            Material lawn = MaterialAsset("Двор — газон", lit, new Color(.30f, .40f, .23f));
            Material border = AssetDatabase.LoadAssetAtPath<Material>(CourtyardMaterials + "Cement.mat");
            Material markings = MaterialAsset("Двор — парковка", lit, new Color(.82f, .80f, .65f));
            if (border == null) throw new BuildFailedException("Двор: не найден материал бордюра.");

            // Размеры двора из #136. Борта и клумбы оставляют свободную полосу и место для высадки.
            Box("Двор", root, asphalt, new Vector3(0f, -.1f, 0f), new Vector3(16.8f, .20f, 24.8f), true);
            Box("Газон вокруг двора", root, lawn, new Vector3(0f, -.18f, 0f), new Vector3(50f, .24f, 46f), false);
            Box("Борт двора", root, border, new Vector3(8.3f, .32f, 0f), new Vector3(.2f, .64f, 24.8f), true);
            Box("Борт двора", root, border, new Vector3(-8.3f, .32f, -9.3f), new Vector3(.2f, .64f, 6.2f), true);
            Box("Борт двора", root, border, new Vector3(-8.3f, .32f, 4.3f), new Vector3(.2f, .64f, 16.2f), true);
            Box("Торец двора", root, border, new Vector3(0f, .32f, 12.3f), new Vector3(16.8f, .64f, .2f), true);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Торец двора", root, border, new Vector3(side * 5.4f, .32f, -12.3f), new Vector3(6f, .64f, .2f), true);
                Box("Клумба", root, border, new Vector3(side * 3.5f, .20f, 4f), new Vector3(1.32f, .40f, 2.15f), true);
                Box("Зелень клумбы", root, lawn, new Vector3(side * 3.5f, .44f, 4f), new Vector3(1.14f, .18f, 1.97f), false);
                Box("Линия парковки", root, markings, new Vector3(side * 1.33f, .003f, -9f), new Vector3(.07f, .006f, 4.48f), false);
            }
            CopyCourtyardVisuals(root);
        }

        static void CopyCourtyardVisuals(Transform root)
        {
            var reference = EditorSceneManager.OpenPreviewScene(CourtyardReference);
            try
            {
                var frontage = new GameObject("Фасад и деревья из демодвора");
                frontage.transform.SetParent(root, false);
                frontage.transform.SetLocalPositionAndRotation(new Vector3(15.35f, -.015f, -1.5f), Quaternion.Euler(0f, 90f, 0f));
                int count = 0;
                foreach (var source in reference.GetRootGameObjects())
                {
                    if (!source.TryGetComponent<MeshFilter>(out var mesh) || !mesh.sharedMesh ||
                        !source.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                    // Переносим только сетки и материалы. Камера, скрипты и освещение исходной сцены не копируются.
                    CopyMesh(source.name, frontage.transform, source.transform.localPosition, source.transform.localRotation,
                        source.transform.localScale, mesh.sharedMesh, renderer.sharedMaterials);
                    if (source.name == "Bench L")
                    {
                        CopyMesh("Скамейка двора", root, new Vector3(-5.7f, 0f, -1f), Quaternion.Euler(0f, 90f, 0f),
                            source.transform.localScale, mesh.sharedMesh, renderer.sharedMaterials);
                        Box("Коллизия скамейки", root, renderer.sharedMaterial, new Vector3(-5.7f, .41f, -1f),
                            new Vector3(.46f, .82f, 1.12f), true, visible: false);
                    }
                    count++;
                }
                if (count != 13) throw new BuildFailedException($"Двор: ожидалось 13 сеток демодвора, получено {count}.");
            }
            finally { EditorSceneManager.ClosePreviewScene(reference); }
        }

        static void CopyMesh(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale,
            Mesh mesh, Material[] materials)
        {
            var item = new GameObject(name);
            if (item.scene != parent.gameObject.scene) SceneManager.MoveGameObjectToScene(item, parent.gameObject.scene);
            item.transform.SetParent(parent, false);
            item.transform.SetLocalPositionAndRotation(position, rotation);
            item.transform.localScale = scale;
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        static void LightCourse(Transform root, bool courtyard = false)
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null) throw new BuildFailedException("Полигон: недоступен Skybox/Procedural.");
            Material sky = MaterialAsset("Небо", skyShader, Color.white);
            sky.SetColor("_SkyTint", new Color(.53f, .66f, .78f));
            sky.SetColor("_GroundColor", new Color(.49f, .51f, .43f));
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.73f, .78f, .85f);
            RenderSettings.ambientEquatorColor = new Color(.47f, .53f, .60f);
            RenderSettings.ambientGroundColor = new Color(.35f, .37f, .32f);

            Light sun = AddLight("Солнце", root, LightType.Directional, new Color(1f, .92f, .80f), courtyard ? 1.75f : 1.35f,
                Vector3.zero, courtyard ? new Vector3(35f, -46f, 0f) : new Vector3(46f, -43f, 0f));
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }

        static Material MaterialAsset(string name, Shader shader, Color color)
        {
            string path = $"{DirectoryPath}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .18f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Box(string name, Transform root, Material material, Vector3 position, Vector3 size, bool solid, bool visible = true)
        {
            GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = name;
            item.layer = WorldLayer;
            item.transform.SetParent(root, false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            var renderer = item.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.enabled = visible;
            if (!solid) UnityEngine.Object.DestroyImmediate(item.GetComponent<Collider>());
        }

        static Light AddLight(string name, Transform root, LightType type, Color color, float intensity, Vector3 position, Vector3 euler)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = position;
            light.transform.localEulerAngles = euler;
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            return light;
        }
    }
}
