using System.Collections.Generic;
using System.IO;
using Kvartal.Core.State;
using Xunit;

namespace Kvartal.Core.State.Tests
{
    /// <summary>Аналог tests/preferences.gd и проверки формата settings.cfg.</summary>
    public class SettingsTests
    {
        sealed class Mixer : IAudioMixer
        {
            public Dictionary<string, (bool Mute, double Db)> Buses = new Dictionary<string, (bool, double)>();
            public void SetBus(string bus, bool mute, double db) { Buses[bus] = (mute, db); }
        }

        static string Temp() => Path.Combine(Path.GetTempPath(), "kv-settings-" + Path.GetRandomFileName() + ".cfg");

        [Fact]
        public void Preferences_roundtrip_like_godot_test()
        {
            string file = Temp();
            var s = new Settings();
            s.Fov = 107; s.Sensitivity = 1.35; s.InvertY = true; s.Subtitles = false; s.Quality = 1;
            s.SetVolume("Voice", 35);
            Assert.True(s.BindKey(K.E, K.F));                 // «Действие» на F
            Assert.True(s.BindKey(K.W, K.S));                 // W и S меняются местами
            Assert.False(s.BindKey(K.D, K.Escape));           // Esc зарезервирован
            Assert.True(s.Save(file));

            s.ResetKeys(); s.Fov = 94;
            s.Load(file);
            Assert.Equal(K.F, s.Keys[K.E]);
            Assert.Equal(K.W, s.Keys[K.S]);
            Assert.Equal(0, s.Code(K.E));                     // старая привязка освобождена
            Assert.Equal(K.E, s.Code(K.F));                   // новая доставляется
            var m = s.MouseFactor();
            Assert.True(s.InvertY && m.X == 1.35 && m.Y == -1.35);
            Assert.True(s.Quality == 1 && !s.Subtitles && s.Volumes["Voice"] == 35);
            Assert.Equal(107, s.Fov);
            File.Delete(file);
        }

        [Fact]
        public void Vertical_fov_gives_same_horizontal_fov_at_any_aspect()
        {
            var s = new Settings { Fov = 107 };
            foreach (double ratio in new[] { 4.0 / 3.0, 16.0 / 9.0, 21.0 / 9.0 })
            {
                double v = s.VerticalFov(ratio) * System.Math.PI / 180.0;
                double horizontal = 2.0 * System.Math.Atan(System.Math.Tan(v / 2.0) * ratio) * 180.0 / System.Math.PI;
                Assert.Equal(107.0, horizontal, 6);
            }
            Assert.Equal(62.0, new Settings { Fov = 94 }.VerticalFov(16.0 / 9.0), 0);   // ≈ 62° (в Godot тоже приблизительно)
        }

        [Fact]
        public void Invalid_values_fall_back_or_clamp()
        {
            string file = Temp();
            var cfg = new ConfigFile();
            cfg.SetValue("view", "fov", 500L);
            cfg.SetValue("view", "sensitivity", "bad");
            cfg.SetValue("keys", K.E.ToString(), (long)K.Escape);
            Assert.True(cfg.Save(file));
            var s = new Settings();
            s.Load(file);
            Assert.True(s.Fov == 110 && s.Sensitivity == 1.0 && s.Keys[K.E] == K.E);
            File.Delete(file);
        }

        [Fact]
        public void Missing_or_unreadable_file_gives_defaults()
        {
            var s = new Settings();
            s.Fov = 80; s.Subtitles = false;
            s.Load(Path.Combine(Path.GetTempPath(), "kv-no-such.cfg"));
            Assert.True(s.Fov == 94 && s.Subtitles && s.Quality == -1 && s.Volumes["Master"] == 100);
        }

        [Fact]
        public void Duplicate_or_unnamed_keys_reset_all_bindings()
        {
            var cfg = new ConfigFile();
            cfg.SetValue("keys", K.W.ToString(), (long)K.S);
            cfg.SetValue("keys", K.S.ToString(), (long)K.S);   // повтор
            var s = new Settings();
            s.BindKey(K.R, K.X);
            s.Load(cfg);
            Assert.All(Settings.Actions, a => Assert.Equal(a.Key, s.Keys[a.Key]));
        }

        [Fact]
        public void Reads_godot_style_cfg_text()
        {
            const string text = "[view]\n\nfov=100\nsensitivity=2.5\ninvert_y=true\nsubtitles=false\nquality=2\nauto_level=1\n\n[audio]\n\nMusic=40.0\nMaster=0\n\n[keys]\n\n69=70\n";
            var s = new Settings();
            s.Load(ConfigFile.Parse(text));
            Assert.Equal(100, s.Fov);
            Assert.Equal(2.5, s.Sensitivity);
            Assert.True(s.InvertY); Assert.False(s.Subtitles);
            Assert.Equal(2, s.Quality); Assert.Equal(1, s.AutoLevel);
            Assert.Equal(40.0, s.Volumes["Music"]); Assert.Equal(0.0, s.Volumes["Master"]);
            Assert.Equal(K.F, s.Keys[K.E]); Assert.Equal(K.W, s.Keys[K.W]);
        }

        [Fact]
        public void Written_cfg_uses_godot_syntax()
        {
            var s = new Settings { Fov = 100, Sensitivity = 1.0 };
            string text = s.ToConfig().Serialize();
            Assert.Contains("[view]", text);
            Assert.Contains("fov=100\n", text);
            Assert.Contains("sensitivity=1.0\n", text);
            Assert.Contains("invert_y=false\n", text);
            Assert.Contains("[keys]", text);
        }

        [Fact]
        public void Legacy_quality_file_is_migrated_once()
        {
            var old = new ConfigFile();
            old.SetValue("q", "level", 1L);
            old.SetValue("q", "auto", false);
            var s = new Settings();
            s.Load(new ConfigFile(), old);
            Assert.Equal(1, s.AutoLevel); Assert.Equal(1, s.Quality);

            old.SetValue("q", "auto", true);
            s.Load(new ConfigFile(), old);
            Assert.Equal(-1, s.Quality);

            var cfg = new ConfigFile();
            cfg.SetValue("view", "quality", 2L);
            s.Load(cfg, old);                                  // в новых настройках качество есть: старый файл игнорируется
            Assert.Equal(2, s.Quality);
        }

        [Fact]
        public void Bind_swaps_taken_key_and_rejects_reserved()
        {
            var s = new Settings();
            Assert.True(s.BindKey(K.N5, K.X));
            Assert.Equal(0, s.Code(K.N5));
            Assert.Equal(K.N5, s.Code(K.X));
            Assert.True(s.BindKey(K.N4, K.X));                  // X занят слотом 5: меняются местами
            Assert.Equal(K.N4, s.Code(K.X));
            Assert.Equal(K.X, s.Keys[K.N4]);
            Assert.Equal(K.N4, s.Keys[K.N5]);
            foreach (int bad in new[] { K.Escape, K.Enter, K.Tab, K.F1, K.F35, K.T, K.Up, 0, -1, K.Unknown })
                Assert.False(s.BindKey(K.R, bad));
            Assert.False(s.BindKey(9999, K.X));
            Assert.Equal(K.F, s.Code(K.F));                     // неназначенная клавиша передаётся как есть
        }

        [Fact]
        public void Key_names_and_custom_name_predicate()
        {
            var s = new Settings();
            Assert.Equal("Пробел", s.KeyName(K.Space));
            Assert.Equal("W", s.KeyName(K.W));
            var strict = new Settings(null, k => k == 'X');
            Assert.True(strict.BindKey(K.R, K.X));
            Assert.False(strict.BindKey(K.R, K.F));
        }

        [Fact]
        public void Volumes_clamp_and_drive_mixer_buses()
        {
            var mixer = new Mixer();
            var s = new Settings(mixer);
            s.SetVolume("Voice", 150);
            Assert.Equal(100.0, s.Volumes["Voice"]);
            Assert.Equal(0.0, mixer.Buses["Voice"].Db, 6);
            s.SetVolume("Voice", 50);
            Assert.Equal(-6.0206, mixer.Buses["Voice"].Db, 3);
            s.SetVolume("Effects", 0);
            Assert.True(mixer.Buses["Near"].Mute && mixer.Buses["World"].Mute && mixer.Buses["Distant"].Mute);
            Assert.Equal(-80.0, mixer.Buses["Near"].Db, 3);
            Assert.False(mixer.Buses.ContainsKey("Mix"));       // Mix не трогаем
            s.SetVolume("Ambience", 100);
            Assert.Equal(-1.0, mixer.Buses["Ambience"].Db, 6);
        }

        [Fact]
        public void Design_size_scales_ui_for_small_windows()
        {
            Assert.Equal((1600, 900), Settings.DesignSize(1920, 1080).Value);
            var small = Settings.DesignSize(800, 450).Value;
            Assert.Equal((1216, 800), small);                   // 0,76: 1600*0.76; высота не ниже 800
            Assert.Null(Settings.DesignSize(0, 0));
        }

        [Fact]
        public void Subtitles_are_on_by_default()
        {
            Assert.True(new Settings().Subtitles);              // правило владельца: играть с субтитрами можно всегда
        }
    }
}
