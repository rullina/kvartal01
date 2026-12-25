using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Core.State
{
    /// <summary>Volume sink (Unity AudioMixer), equivalent to Godot AudioServer buses.</summary>
    public interface IAudioMixer
    {
        void SetBus(string bus, bool mute, double db);
    }

    /// <summary>
    /// Engine-independent port of scripts/core/settings.gd for view settings, volume, physical key bindings
    /// (including Russian layouts) and settings.cfg I/O. Godot Settings autoload.
    /// </summary>
    public sealed class Settings : ISettingsService
    {
        public const string DefaultFile = "settings.cfg";

        /// <summary>Keep original key codes as action IDs for script and test compatibility.</summary>
        public static readonly IReadOnlyList<KeyValuePair<int, string>> Actions = new[]
        {
            P(K.W, "Вперёд"), P(K.S, "Назад"), P(K.A, "Влево"), P(K.D, "Вправо"),
            P(K.Shift, "Бег"), P(K.Space, "Прыжок"), P(K.Ctrl, "Присесть"), P(K.C, "Присесть / камера машины"),
            P(K.Z, "Лечь"), P(K.E, "Действие"), P(K.R, "Перезарядка"),
            P(K.N1, "Слот 1"), P(K.N2, "Слот 2"), P(K.N3, "Слот 3"), P(K.N4, "Слот 4"), P(K.N5, "Слот 5"),
            P(K.B, "С контрольной точки"), P(K.Q, "Замедление"),
        };

        public static readonly int[] Reserved =
        {
            K.Escape, K.Enter, K.KpEnter, K.Tab, K.Meta, K.Alt,
            K.Up, K.Down, K.Left, K.Right, K.T, K.Y, K.U, K.H, K.G,
        };

        public static readonly IReadOnlyList<KeyValuePair<string, string>> Channels = new[]
        {
            new KeyValuePair<string, string>("Master", "Общая громкость"), new KeyValuePair<string, string>("Voice", "Голоса"),
            new KeyValuePair<string, string>("Music", "Музыка"), new KeyValuePair<string, string>("Effects", "Эффекты"),
            new KeyValuePair<string, string>("Guns", "Выстрелы"), new KeyValuePair<string, string>("Ambience", "Окружение"),
            new KeyValuePair<string, string>("UI", "Интерфейс"),
        };

        static KeyValuePair<int, string> P(int k, string name) => new KeyValuePair<int, string>(k, name);

        public string ConfigPath = DefaultFile;
        public int Fov { get; set; } = 94;
        public double Sensitivity { get; set; } = 1.0;
        public bool InvertY { get; set; }
        public bool Subtitles { get; set; } = true;       // Subtitles default to on by owner requirement.
        public bool Bob { get; set; } = true;
        public bool Shake { get; set; } = true;
        public bool Marker { get; set; } = true;
        public int Quality { get; set; } = -1;
        public int AutoLevel { get; set; } = 3;
        public readonly Dictionary<string, double> Volumes = new Dictionary<string, double>();
        public readonly Dictionary<int, int> Keys = new Dictionary<int, int>();   // action → physical key

        readonly Dictionary<int, int> _codes = new Dictionary<int, int>();         // key → action
        readonly IAudioMixer _mixer;
        readonly Func<int, bool> _hasName;

        public event Action Changed;

        /// <summary>Check the physical key (Unity Input System). Until assigned, Held always returns false.</summary>
        public Func<int, bool> IsKeyDown;

        /// <summary>ISettingsService channel volume percentage. Unknown channels return 100.</summary>
        public double Volume(string channel) => Volumes.TryGetValue(channel, out double v) ? v : 100.0;

        /// <summary>ISettingsService action key state (settings.gd held).</summary>
        public bool Held(int action) => IsKeyDown != null && IsKeyDown(Keys.TryGetValue(action, out int k) ? k : action);

        /// <param name="hasName">Check for a key name (Godot OS.get_keycode_string). Defaults to K.Name.</param>
        public Settings(IAudioMixer mixer = null, Func<int, bool> hasName = null)
        {
            _mixer = mixer;
            _hasName = hasName ?? (k => K.Name(k).Length > 0);
            ResetKeys();
        }

        static bool IsAction(int key)
        {
            foreach (var a in Actions) if (a.Key == key) return true;
            return false;
        }

        // ---------- Load and save ----------

        /// <summary>Read the file and use defaults for missing or corrupt values.
        /// Use legacyQuality from old quality.cfg (section q, level and auto) only if quality settings are absent.</summary>
        public void Load(ConfigFile cfg, ConfigFile legacyQuality = null)
        {
            if (cfg == null) cfg = new ConfigFile();
            Fov = (int)Math.Round(Number(cfg, "view", "fov", 94, 70, 110), MidpointRounding.AwayFromZero);
            Sensitivity = Number(cfg, "view", "sensitivity", 1.0, 0.1, 4.0);
            InvertY = Flag(cfg, "invert_y", false);
            Subtitles = Flag(cfg, "subtitles", true);
            Bob = Flag(cfg, "bob", true);
            Shake = Flag(cfg, "shake", true);
            Marker = Flag(cfg, "marker", true);
            if (!cfg.HasSectionKey("view", "quality") && legacyQuality != null)
            {
                AutoLevel = (int)Number(legacyQuality, "q", "level", 3, 0, 3);
                bool auto = !(legacyQuality.GetValue("q", "auto", true) is bool b) || b;
                Quality = auto ? -1 : AutoLevel;
            }
            else
            {
                Quality = (int)Number(cfg, "view", "quality", -1, -1, 3);
                AutoLevel = (int)Number(cfg, "view", "auto_level", 3, 0, 3);
            }
            foreach (var ch in Channels) SetVolume(ch.Key, Number(cfg, "audio", ch.Key, 100, 0, 100));
            ResetKeys();
            var loaded = new HashSet<int>();
            foreach (var action in Actions)
            {
                object value = cfg.GetValue("keys", action.Key.ToString(), (long)action.Key);
                if (!(value is long l) || l > int.MaxValue || l < int.MinValue || !Allowed((int)l) || loaded.Contains((int)l))
                {
                    ResetKeys();
                    break;
                }
                loaded.Add((int)l);
                Keys[action.Key] = (int)l;
            }
            RebuildCodes();
            Changed?.Invoke();
        }

        public void Load(string path = null)
        {
            Load(ConfigFile.Load(path ?? ConfigPath));
        }

        static double Number(ConfigFile cfg, string section, string key, double fallback, double low, double high)
        {
            object v = cfg.GetValue(section, key, fallback);
            double d;
            if (v is long l) d = l;
            else if (v is double dd) d = dd;
            else return fallback;
            if (!double.IsFinite(d)) return fallback;
            return Math.Max(low, Math.Min(high, d));
        }

        static bool Flag(ConfigFile cfg, string key, bool fallback)
        {
            object v = cfg.GetValue("view", key, fallback);
            return v is bool b ? b : fallback;
        }

        public ConfigFile ToConfig()
        {
            var cfg = new ConfigFile();
            cfg.SetValue("view", "fov", (long)Fov);
            cfg.SetValue("view", "sensitivity", Sensitivity);
            cfg.SetValue("view", "invert_y", InvertY);
            cfg.SetValue("view", "subtitles", Subtitles);
            cfg.SetValue("view", "bob", Bob);
            cfg.SetValue("view", "shake", Shake);
            cfg.SetValue("view", "marker", Marker);
            cfg.SetValue("view", "quality", (long)Quality);
            cfg.SetValue("view", "auto_level", (long)AutoLevel);
            foreach (var kv in Volumes) cfg.SetValue("audio", kv.Key, kv.Value);
            foreach (var kv in Keys) cfg.SetValue("keys", kv.Key.ToString(), (long)kv.Value);
            return cfg;
        }

        /// <summary>True on successful write.</summary>
        public bool Save(string path = null)
        {
            bool ok = ToConfig().Save(path ?? ConfigPath);
            Changed?.Invoke();
            return ok;
        }

        public void RaiseChanged() => Changed?.Invoke();

        // ---------- Volume ----------

        public static double LinearToDb(double linear) => 20.0 * Math.Log10(linear);

        public void SetVolume(string channel, double value)
        {
            double v = Math.Max(0.0, Math.Min(100.0, value));
            Volumes[channel] = v;
            if (_mixer == null) return;
            // Mix controls concussion and speech ducking. Leave its bus untouched.
            string[] buses = channel == "Effects" ? new[] { "Near", "World", "Distant" } : new[] { channel };
            foreach (string bus in buses)
            {
                double baseDb = bus == "Ambience" ? -1.0 : 0.0;
                _mixer.SetBus(bus, v <= 0, baseDb + LinearToDb(Math.Max(0.0001, v / 100.0)));
            }
        }

        // ---------- Keys ----------

        public void ResetKeys()
        {
            Keys.Clear();
            foreach (var a in Actions) Keys[a.Key] = a.Key;
            RebuildCodes();
        }

        void RebuildCodes()
        {
            _codes.Clear();
            foreach (var kv in Keys) _codes[kv.Value] = kv.Key;
        }

        public bool Allowed(int key)
        {
            if (key <= 0 || key >= K.Unknown) return false;
            if (Array.IndexOf(Reserved, key) >= 0) return false;
            if (key >= K.F1 && key <= K.F35) return false;
            return _hasName(key);
        }

        /// <summary>Bind a key. Swap occupied bindings so no action loses its key.</summary>
        public bool BindKey(int action, int key)
        {
            if (!Keys.ContainsKey(action) || !Allowed(key)) return false;
            if (_codes.TryGetValue(key, out int other)) Keys[other] = Keys[action];
            Keys[action] = key;
            RebuildCodes();
            return true;
        }

        /// <summary>Original action code for a physical key. A key freed by rebinding returns 0.</summary>
        public int Code(int physicalKey, int keycode = 0)
        {
            int key = physicalKey != 0 ? physicalKey : keycode;
            if (_codes.TryGetValue(key, out int action)) return action;
            return IsAction(key) ? 0 : key;
        }

        public string KeyName(int action)
        {
            int key = Keys.TryGetValue(action, out int k) ? k : action;
            return key == K.Space ? "Пробел" : K.Name(key);
        }

        // ---------- View and mouse ----------

        public (double X, double Y) MouseFactor() => (Sensitivity, InvertY ? -Sensitivity : Sensitivity);

        /// <summary>Vertical FOV for horizontal Fov. At 16:9, 94° gives ≈ 62° (KEEP_HEIGHT).</summary>
        public double VerticalFov(double aspect, double original = 62.0)
        {
            double scale = Math.Tan(Deg2Rad(original * 0.5)) / Math.Tan(Deg2Rad(31.0));
            return Rad2Deg(2.0 * Math.Atan(Math.Tan(Deg2Rad(Fov * 0.5)) * scale / Math.Max(aspect, 0.01)));
        }

        static double Deg2Rad(double d) => d * Math.PI / 180.0;
        static double Rad2Deg(double r) => r * 180.0 / Math.PI;

        /// <summary>Calculated UI size for Canvas Items + Expand as (width, height), or null for an empty window.</summary>
        public static (int Width, int Height)? DesignSize(int windowWidth, int windowHeight)
        {
            if (windowWidth <= 0 || windowHeight <= 0) return null;
            double scale = Math.Max(0.76, Math.Min(1.0, Math.Min(windowWidth / 1440.0, windowHeight / 810.0)));
            return ((int)Math.Round(1600 * scale, MidpointRounding.AwayFromZero),
                    Math.Max(800, (int)Math.Round(900 * scale, MidpointRounding.AwayFromZero)));
        }
    }
}
