// Подготовка пробы разрушения в КОПИИ проекта (U-23c). Вызывается из tools/unity-project/First-Run.ps1 -RayFire:
//   Unity -batchmode -nographics -quit -projectPath <копия> -executeMethod Kvartal.School.Fracture.SpikeEditor.FractureSpikeSetup.EnableRayFire
//   Unity -batchmode -nographics -quit -projectPath <копия> -executeMethod Kvartal.School.Fracture.SpikeEditor.FractureSpikeSetup.PrepareData
// В основном проекте ничего не меняет, если его не открывали этими командами: символ KVARTAL_RAYFIRE ставится только по вызову.
// Коды выхода: 0 всё выполнено, 2 пакета RayFire в проекте нет, 1 ошибка.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Kvartal.School.Fracture.SpikeEditor
{
    public static class FractureSpikeSetup
    {
        public const string Define = "KVARTAL_RAYFIRE";
        const string RayFireAsmdef = "RayFire/Scripts/RayFireAssembly.asmdef";
        static readonly string[] DataFiles = { "materials.json", "glass.json", "furniture.json" };

        public static bool RayFireImported()
        {
            return File.Exists(Path.Combine(Application.dataPath, RayFireAsmdef));
        }

        [MenuItem("Kvartal/Проба разрушения/Включить RayFire (символ KVARTAL_RAYFIRE)")]
        public static void EnableFromMenu() { Enable(false); }

        [MenuItem("Kvartal/Проба разрушения/Выключить RayFire (убрать символ)")]
        public static void DisableFromMenu() { SetDefine(false); }

        public static void EnableRayFire()
        {
            int code = 1;
            try { code = Enable(true); }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        static int Enable(bool batch)
        {
            if (!RayFireImported())
            {
                Debug.LogError("KVARTAL-SPIKE: пакета RayFire в проекте нет (нет Assets/" + RayFireAsmdef + "); символ не ставлю");
                return 2;
            }
            SetDefine(true);
            Debug.Log("KVARTAL-SPIKE: RayFire найден, символ " + Define + " поставлен для Standalone");
            return 0;
        }

        static void SetDefine(bool on)
        {
            NamedBuildTarget target = NamedBuildTarget.Standalone;
            string cur = PlayerSettings.GetScriptingDefineSymbols(target);
            var list = new System.Collections.Generic.List<string>(cur.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            bool has = list.Contains(Define);
            if (on && !has) list.Add(Define);
            if (!on && has) list.Remove(Define);
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list.ToArray()));
            AssetDatabase.SaveAssets();
        }

        /// <summary>Кладёт JSON данных разрушения в StreamingAssets/FractureData, чтобы плеер читал их без Assets.</summary>
        public static void PrepareData()
        {
            int code = 1;
            try
            {
                string src = Path.Combine(Application.dataPath, "Kvartal/School/Fracture/Data");
                string dst = Path.Combine(Application.dataPath, "StreamingAssets/FractureData");
                Directory.CreateDirectory(dst);
                foreach (string name in DataFiles) File.Copy(Path.Combine(src, name), Path.Combine(dst, name), true);
                AssetDatabase.Refresh();
                Debug.Log("KVARTAL-SPIKE: данные разрушения скопированы в " + dst);
                code = 0;
            }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }
    }
}
