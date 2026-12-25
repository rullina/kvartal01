using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kvartal.DemoPistol
{
    public static class D1ModelSetup
    {
        const string Local = "Assets/Kvartal/DemoPistol/LocalArt";
        const string Legacy = Local + "/Resources/D1ViewArt.prefab";
        const string Result = Local + "/D1ViewArt.prefab";

        [MenuItem("Kvartal/Проверки/D1: подготовить модели")]
        static void PrepareFromMenu()
        {
            Editor.D1BenchMenu.PrepareArt();
        }

        // Must run in the temporary generation scene, never the active user scene.
        public static GameObject Prepare(Scene scene) => Prepare(scene, Result);

        public static GameObject Prepare(Scene scene, string resultPath)
        {
            var project = Directory.GetParent(Application.dataPath).FullName;
            var repo = Path.GetFullPath(Path.Combine(project, "..", ".."));
            var source = Path.Combine(repo, "assets", "weapons", "pistol");
            if (!File.Exists(Path.Combine(source, "fp_pistol.glb")) || !File.Exists(Path.Combine(source, "pm.glb")))
                throw new FileNotFoundException("D1: обе исходные GLB должны быть в " + source);
            Directory.CreateDirectory(Local);
            Directory.CreateDirectory(Path.GetDirectoryName(resultPath));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            // Move only the known old generated prefab; preserve its GUID for existing local scenes.
            if (resultPath == Result && AssetDatabase.LoadAssetAtPath<GameObject>(Legacy) != null)
            {
                string migration = AssetDatabase.MoveAsset(Legacy, Result);
                if (!string.IsNullOrEmpty(migration))
                    throw new InvalidOperationException("D1: локальный Resources-префаб не перенесён: " + migration);
            }
            var handsAsset = Import(source, "fp_pistol.glb");
            var pistolAsset = Import(source, "pm.glb");
            var stage = Editor.D1BenchMenu.NewOwnedObject(scene, HideFlags.None, "D1ViewArt");
            try
            {
                var view = stage.AddComponent<D1View>();
                var handsHolder = Child(stage.transform, "HandsPose");
                view.hands = Attach(handsAsset, handsHolder);
                var bones = view.hands.GetComponentsInChildren<Transform>(true);
                var origin = bones.FirstOrDefault(bone =>
                    bone.name.IndexOf("rif_0", StringComparison.OrdinalIgnoreCase) >= 0);
                view.idleClip = Clip("FPS_Pistol_Idle");
                view.flashClip = Clip("FPS_Pistol_Fire");
                view.reloadClip = Clip("FPS_Pistol_Reload_easy");
                if (view.idleClip == null || view.flashClip == null || view.reloadClip == null)
                    throw new InvalidOperationException("D1: импорт рук не вернул все три требуемых клипа.");
                view.idleClip.SampleAnimation(view.hands, 0f);
                // glTFast 6.x negates X and preserves +Z forward, matching Unity's camera.
                handsHolder.localRotation = Quaternion.identity;
                var grip = Find(bones, "PBody_058");
                if (origin == null || grip == null)
                    throw new InvalidOperationException("D1: не найдены художественные привязки rif_0/PBody_058 в модели рук.");
                handsHolder.localPosition -= stage.transform.InverseTransformPoint(origin.position);
                // glTFast names the skinned GameObjects Object_9/91/93/95, whereas
                // the source mesh names distinguish the arms from the three XD meshes.
                int hidden = 0, retained = 0;
                foreach (var renderer in view.hands.GetComponentsInChildren<Renderer>(true))
                {
                    var mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                        : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                    string meshName = mesh != null ? mesh.name.ToLowerInvariant() : "";
                    var materials = renderer.sharedMaterials;
                    bool arms = meshName.Contains("arms_arms") ||
                        materials.Any(m => m != null && string.Equals(m.name, "arms", StringComparison.OrdinalIgnoreCase));
                    bool xd = meshName.Contains("xd_frame") || PathTo(renderer.transform, handsHolder).Contains("xd_frame") ||
                        renderer.name == "Object_91" || renderer.name == "Object_93" || renderer.name == "Object_95";
                    if (arms == xd)
                        throw new InvalidOperationException($"D1: неизвестный рендерер пакета рук: {renderer.name}, mesh={meshName}");
                    renderer.enabled = arms;
                    if (xd) hidden++; else retained++;
                }
                if (hidden != 3 || retained != 1)
                    throw new InvalidOperationException($"D1: ожидаются три скрытые сетки XD и одни руки, получено {hidden}/{retained}.");

                // Align PM frame/slide/trigger to the native pistol pose authored under PBody_058.
                var mount = Child(grip, "D1ArtMount");
                mount.localPosition = new Vector3(-0.0510f, 0.0461f, 0.0571f);
                mount.localRotation = Quaternion.Euler(-16.06f, 0f, 0f);
                mount.localScale = Vector3.one * 0.6f;
                var pistol = Attach(pistolAsset, mount);
                view.pistol = pistol;
                var parts = pistol.GetComponentsInChildren<Transform>(true);
                var slideBody = Find(parts, "head_base_low.002");
                var magazine = Find(parts, "oboima_low.003");
                if (slideBody == null || magazine == null)
                    throw new InvalidOperationException("D1: отсутствуют подвижные детали художественной модели.");
                var slideGroup = Child(slideBody.parent, "D1SlideGroup");
                foreach (var slidePart in new[] { "head_base_low.002", "head_base_hols_low.002", "mark_front_low.002", "mark_back_low.002", "tubm_low.002" })
                {
                    var part = Find(parts, slidePart);
                    if (part != null) part.SetParent(slideGroup, true);
                }
                view.slide = slideGroup;
                view.magazine = magazine;
                foreach (var renderer in pistol.GetComponentsInChildren<Renderer>(true))
                {
                    var path = PathTo(renderer.transform, mount);
                    if (path.Contains("silen") || path.Contains("oboima_low.002")
                        || path.Contains("bulet") || path.Contains("bot_spring"))
                        renderer.enabled = false;
                }
                if (!pistol.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled))
                    throw new InvalidOperationException("D1: отдельная модель не содержит видимой геометрии.");
                view.flash = Effect(stage.transform, "ArtFlash", PrimitiveType.Sphere,
                    new Vector3(0.006f, 0.008f, 0.185f), new Vector3(0.045f, 0.045f, 0.10f), new Color(1f, 0.66f, 0.16f));
                view.fleck = Effect(stage.transform, "ArtFleck", PrimitiveType.Cube,
                    new Vector3(0.025f, 0.014f, 0.055f), new Vector3(0.008f, 0.008f, 0.017f), new Color(0.85f, 0.63f, 0.3f));

                foreach (var collider in stage.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                foreach (var animator in stage.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var legacy in stage.GetComponentsInChildren<Animation>(true)) legacy.enabled = false;
                var prefab = PrefabUtility.SaveAsPrefabAsset(stage, resultPath);
                if (prefab == null)
                    throw new InvalidOperationException("D1: не удалось записать локальный префаб.");
                Debug.Log($"D1: glTFast imported both models, suppressed {hidden} original renderers, staged {resultPath}.");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(stage);
            }
        }

        static string Import(string source, string file)
        {
            var path = Local + "/" + file;
            File.Copy(Path.Combine(source, file), path, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path);
            if (importer == null || importer.GetType().FullName.IndexOf("GLTFast", StringComparison.OrdinalIgnoreCase) < 0)
                throw new InvalidOperationException("D1: glTFast не назначен для " + path);
            return path;
        }

        static GameObject Attach(string path, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new InvalidOperationException("D1: GLB без импортированного GameObject: " + path);
            var art = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            if (art == null) throw new InvalidOperationException("D1: не удалось создать экземпляр " + path);
            PrefabUtility.UnpackPrefabInstance(art, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            return art;
        }

        static AnimationClip Clip(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(Local + "/fp_pistol.glb").OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.EndsWith(name, StringComparison.OrdinalIgnoreCase));

        static Transform Find(Transform[] list, string key) =>
            list.FirstOrDefault(bone => string.Equals(bone.name, key, StringComparison.OrdinalIgnoreCase));

        static string PathTo(Transform item, Transform end)
        {
            var result = "";
            for (var t = item; t != null && t != end; t = t.parent) result += "/" + t.name.ToLowerInvariant();
            return result;
        }

        static Transform Child(Transform parent, string name)
        {
            var t = Editor.D1BenchMenu.NewOwnedObject(parent.gameObject.scene, HideFlags.None, name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Transform Effect(Transform parent, string name, PrimitiveType shape, Vector3 pos, Vector3 size, Color color)
        {
            var node = Editor.D1BenchMenu.NewOwnedObject(parent.gameObject.scene, HideFlags.None, name,
                typeof(MeshFilter), typeof(MeshRenderer));
            node.GetComponent<MeshFilter>().sharedMesh =
                Resources.GetBuiltinResource<Mesh>(shape == PrimitiveType.Sphere ? "New-Sphere.fbx" : "Cube.fbx");
            node.transform.SetParent(parent, false);
            node.transform.localPosition = pos;
            node.transform.localScale = size;
            var materialPath = Local + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) throw new InvalidOperationException("D1: отсутствует URP Unlit.");
                mat = new Material(shader);
                mat.SetColor("_BaseColor", color);
                AssetDatabase.CreateAsset(mat, materialPath);
            }
            node.GetComponent<Renderer>().sharedMaterial = mat;
            node.SetActive(false);
            return node.transform;
        }
    }
}
