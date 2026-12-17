using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Kvartal.Core.State
{
    static class FileUtil
    {
        /// <summary>Подмена файла (netstandard2.1 не имеет File.Move с перезаписью).</summary>
        public static void Replace(string tmp, string path)
        {
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }

    /// <summary>Значение, которое не удалось разобрать (в Godot это мог быть Vector3 и т. п.).</summary>
    public sealed class RawValue
    {
        public readonly string Text;
        public RawValue(string text) { Text = text; }
    }

    /// <summary>
    /// Подмножество формата ConfigFile из Godot (секции [name], строки key=value): bool, int (long),
    /// float (double), "строки". Старый settings.cfg читается как есть.
    /// </summary>
    public sealed class ConfigFile
    {
        readonly Dictionary<string, Dictionary<string, object>> _sections = new Dictionary<string, Dictionary<string, object>>();
        readonly List<string> _order = new List<string>();

        public void Clear() { _sections.Clear(); _order.Clear(); }

        public bool HasSectionKey(string section, string key) =>
            _sections.TryGetValue(section, out var s) && s.ContainsKey(key);

        public object GetValue(string section, string key, object fallback = null) =>
            _sections.TryGetValue(section, out var s) && s.TryGetValue(key, out var v) ? v : fallback;

        public void SetValue(string section, string key, object value)
        {
            if (!_sections.TryGetValue(section, out var s))
            {
                s = new Dictionary<string, object>();
                _sections[section] = s;
                _order.Add(section);
            }
            s[key] = value;
        }

        public IEnumerable<string> Keys(string section) =>
            _sections.TryGetValue(section, out var s) ? s.Keys : (IEnumerable<string>)Array.Empty<string>();

        public string Serialize()
        {
            var sb = new StringBuilder();
            foreach (string section in _order)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append('[').Append(section).Append("]\n\n");
                foreach (var kv in _sections[section])
                    sb.Append(kv.Key).Append('=').Append(Format(kv.Value)).Append('\n');
            }
            return sb.ToString();
        }

        public static ConfigFile Parse(string text)
        {
            var cfg = new ConfigFile();
            string section = "";
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    section = line.Substring(1, line.Length - 2);
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().Trim('"');
                cfg.SetValue(section, key, ParseValue(line.Substring(eq + 1).Trim()));
            }
            return cfg;
        }

        static object ParseValue(string v)
        {
            if (v == "true") return true;
            if (v == "false") return false;
            if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"')
                return v.Substring(1, v.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
            if (long.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long l)) return l;
            if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
            return new RawValue(v);
        }

        static string Format(object v)
        {
            switch (v)
            {
                case bool b: return b ? "true" : "false";
                case int i: return i.ToString(CultureInfo.InvariantCulture);
                case long l: return l.ToString(CultureInfo.InvariantCulture);
                case float f: return FormatDouble(f);
                case double d: return FormatDouble(d);
                case string s: return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
                case RawValue r: return r.Text;
                default: return "\"" + v + "\"";
            }
        }

        static string FormatDouble(double d)
        {
            if (!double.IsFinite(d)) return "0.0";
            string s = d.ToString("R", CultureInfo.InvariantCulture);
            return s.IndexOfAny(new[] { '.', 'E', 'e' }) < 0 ? s + ".0" : s;
        }

        public static ConfigFile Load(string path)
        {
            try { return Parse(File.ReadAllText(path, Encoding.UTF8)); }
            catch (Exception) { return null; }
        }

        /// <summary>true, если записано. Запись через временный файл.</summary>
        public bool Save(string path)
        {
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, Serialize(), new UTF8Encoding(false));
                FileUtil.Replace(tmp, path);
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
