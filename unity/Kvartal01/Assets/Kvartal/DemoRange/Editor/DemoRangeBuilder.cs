using System.IO;
using Kvartal.Actors.Civilian;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using Kvartal.FpsViewmodelLab;
using Rig = Kvartal.FpsViewmodelLab.FpsViewmodelLab;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Kvartal.DemoRange.Editor
{
    public static class DemoRangeBuilder
    {
        public static void Install(Transform yard, NivaPilot pilot, CharacterController player,
            Camera view, string generatedDirectory)
        {
            foreach (string point in new[] { "Stop", "FiringLine", "Target", "SwatStart", "Cover", "Pane" })
                if (!yard.Find(point)) throw new BuildFailedException($"DemoYard: missing {point}.");

            var handArt = D1ModelSetup.Prepare(pilot.gameObject.scene);
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Мишень";
            plate.transform.SetParent(yard.Find("Target"), false);
            plate.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            plate.transform.localScale = new Vector3(1.7f, 2.4f, .2f);
            plate.GetComponent<Renderer>().sharedMaterial = PlateMaterial(generatedDirectory);
            plate.AddComponent<D1Surface>().kind = "metal";
            var target = plate.AddComponent<D1Target>();

            var hitbox = new GameObject("Приёмник попаданий игрока") { layer = 11 };
            hitbox.transform.SetParent(player.transform, false);
            var capsule = hitbox.AddComponent<CapsuleCollider>();
            capsule.center = player.center;
            capsule.height = player.height;
            capsule.radius = player.radius;
            capsule.isTrigger = true;
            var receiver = hitbox.AddComponent<D2HealthReceiver>();

            var route = pilot.gameObject.AddComponent<CourtyardRange>();
            pilot.GetComponent<D1View>().artPrefab = handArt;
            const string civilianPath = "Assets/Kvartal/Actors/Civilian/CivilianHumanoid.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(civilianPath);
            if (!prefab || !prefab.TryGetComponent(out CivilianVisual civilian))
                throw new BuildFailedException($"DemoRange: missing {civilianPath}.");
            route.Configure(pilot, yard, player.transform, view, capsule, receiver, target, civilian);
            route.ConfigureYarik(LitMaterial(generatedDirectory + "/Yarik.mat", Color.white), handArt);
            const string weaponPath = "Assets/FpsViewmodelLabLocal/Generated/CourtyardWeapons.prefab";
            try
            {
                FpsViewmodelLabScene.SaveRoomRig(weaponPath);
            }
            catch (InvalidDataException error)
            {
                throw new BuildFailedException("Courtyard weapons require FPS Animation Pro and Knife FPS Animations. " +
                    "Run tools/fps-viewmodel-lab/stage.py with both licensed packages. " + error.Message);
            }
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(weaponPath);
            if (!rigPrefab || !rigPrefab.TryGetComponent(out Rig weapons)) throw new BuildFailedException($"Missing courtyard weapon rig at {weaponPath}.");
            route.ConfigureWeapons(weapons);
            Debug.Log("KV-RANGE SCENE M1911, AKX200, knife, target, pane, SWAT, audio");
        }

        static Material PlateMaterial(string directory) =>
            LitMaterial(directory + "/RangeTarget.mat", new Color(.93f, .64f, .19f));

        static Material LitMaterial(string path, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new BuildFailedException("DemoRange: URP/Lit is unavailable.");
            material = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        public static void CopyNotices(string directory)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
            foreach (string name in new[] { "fps-viewmodel-lab.md", "demo-yard.md", "demo-reactions.md", "demo-audio-05.md", "people.md" })
                File.Copy(Path.Combine(root, "credits", name), Path.Combine(directory, name), true);
            File.Copy(Path.Combine(Application.dataPath, "Kvartal/DemoPistol/CREDITS.txt"),
                Path.Combine(directory, "demo-pistol-credits.txt"), true);
        }
    }
}
