using System;
using System.Globalization;
using System.IO;

namespace Kvartal.Game.Injuries
{
    /// <summary>One scene, one profile. Loading applies the setting without touching disk or global preferences.</summary>
    public sealed class StainPreference
    {
        const string FileName = "courtyard-stains.txt";
        readonly string path;
        readonly Action<float> apply;
        readonly Action<string> warn;
        float level;

        public StainPreference(string profile, string defaultDirectory, Func<float> readLegacy,
            Action<float> apply, Action<string> warn)
        {
            this.apply = apply ?? throw new ArgumentNullException(nameof(apply));
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
            bool isolated = !string.IsNullOrEmpty(profile);
            try
            {
                path = Path.Combine(isolated ? profile : defaultDirectory, FileName);
                level = Load(isolated ? null : readLegacy);
            }
            catch (Exception error) when (StorageError(error))
            {
                warn("Could not load blood stain setting. " + error.Message);
                level = 0f;
            }
            apply(level);
        }

        float Load(Func<float> readLegacy)
        {
            string text;
            try { text = File.ReadAllText(path); }
            catch (Exception error) when (error is FileNotFoundException || error is DirectoryNotFoundException)
            {
                float previous = readLegacy?.Invoke() ?? 1f;
                return Valid(previous) ? previous : 0f;
            }
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
                Valid(value)) return value;
            warn("Invalid blood stain setting. Stains are off until changed.");
            return 0f;
        }

        static bool Valid(float value) => value >= 0f && value <= 1f;

        static bool StorageError(Exception error) => error is IOException || error is UnauthorizedAccessException ||
            error is ArgumentException || error is NotSupportedException || error is System.Security.SecurityException;

        // Only the pause menu calls this. Keep the session usable if the profile is read-only.
        public void Change(float value)
        {
            if (!Valid(value) || value == level) return;
            level = value;
            apply(value);
            if (path == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temp, value.ToString("R", CultureInfo.InvariantCulture));
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
            }
            catch (Exception error) when (StorageError(error))
            {
                warn("Blood stain setting changed for this session only. " + error.Message);
            }
        }
    }
}
