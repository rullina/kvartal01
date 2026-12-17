#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace Kvartal.World.Editor
{
    /// <summary>
    /// Builds preview prefabs for the shipped environment pack after Unity imports its OBJ and PNG files.
    /// Generated URP materials and prefab variants live under Assets/Generated/KvartalEnvironment.
    /// </summary>
    public static class Kvartal01EnvAutoSetup
    {
        private const string MenuPath = "Tools/Kvartal01/Setup Imported Environment Pack (Unity 6 URP)";
        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";
        private const string PackRoot = "Assets/Kvartal/Environment/Steps01_13";
        private const string GeneratedRoot = "Assets/Generated/KvartalEnvironment";
        private const string GeneratedLabel = "KvartalEnvironmentSteps01_13Generated";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        // Known Kvartal 01 v1->v2 texture fallbacks (restores textures omitted in fixes_step* .mtl files)
        private static readonly Dictionary<string, string> KnownMaterialAlbedoFallbacks =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "wood_birch_worn", "wood_birch_worn_albedo.png" },
                { "metal_enamel_grey", "metal_enamel_grey_albedo.png" },
                { "slate_chalkboard_green", "slate_chalkboard_albedo.png" },
                { "sign_roof_blue", "roof_exit_sign_albedo.png" },
                { "sign_exit_green", "exit_sign_albedo.png" },
                { "sign_warn_yellow", "warn_380v_albedo.png" },
                { "sign_podezd_num", "podezd_sign_albedo.png" },
                { "sign_school_entrance", "school_entrance_sign_albedo.png" },
                { "brick_parapet_weathered", "brick_parapet_albedo.png" }
            };

        // Known Kvartal 01 night/emissive fallbacks (restores emission omitted in fixes_step* .mtl files)
        private static readonly Dictionary<string, Color> KnownEmissiveFallbacks =
            new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
            {
                { "beacon_red_aviation", new Color(1.00f, 0.14f, 0.10f, 1f) },
                { "floodlight_lens_cool", new Color(0.88f, 0.94f, 1.00f, 1f) },
                { "lamp_cage_warm", new Color(1.00f, 0.88f, 0.55f, 1f) },
                { "scoreboard_led_74", new Color(1.00f, 0.48f, 0.16f, 1f) },
                { "sign_bus_stop", new Color(0.80f, 0.72f, 0.48f, 1f) },
                { "sign_exit_green", new Color(0.15f, 0.85f, 0.35f, 1f) },
                { "sign_press_kiosk", new Color(0.80f, 0.72f, 0.48f, 1f) },
                { "sodium_lamp_amber", new Color(1.00f, 0.72f, 0.30f, 1f) },
                { "window_lit_warm", new Color(0.96f, 0.74f, 0.36f, 1f) }
            };

        [Serializable]
        private class AssetMetaJson
        {
            public string asset_id;
            public ColliderMetaJson[] colliders;
        }

        [Serializable]
        private class ColliderMetaJson
        {
            public string type;
            public string name;
            public float[] center;
            public float[] size;
            public float[] rotation_euler;
            public bool is_trigger;
        }

        private class PackModel
        {
            public string Id;
            public GameObject Source;
            public AssetMetaJson Meta;
            public Dictionary<string, ParsedMtlMaterial> Materials;
        }

        private class ParsedMtlMaterial
        {
            public string Name;
            public Color BaseColor = new Color(0.5f, 0.5f, 0.5f, 1f);
            public float Alpha = 1f;
            public float Smoothness = 0.30f;
            public float Metallic = 0f;
            public bool HasEmission;
            public Color EmissionColor = Color.black;
            public bool IsTransparent;
            public string MapKdBasename;
        }

        [MenuItem(MenuPath)]
        public static void SetupImportedEnvironmentPack()
        {
            Shader urpLit = Shader.Find(UrpLitShaderName);
            if (urpLit == null)
            {
                Debug.LogError("[Kvartal01EnvAutoSetup] URP Lit shader is unavailable.");
                return;
            }

            var models = LoadPackModels();
            var textureIndex = IndexPackTextures();
            string materialsFolder = GeneratedRoot + "/Materials";
            string prefabsFolder = GeneratedRoot + "/Prefabs";
            EnsureAssetFolderExists(materialsFolder);
            EnsureAssetFolderExists(prefabsFolder);

            var materialCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            int colliderCount = 0;
            int unmatchedMaterialCount = 0;
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                for (int i = 0; i < models.Count; i++)
                {
                    PackModel model = models[i];
                    EditorUtility.DisplayProgressBar(
                        "Kvartal 01 URP Setup", model.Id, (float)i / models.Count);

                    var replacements = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
                    foreach (ParsedMtlMaterial source in model.Materials.Values)
                    {
                        bool useModelVariant = IsModelMaterialVariant(source);
                        string key = useModelVariant ? model.Id + "__" + source.Name : source.Name;
                        if (!materialCache.TryGetValue(key, out Material replacement))
                        {
                            string path = materialsFolder + "/" + SanitizeFileName(key) + ".mat";
                            replacement = CreateOrUpdateUrpMaterial(path, urpLit, source, textureIndex, useModelVariant);
                            materialCache.Add(key, replacement);
                        }
                        replacements.Add(source.Name, replacement);
                    }

                    string prefabPath = prefabsFolder + "/" + SanitizeFileName(model.Id) + ".prefab";
                    colliderCount += BuildPrefab(previewScene, model, replacements, prefabPath, out int unmatched);
                    unmatchedMaterialCount += unmatched;
                }

                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                EditorSceneManager.ClosePreviewScene(previewScene);
            }

            Debug.Log("[Kvartal01EnvAutoSetup] " + models.Count + " prefabs, " + materialCache.Count +
                " URP materials, " + colliderCount + " box colliders, " + unmatchedMaterialCount +
                " renderer slots without a matching MTL name. Output: " + GeneratedRoot);
        }

        private static List<PackModel> LoadPackModels()
        {
            string modelsPath = PackRoot + "/assets";
            string fullModelsPath = AssetPathToFullPath(modelsPath);
            if (!Directory.Exists(fullModelsPath))
            {
                throw new DirectoryNotFoundException(modelsPath);
            }

            var models = new List<PackModel>();
            string[] folders = Directory.GetDirectories(fullModelsPath);
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            foreach (string folder in folders)
            {
                string id = Path.GetFileName(folder);
                string stem = Path.Combine(folder, id);
                string sourcePath = modelsPath + "/" + id + "/" + id + ".obj";
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                if (source == null)
                {
                    throw new InvalidDataException("Unity has not imported " + sourcePath);
                }

                AssetMetaJson meta = JsonUtility.FromJson<AssetMetaJson>(File.ReadAllText(stem + ".meta.json"));
                if (meta == null || meta.asset_id != id || meta.colliders == null || meta.colliders.Length == 0)
                {
                    throw new InvalidDataException("Missing collider metadata for " + id);
                }
                foreach (ColliderMetaJson collider in meta.colliders)
                {
                    if (collider == null || collider.type != "BoxCollider" ||
                        !IsVector(collider.center) || !IsVector(collider.size) ||
                        collider.size[0] <= 0f || collider.size[1] <= 0f || collider.size[2] <= 0f ||
                        (collider.rotation_euler != null && !IsVector(collider.rotation_euler)))
                    {
                        throw new InvalidDataException("Invalid collider metadata for " + id);
                    }
                }
                var materials = ParseMtlFile(stem + ".mtl");
                if (materials.Count == 0)
                {
                    throw new InvalidDataException("Missing MTL definitions for " + id);
                }
                models.Add(new PackModel { Id = id, Source = source, Meta = meta, Materials = materials });
            }

            if (models.Count == 0)
            {
                throw new InvalidDataException("No models found in " + modelsPath);
            }
            return models;
        }

        private static Dictionary<string, string> IndexPackTextures()
        {
            string texturesPath = PackRoot + "/textures";
            var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string fullPath in Directory.GetFiles(AssetPathToFullPath(texturesPath), "*.png"))
            {
                string basename = Path.GetFileName(fullPath);
                index.Add(basename, texturesPath + "/" + basename);
            }
            return index;
        }

        private static bool IsVector(float[] values)
        {
            if (values == null || values.Length != 3)
            {
                return false;
            }
            foreach (float value in values)
            {
                if (float.IsNaN(value) || float.IsInfinity(value))
                {
                    return false;
                }
            }
            return true;
        }

        private static Dictionary<string, ParsedMtlMaterial> ParseMtlFile(string mtlFullPath)
        {
            var result = new Dictionary<string, ParsedMtlMaterial>(StringComparer.OrdinalIgnoreCase);
            ParsedMtlMaterial current = null;

            string[] lines = File.ReadAllLines(mtlFullPath);
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line))
                {
                    continue;
                }

                if (line.StartsWith("newmtl ", StringComparison.OrdinalIgnoreCase))
                {
                    string matName = line.Substring(7).Trim();
                    current = new ParsedMtlMaterial { Name = matName };
                    result[matName] = current;
                    continue;
                }

                if (current == null)
                {
                    continue;
                }

                if (line.StartsWith("Kd ", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseColor3(line.Substring(3), out Color kd))
                    {
                        current.BaseColor = kd;
                    }
                }
                else if (line.StartsWith("d ", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFloat(line.Substring(2), out float d))
                    {
                        current.Alpha = Mathf.Clamp01(d);
                        if (current.Alpha < 0.999f)
                        {
                            current.IsTransparent = true;
                        }
                    }
                }
                else if (line.StartsWith("map_Kd ", StringComparison.OrdinalIgnoreCase))
                {
                    string refPath = line.Substring(7).Trim();
                    current.MapKdBasename = Path.GetFileName(refPath.Replace('\\', '/'));
                }
                else if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    string comment = line.Substring(1).Trim();
                    if (comment.StartsWith("URP_Smoothness ", StringComparison.OrdinalIgnoreCase))
                    {
                        if (TryParseFloat(comment.Substring(15), out float sm))
                        {
                            current.Smoothness = Mathf.Clamp01(sm);
                        }
                    }
                    else if (comment.StartsWith("URP_Metallic ", StringComparison.OrdinalIgnoreCase))
                    {
                        if (TryParseFloat(comment.Substring(13), out float met))
                        {
                            current.Metallic = Mathf.Clamp01(met);
                        }
                    }
                    else if (comment.StartsWith("URP_Alpha ", StringComparison.OrdinalIgnoreCase))
                    {
                        if (TryParseFloat(comment.Substring(10), out float alpha))
                        {
                            current.Alpha = Mathf.Clamp01(alpha);
                            if (current.Alpha < 0.999f)
                            {
                                current.IsTransparent = true;
                            }
                        }
                    }
                    else if (comment.StartsWith("URP_SurfaceType ", StringComparison.OrdinalIgnoreCase))
                    {
                        string surfaceType = comment.Substring(16).Trim();
                        if (string.Equals(surfaceType, "Transparent", StringComparison.OrdinalIgnoreCase))
                        {
                            current.IsTransparent = true;
                        }
                    }
                    else if (comment.StartsWith("URP_EmissionColor ", StringComparison.OrdinalIgnoreCase))
                    {
                        if (TryParseColor3(comment.Substring(18), out Color em))
                        {
                            current.HasEmission = em.r > 0.001f || em.g > 0.001f || em.b > 0.001f;
                            current.EmissionColor = em;
                        }
                    }
                }
            }

            return result;
        }

        private static bool IsModelMaterialVariant(ParsedMtlMaterial material)
        {
            // These names have different definitions in the canonical MTL files.
            return string.Equals(material.Name, "window_lit_warm", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(material.Name, "sodium_lamp_amber", StringComparison.OrdinalIgnoreCase) ||
                   (string.Equals(material.Name, "case_black_abs", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrEmpty(material.MapKdBasename));
        }

        private static Material CreateOrUpdateUrpMaterial(
            string matAssetPath,
            Shader urpLit,
            ParsedMtlMaterial mtlData,
            Dictionary<string, string> textureIndex,
            bool isAssetSpecificOverride)
        {
            Material mat = LoadOwnedAsset<Material>(matAssetPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matAssetPath);
                AssetDatabase.SetLabels(mat, new[] { GeneratedLabel });
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            // Resolve Albedo Texture (direct map_Kd or v1->v2 regression fallback)
            string albedoBasename = mtlData.MapKdBasename;
            if (string.IsNullOrEmpty(albedoBasename) && !isAssetSpecificOverride)
            {
                KnownMaterialAlbedoFallbacks.TryGetValue(mtlData.Name, out albedoBasename);
            }

            Texture2D albedoTex = null;
            if (!string.IsNullOrEmpty(albedoBasename) && textureIndex.TryGetValue(albedoBasename, out string texAssetPath))
            {
                albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
            }
            if (!string.IsNullOrEmpty(albedoBasename) && albedoTex == null)
            {
                Debug.LogWarning("[Kvartal01EnvAutoSetup] Texture not imported: " + albedoBasename);
            }

            // Base color: use white tint when an albedo texture is bound so baked sRGB signage/wood stays accurate
            Color baseColor = albedoTex != null ? Color.white : mtlData.BaseColor;
            baseColor.a = mtlData.IsTransparent ? mtlData.Alpha : 1f;
            mat.SetColor(BaseColorId, baseColor);
            mat.SetTexture(BaseMapId, albedoTex);

            // PBR scalar parameters
            mat.SetFloat(SmoothnessId, mtlData.Smoothness);
            mat.SetFloat(MetallicId, mtlData.Metallic);

            // Surface Type: Transparent vs Opaque (Unity 6 URP Lit)
            bool isGlass = mtlData.IsTransparent ||
                           string.Equals(mtlData.Name, "glass_window_pane", StringComparison.OrdinalIgnoreCase);

            if (isGlass)
            {
                if (baseColor.a >= 0.999f)
                {
                    baseColor.a = 0.28f;
                    mat.SetColor(BaseColorId, baseColor);
                }

                mat.SetFloat(SurfaceId, 1f);
                mat.SetFloat(BlendId, 0f);
                mat.SetFloat(AlphaClipId, 0f);
                mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                mat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat(ZWriteId, 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat(SurfaceId, 0f);
                mat.SetFloat(AlphaClipId, 0f);
                mat.SetFloat(SrcBlendId, (float)BlendMode.One);
                mat.SetFloat(DstBlendId, (float)BlendMode.Zero);
                mat.SetFloat(ZWriteId, 1f);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }

            // Emission (night windows, signs, lamps, LEDs, floodlights)
            bool enableEmission = mtlData.HasEmission;
            Color emissionColor = mtlData.EmissionColor;
            if (!enableEmission && KnownEmissiveFallbacks.TryGetValue(mtlData.Name, out Color fallbackEm))
            {
                enableEmission = true;
                emissionColor = fallbackEm;
            }

            if (enableEmission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, emissionColor);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static int BuildPrefab(
            Scene previewScene,
            PackModel model,
            Dictionary<string, Material> replacements,
            string prefabPath,
            out int unmatchedMaterials)
        {
            LoadOwnedAsset<GameObject>(prefabPath);
            unmatchedMaterials = 0;
            GameObject root = new GameObject(model.Id);
            try
            {
                SceneManager.MoveGameObjectToScene(root, previewScene);
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model.Source, previewScene);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);

                foreach (Collider importedCollider in visual.GetComponentsInChildren<Collider>(true))
                {
                    if (importedCollider.enabled)
                    {
                        importedCollider.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(importedCollider);
                    }
                }

                foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] materials = renderer.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        Material source = materials[i];
                        if (source != null && replacements.TryGetValue(source.name, out Material replacement))
                        {
                            materials[i] = replacement;
                            changed = true;
                        }
                        else
                        {
                            string name = source == null ? "(none)" : source.name;
                            Debug.LogWarning("[Kvartal01EnvAutoSetup] " + model.Id +
                                ": no MTL match for renderer material " + name);
                            unmatchedMaterials++;
                        }
                    }
                    if (changed)
                    {
                        renderer.sharedMaterials = materials;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    }
                }

                var collidersRoot = new GameObject("Colliders");
                SceneManager.MoveGameObjectToScene(collidersRoot, previewScene);
                collidersRoot.transform.SetParent(root.transform, false);
                foreach (ColliderMetaJson source in model.Meta.colliders)
                {
                    var node = new GameObject(string.IsNullOrEmpty(source.name) ? "BoxCollider" : source.name);
                    SceneManager.MoveGameObjectToScene(node, previewScene);
                    node.transform.SetParent(collidersRoot.transform, false);
                    node.transform.localPosition = ToVector(source.center);
                    if (source.rotation_euler != null)
                    {
                        node.transform.localRotation = Quaternion.Euler(ToVector(source.rotation_euler));
                    }

                    BoxCollider box = node.AddComponent<BoxCollider>();
                    box.size = ToVector(source.size);
                    box.isTrigger = source.is_trigger;
                }

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                if (prefab == null)
                {
                    throw new IOException("Unable to save " + prefabPath);
                }
                AssetDatabase.SetLabels(prefab, new[] { GeneratedLabel });
                return model.Meta.colliders.Length;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static T LoadOwnedAsset<T>(string assetPath) where T : UnityEngine.Object
        {
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (asset == null && !File.Exists(AssetPathToFullPath(assetPath)))
            {
                return null;
            }
            if (!(asset is T typed) || Array.IndexOf(AssetDatabase.GetLabels(asset), GeneratedLabel) < 0)
            {
                throw new IOException("Refusing to overwrite an asset not generated by this tool: " + assetPath);
            }
            return typed;
        }

        private static Vector3 ToVector(float[] values)
        {
            return new Vector3(values[0], values[1], values[2]);
        }

        private static bool TryParseFloat(string s, out float value)
        {
            string[] parts = s.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            value = 0f;
            return parts.Length > 0 &&
                float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryParseColor3(string s, out Color color)
        {
            color = Color.white;
            string[] parts = s.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
            {
                return false;
            }

            if (float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float r) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float g) &&
                float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float b))
            {
                color = new Color(r, g, b, 1f);
                return true;
            }

            return false;
        }

        private static void EnsureAssetFolderExists(string assetFolderPath)
        {
            string normalized = assetFolderPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
            {
                return;
            }

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static string AssetPathToFullPath(string assetPath)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.GetFullPath(Path.Combine(projectRoot, assetPath));
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }

            return name;
        }
    }
}
#endif
