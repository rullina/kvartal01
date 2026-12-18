using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kvartal.DemoAudio.Editor
{
    static class ImportLocalCourtyardClips
    {
        const string Menu = "Kvartal/Звук 05-E/Подключить локальные WAV";
        const string Local = "Assets/Kvartal05ELocal";
        const string ClipsDir = Local + "/Clips";
        const string ProfilePath = DemoAudioProfile.LocalEditorPath;

        // Paths are deliberately literal: no browsing, download, LFS fetch or broad project scan.
        static readonly string[] Sources =
        {
            "audio/cars/idle.wav", "audio/cars/asphalt.wav", "audio/cars/gravel.wav",
            "audio/cars/pads.wav", "audio/sfx/step_grass0.wav", "audio/sfx/step_gravel0.wav"
        };

        [MenuItem(Menu, true)]
        static bool CanImport() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        static void Import()
        {
            try
            {
                var profile = Install();
                Selection.activeObject = profile;
                EditorGUIUtility.PingObject(profile);
                Debug.Log("05-E: локальный профиль готов для следующего Play в Unity Editor. "
                    + "Незаполненные фон и шаг по асфальту остаются процедурными. Обычная сборка использует штатный профиль.", profile);
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("Звук 05-E не обновлён", e.Message +
                    "\n\nОбщий профиль не изменён. Папка Assets/Kvartal05ELocal остаётся локальной.", "ОК");
            }
        }

        static DemoAudioProfile Install()
        {
            string project = Path.GetDirectoryName(Application.dataPath);
            string repo = Path.GetFullPath(Path.Combine(project, "..", ".."));
            string Absolute(string assetPath) => Path.Combine(project, assetPath);
            string fullProfile = Absolute(ProfilePath);

            // Refuse redirected destinations, including pre-existing folder/asset symbolic links.
            string[] ownedDirs = { Local, ClipsDir };
            foreach (string path in ownedDirs) RequireNotLink(Absolute(path));
            RequireNotLink(fullProfile); RequireNotLink(fullProfile + ".meta");
            if (File.Exists(fullProfile) || File.Exists(fullProfile + ".meta"))
            {
                var existing = AssetDatabase.LoadAssetAtPath<DemoAudioProfile>(ProfilePath);
                if (existing) return existing; // Safe no-op: never overwrite an edited local profile.
                throw new IOException("Локальный профиль существует, но не импортируется. Проверьте " + ProfilePath);
            }

            if (!Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey))
                throw new InvalidOperationException("Не найден штатный CourtyardPreview.");

            var inputs = new string[Sources.Length];
            var targets = new string[Sources.Length];
            for (int i = 0; i < Sources.Length; ++i)
            {
                string src = inputs[i] = Path.Combine(repo, Sources[i]);
                string dst = targets[i] = ClipsDir + "/" + Path.GetFileName(src);
                if (!File.Exists(src)) throw new FileNotFoundException("Нет локального файла: " + Sources[i]);
                RequireNotLink(src);
                try { using (var wav = File.OpenRead(src)) LocalWave.RequireMonoPcm16(wav); }
                catch (InvalidDataException ex) { throw new InvalidDataException(Sources[i] + ": " + ex.Message, ex); }
                RequireNotLink(Absolute(dst)); RequireNotLink(Absolute(dst) + ".meta");
                if (File.Exists(Absolute(dst)) && !SameBytes(src, Absolute(dst)))
                    throw new IOException("Копия изменена; не перезаписываю " + dst);
            }

            // All sources have passed preflight. Partial validated copies can be reused on retry.
            foreach (string dir in ownedDirs) Directory.CreateDirectory(Absolute(dir));
            for (int i = 0; i < Sources.Length; ++i)
                if (!File.Exists(Absolute(targets[i]))) File.Copy(inputs[i], Absolute(targets[i]), false);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var clips = new AudioClip[Sources.Length];
            for (int i = 0; i < Sources.Length; ++i)
            {
                string dst = targets[i];
                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(dst);
                if (!clips[i] || clips[i].samples <= 0 || clips[i].channels != 1)
                    throw new InvalidDataException("Unity не импортировал моно клип: " + dst);
            }

            // Publish the local profile only after every clip is available, preserving mixer refs and defaults.
            var preview = Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey);
            if (!preview) throw new InvalidOperationException("Штатный CourtyardPreview стал недоступен при импорте.");
            var profile = UnityEngine.Object.Instantiate(preview);
            profile.name = "CourtyardLocal";
            profile.engine = clips[0]; profile.pavedRoad = clips[1]; profile.looseRoad = clips[2];
            profile.brake = clips[3]; profile.grassStep = clips[4]; profile.gravelStep = clips[5];
            if (File.Exists(fullProfile) || File.Exists(fullProfile + ".meta"))
                throw new IOException("Локальный профиль появился во время импорта. Не перезаписываю " + ProfilePath);
            AssetDatabase.CreateAsset(profile, ProfilePath);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        static void RequireNotLink(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Импорт через перенаправленный путь не разрешён: " + path);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }

        static bool SameBytes(string a, string b)
        {
            var first = new FileInfo(a);
            if (first.Length != new FileInfo(b).Length) return false;
            using (var x = File.OpenRead(a))
            using (var y = File.OpenRead(b))
            {
                var left = new byte[8192]; var right = new byte[left.Length];
                while (true)
                {
                    int n = x.Read(left, 0, left.Length), m = y.Read(right, 0, right.Length);
                    if (n != m) return false;
                    if (n == 0) return true;
                    for (int j = 0; j < n; ++j) if (left[j] != right[j]) return false;
                }
            }
        }
    }
}
