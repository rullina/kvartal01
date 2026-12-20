using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kvartal.DemoYard.Editor
{
    // Only generated assets belong here. VisualDemo and the district sources stay immutable.
    sealed class YardArt
    {
        const string Output = DemoYardBuilder.Path + "/Generated";
        const string Demo = "Assets/Kvartal/VisualDemo/";
        internal const string Pack = "Assets/Kvartal/Environment/Steps01_13/";
        public const float AsphaltTile = 3.5f;
        public readonly Mesh Cube;
        public readonly Material Asphalt, Grass, Paint, Plinth, Metal, Leaves;
        public readonly Material Paving = Source("Paving"), Brick = Source("Brick"), Cement = Source("Cement"),
            Soil = Source("Soil"), Steel = Source("Steel"), Trim = Source("Trim");
        readonly Dictionary<string, Material> palette = new();
        readonly Dictionary<Vector3, Mesh> boxes = new();
        int batch;

        public YardArt(Mesh cube)
        {
            Cube = cube;
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder(DemoYardBuilder.Path, "Generated");
            Plinth = Tint("Retaining", Cement, new Color(.59f,.62f,.60f));
            Paint = Tint("Old paint", Cement, new Color(1.04f,1.01f,.88f));
            Leaves = Tint("Greenery", Source("Foliage"), new Color(.72f,.76f,.63f));
            Leaves.SetFloat("_Cutoff", .33f);
            EditorUtility.SetDirty(Leaves);
            Grass = District("grass", new Color(.73f,.78f,.68f), .22f);
            Metal = District("metal", new Color(.67f,.72f,.74f), .58f);
            Metal.SetFloat("_Metallic", .39f);
            EditorUtility.SetDirty(Metal);
            Asphalt = District("asphalt", new Color(.92f,.95f,.97f), .69f);
            Asphalt.SetTexture("_DetailAlbedoMap", RoadWear.Bake());
            Asphalt.SetTextureScale("_DetailAlbedoMap", new Vector2(AsphaltTile / 16.8f, AsphaltTile / 24.8f));
            Asphalt.SetTextureOffset("_DetailAlbedoMap", new Vector2(.5f,.5f));
            Asphalt.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(Asphalt);
        }

        internal static T Load<T>(string path) where T : Object
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            return value ? value : throw new FileNotFoundException("DemoYard: " + path);
        }

        static Material Source(string name) => Load<Material>(Demo + "Materials/" + name + ".mat");

        internal static T Keep<T>(string id, T item) where T : Object
        {
            string path = Output + "/" + id + (item is Material ? ".mat" : ".asset");
            item.name = id;
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(item, path);
                return item;
            }
            EditorUtility.CopySerialized(item, existing);
            Object.DestroyImmediate(item);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        public Mesh SaveBatch(Mesh mesh) => Keep("Block-" + batch++, mesh);

        Material Tint(string id, Material source, Color tint, string texture = null)
        {
            if (palette.TryGetValue(id, out Material known)) return known;
            var mat = new Material(source);
            mat.SetColor("_BaseColor", tint);
            if (texture != null) mat.SetTexture("_BaseMap", Load<Texture2D>(Pack + "textures/" + texture + "_albedo.png"));
            palette[id] = Keep(id, mat);
            return palette[id];
        }

        // Keep metric tiling and TangentSpace normals. The old district packed roughness
        // into alpha. URP Lit expects smoothness there. No duplicate source PNGs in Git.
        Material District(string name, Color color, float smooth)
        {
            string tex = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../../assets/env/tex", name));
            var data = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!data.LoadImage(File.ReadAllBytes(tex + "_albedo_rough.png")))
                throw new InvalidDataException(tex);
            Color32[] pixels = data.GetPixels32();
            for (int i = 0; i < pixels.Length; ++i) pixels[i].a = (byte)(255 - pixels[i].a);
            data.SetPixels32(pixels);
            data.filterMode = FilterMode.Trilinear;
            data.anisoLevel = 8;
            data.Apply();
            data.Compress(true);
            data.Apply(false);
            string normal = Output + "/" + name + "_normal.jpg";
            File.Copy(tex + "_normal.jpg", normal, true);
            AssetDatabase.ImportAsset(normal, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(normal);
            importer.textureType = TextureImporterType.NormalMap;
            importer.sRGBTexture = false;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
            var mat = new Material(Paving);
            mat.SetTexture("_BaseMap", Keep(name + "_color", data));
            mat.SetTexture("_BumpMap", Load<Texture2D>(normal));
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_BumpScale", name == "grass" ? .75f : name == "metal" ? .48f : 1f);
            mat.SetColor("_BaseColor", color);
            return Keep(name, mat);
        }

        public void Dress(Transform part, Material material, float tile)
        {
            var scale = part.localScale / tile;
            if (!boxes.TryGetValue(scale, out var mesh))
            {
                mesh = Object.Instantiate(Cube);
                Vector3[] vertices = mesh.vertices, normals = mesh.normals;
                var uv = new Vector2[vertices.Length];
                for (int i = 0; i < vertices.Length; ++i)
                    uv[i] = YardMesh.Project(Vector3.Scale(vertices[i], scale), normals[i]);
                mesh.uv = uv;
                mesh.RecalculateTangents();
                boxes[scale] = mesh = Keep("Unit-" + boxes.Count, mesh);
            }
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // Authoring slots of Environment/Steps01_13. Replace a finish here for all instances.
        public Material Finish(string slot, int variant)
        {
            switch (slot)
            {
                case "window_lit_warm": return variant % 3 == 0 ? Source("Glass")
                    : Tint("Curtains", Source("Glass"), new Color(.44f,.415f,.35f));
                case "window_dark_night": return variant % 4 < 2 ? Source("Glass")
                    : Tint("Blinds", Source("Glass"), new Color(.37f,.43f,.45f));
                case "concrete_panel_weathered":
                    return variant % 2 == 0 ? Cement : Tint("Warm panels", Cement, new Color(.91f,.82f,.70f));
                case "brick_parapet_weathered": return Brick;
                case "po2_concrete_slab": return Cement;
                case "po2_diamond_facet": return Tint("Cast concrete", Cement, new Color(.77f,.76f,.72f));
                case "concrete_fbs_block": case "concrete_stair_grey": case "sidewalk_concrete": return Cement;
                case "curb_concrete_worn": case "panel_seam_grey": return Plinth;
                case "paint_white_worn": case "sodium_lamp_amber": return Trim;
                case "sign_podezd_num": case "podezd_sign_albedo":
                    return Tint("Entrance", Trim, Color.white, "podezd_sign");
                case "sign_danger_6kv": case "danger_6kv_albedo":
                    return Tint("Danger", Trim, Color.white, "danger_6kv");
                case "sign_garage_num": case "garage_number_47_albedo":
                    return Tint("Garage", Trim, Color.white, "garage_number_47");
                case "notice_board_yard": case "yard_notice_board_albedo":
                    return Tint("Notice", Trim, Color.white, "yard_notice_board");
                case "wood_birch_worn": case "wood_plank_rough": case "wood_birch_worn_albedo":
                    return Tint("Boards", Trim, new Color(.75f,.70f,.63f), "wood_birch_worn");
                case "wood_plywood_chair":
                    return Tint("Plywood", Trim, new Color(.63f,.46f,.32f), "wood_birch_worn");
                case "door_frame_grey": return Tint("Classroom frame", Steel, new Color(.53f,.56f,.54f));
                case "door_paint_cream": return Tint("Classroom door", Trim, new Color(.86f,.81f,.68f));
                case "brass_hardware": return Tint("Brass", Metal, new Color(.72f,.55f,.30f));
                case "plaque_blue_sign": return Tint("Classroom plaque", Trim, Color.white, "plaque_203");
                case "steel_entry_door_brown": case "fire_escape_rusty": case "valve_red_weathered":
                case "wood_trim_dark": return Tint("Oxide", Steel, new Color(.40f,.23f,.16f));
                case "rubber_black": case "hazard_black": case "steel_hatch_dark":
                    return Tint("Charcoal", Steel, new Color(.12f,.13f,.14f));
                case "dumpster_green_rust": case "metal_enamel_olive":
                    return Tint("Aged enamel", Metal, new Color(.46f,.77f,.61f));
                case "rack_paint_teal":
                    return Tint("Enamel", Steel, new Color(.18f,.38f,.31f));
                case "garage_blue_weathered": case "steel_utility_door":
                    return Tint("Blue doors", Metal, new Color(.45f,.68f,.83f));
                case "bus_shelter_blue":
                    return variant % 3 == 0 ? Tint("Petrol", Steel, new Color(.22f,.38f,.46f))
                        : variant % 3 == 1 ? Tint("Sage", Steel, new Color(.37f,.46f,.42f))
                        : Tint("Ochre", Steel, new Color(.58f,.47f,.36f));
                case "metal_steel_raw": case "metal_aluminum_frame": case "galvanized_steel_gutter":
                case "corrugated_zinc": case "pipe_insulation_zinc":
                    return Tint("Zinc", Steel, new Color(.52f,.56f,.56f));
                default: return Steel;
            }
        }

        public void Daylight(Light sun)
        {
            var sky = new Material(Load<Shader>(DemoYardBuilder.Path + "/DaylightSky.shader"));
            var hdri = Load<Cubemap>(Demo + "Textures/Kloofendal.hdr");
            sky.SetTexture("_Tex", hdri);
            RenderSettings.skybox = Keep("Daylight", sky);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = hdri;
            RenderSettings.reflectionIntensity = .37f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.61f, .71f, .82f);
            RenderSettings.ambientEquatorColor = new Color(.48f, .52f, .58f);
            RenderSettings.ambientGroundColor = new Color(.37f, .33f, .30f);
            // Side light across the driver's door and the east wall, away from the windscreen.
            sun.color = new Color(1f, .94f, .855f);
            sun.intensity = 1.65f;
            sun.transform.localRotation = Quaternion.Euler(47f, 36.5f, 0);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .94f;
            sun.shadowNormalBias = .25f;
            sun.shadowBias = .22f;
        }
    }
}
