// U-02: материалы Rocketbox из таблицы rocketbox.json (правила scripts/actors/actor.gd::_apply_materials).
// Не проверено в Unity. Пайплайн: URP/Lit по умолчанию (решение U-00 об URP/HDRP ещё не принято владельцем,
// для HDRP заменить имя шейдера и свойства на _BaseColorMap/_NormalMap/_Smoothness).
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kvartal.Assets.Editor
{
    public static class RocketboxMaterials
    {
        const string OutDir = "Assets/Kvartal/Assets/Characters/Materials";

        [MenuItem("Kvartal/Assets/Создать материалы Rocketbox")]
        public static void Build()
        {
            var table = RocketboxTools.LoadTable();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("[Rocketbox] нет шейдера URP/Lit"); return; }
            Directory.CreateDirectory(OutDir);
            int made = 0;
            foreach (var model in table.models)
            {
                foreach (var m in model.materials)
                {
                    var path = OutDir + "/" + m.name + ".mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
                    mat.SetTexture("_BaseMap", Load(m.albedo));
                    mat.SetFloat("_Smoothness", m.smoothness);
                    mat.SetFloat("_Metallic", 0f);
                    var normal = Load(m.normal);
                    if (normal != null)
                    {
                        mat.SetTexture("_BumpMap", normal);
                        mat.SetFloat("_BumpScale", m.normal_scale);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    if (m.cutout)
                    {
                        mat.SetFloat("_AlphaClip", 1f);
                        mat.SetFloat("_Cutoff", m.alpha_cutoff);
                        mat.SetFloat("_Cull", 0f); // двусторонний
                        mat.EnableKeyword("_ALPHATEST_ON");
                    }
                    EditorUtility.SetDirty(mat);
                    made++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Rocketbox] материалов: " + made);
        }

        // Пути в таблице считаются от корня репозитория (assets/characters/...): в Unity их надо привязать к тому месту,
        // куда U-00 положит ассеты. Меняется одной константой.
        public static string AssetRoot = "Assets/Kvartal/Assets/";

        static Texture2D Load(string repoPath)
        {
            if (string.IsNullOrEmpty(repoPath)) return null;
            var p = AssetRoot + repoPath.Substring("assets/".Length);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
    }
}
