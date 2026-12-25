// Dependency-free C# JSON parser for world.json in .NET tests and the Unity editor.
// JsonUtility cannot read arbitrary dictionaries. Tree values include Dictionary<string,object>,
// List<object>, double, string, bool and null. Also accepts Godot's non-JSON numbers `inf`/`nan`.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Kvartal.World
{
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            var p = new Parser(text);
            p.SkipWs();
            object v = p.Value();
            p.SkipWs();
            if (!p.End) throw p.Fail("trailing characters after value");
            return v;
        }

        /// <summary>Compact output for meta and instParams preserves dictionary key order and uses invariant number formatting.</summary>
        public static string Write(object v)
        {
            var sb = new StringBuilder();
            WriteValue(sb, v);
            return sb.ToString();
        }

        static void WriteValue(StringBuilder sb, object v)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is bool b) { sb.Append(b ? "true" : "false"); return; }
            if (v is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d)) sb.Append("null");
                else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (v is string s) { WriteString(sb, s); return; }
            if (v is List<object> list)
            {
                sb.Append('[');
                for (int i = 0; i < list.Count; i++) { if (i > 0) sb.Append(','); WriteValue(sb, list[i]); }
                sb.Append(']');
                return;
            }
            if (v is Dictionary<string, object> map)
            {
                sb.Append('{');
                bool first = true;
                foreach (var kv in map)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteString(sb, kv.Key);
                    sb.Append(':');
                    WriteValue(sb, kv.Value);
                }
                sb.Append('}');
                return;
            }
            WriteString(sb, Convert.ToString(v, CultureInfo.InvariantCulture));
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        sealed class Parser
        {
            readonly string s;
            int i;
            public Parser(string text) { s = text; i = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0; }
            public bool End { get { return i >= s.Length; } }

            public Exception Fail(string msg)
            {
                return new FormatException("JSON: " + msg + " (position " + i + ")");
            }

            public void SkipWs()
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t')) i++;
            }

            public object Value()
            {
                if (End) throw Fail("unexpected end");
                char c = s[i];
                if (c == '{') return Obj();
                if (c == '[') return Arr();
                if (c == '"') return Str();
                if (Match("true")) return true;
                if (Match("false")) return false;
                if (Match("null")) return null;
                return Num();
            }

            bool Match(string word)
            {
                if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
                i += word.Length;
                return true;
            }

            Dictionary<string, object> Obj()
            {
                var d = new Dictionary<string, object>();
                i++;
                SkipWs();
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    SkipWs();
                    if (End || s[i] != '"') throw Fail("expected a key");
                    string k = Str();
                    SkipWs();
                    if (End || s[i] != ':') throw Fail("expected ':'");
                    i++;
                    SkipWs();
                    d[k] = Value();
                    SkipWs();
                    if (End) throw Fail("unclosed object");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return d; }
                    throw Fail("expected ',' or '}'");
                }
            }

            List<object> Arr()
            {
                var l = new List<object>();
                i++;
                SkipWs();
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    SkipWs();
                    l.Add(Value());
                    SkipWs();
                    if (End) throw Fail("unclosed array");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return l; }
                    throw Fail("expected ',' or ']'");
                }
            }

            string Str()
            {
                i++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (End) throw Fail("unterminated string");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw Fail("incomplete escape sequence");
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length) throw Fail("incomplete \\u escape");
                            sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw Fail("unknown escape sequence");
                    }
                }
            }

            object Num()
            {
                if (Match("-inf") || Match("-Infinity")) return double.NegativeInfinity;
                if (Match("inf") || Match("Infinity")) return double.PositiveInfinity;
                if (Match("nan") || Match("NaN")) return double.NaN;
                int st = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                if (i == st) throw Fail("unexpected character '" + s[i] + "'");
                double v;
                if (!double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    throw Fail("invalid number");
                return v;
            }
        }
    }

    /// <summary>Safe MiniJson lookups return defaults for missing keys or type mismatches.</summary>
    public static class J
    {
        public static Dictionary<string, object> Obj(object o) { return o as Dictionary<string, object>; }
        public static List<object> Arr(object o) { return o as List<object>; }

        public static object Get(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) ? v : null;
        }

        public static string Str(Dictionary<string, object> d, string key, string def = "")
        {
            var v = Get(d, key) as string;
            return v ?? def;
        }

        public static double Num(Dictionary<string, object> d, string key, double def = 0)
        {
            object v = Get(d, key);
            if (v is double) return (double)v;
            if (v is bool) return (bool)v ? 1 : 0;
            return def;
        }

        public static int Int(Dictionary<string, object> d, string key, int def = 0)
        {
            return (int)Math.Round(Num(d, key, def));
        }

        public static long Long(Dictionary<string, object> d, string key, long def = 0)
        {
            return (long)Math.Round(Num(d, key, def));
        }

        public static bool Bool(Dictionary<string, object> d, string key, bool def = false)
        {
            object v = Get(d, key);
            if (v is bool) return (bool)v;
            if (v is double) return (double)v != 0;
            return def;
        }

        public static double[] Doubles(object o)
        {
            var l = o as List<object>;
            if (l == null) return new double[0];
            var r = new double[l.Count];
            for (int i = 0; i < r.Length; i++) r[i] = l[i] is double ? (double)l[i] : 0;
            return r;
        }

        public static float[] Floats(Dictionary<string, object> d, string key, int len, float fill = 0)
        {
            var a = Doubles(Get(d, key));
            var r = new float[len];
            for (int i = 0; i < len; i++) r[i] = i < a.Length ? (float)a[i] : fill;
            return r;
        }

        public static int[] Ints(object o)
        {
            var a = Doubles(o);
            var r = new int[a.Length];
            for (int i = 0; i < r.Length; i++) r[i] = (int)Math.Round(a[i]);
            return r;
        }

        public static string[] Strings(object o)
        {
            var l = o as List<object>;
            if (l == null) return new string[0];
            var r = new string[l.Count];
            for (int i = 0; i < r.Length; i++) r[i] = l[i] as string ?? "";
            return r;
        }
    }
}
