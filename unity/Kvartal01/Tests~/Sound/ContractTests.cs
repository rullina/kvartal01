using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Kvartal.Sound.Tests
{
    /// <summary>Контракт ISfx покрывает все реальные вызовы Sfx.* из игры на Godot (Data/sfx_usage.json).</summary>
    static class ContractTests
    {
        // Сигнал узла и «приватный» метод: обращения не к API звука.
        // _echo_tail вызывает вертолёт — он есть в контракте как EchoTail.
        static readonly Dictionary<string, string> Special = new Dictionary<string, string>
        {
            { "get_stream", "GetClip" },
            { "streams", "ClipNames" },
            { "_echo_tail", "EchoTail" },
        };
        static readonly HashSet<string> NotApi = new HashSet<string> { "child_entered_tree" };

        static string Pascal(string snake)
        {
            var sb = new StringBuilder();
            foreach (var part in snake.Split('_'))
                if (part.Length > 0) sb.Append(char.ToUpperInvariant(part[0])).Append(part.Substring(1));
            return sb.ToString();
        }

        public static void Run(TestContext t)
        {
            var members = new HashSet<string>(typeof(ISfx).GetMembers().Select(m => m.Name.StartsWith("get_") ? m.Name.Substring(4) : m.Name));
            using (var doc = Data.Doc("data/sfx_usage.json"))
            {
                int checkedCount = 0;
                foreach (var m in doc.RootElement.GetProperty("methods").EnumerateArray())
                {
                    string gd = m.GetProperty("name").GetString();
                    if (NotApi.Contains(gd)) continue;
                    string cs = Special.ContainsKey(gd) ? Special[gd] : Pascal(gd);
                    t.Check(members.Contains(cs), "ISfx не содержит " + cs + " (Godot: Sfx." + gd + ")");
                    checkedCount++;
                }
                t.Check(checkedCount >= 20, "проверено вызовов API: " + checkedCount);
            }
            // Явно перечисленные, но не найденные сканом: play_ui и profile вызываются внутри sound.gd
            t.Check(members.Contains("PlayUi"), "PlayUi в контракте");

            // Значения по умолчанию совпадают с sound.gd
            Defaults(t, "Play", new object[] { "x", 0f, false }, 1, 2);
            var shot = typeof(ISfx).GetMethod("Shot").GetParameters();
            t.Check((string)shot[1].DefaultValue == "rifle", "Shot kind по умолчанию rifle");
            var expl = typeof(ISfx).GetMethod("Explosion").GetParameters();
            t.Check((float)expl[1].DefaultValue == 1f, "Explosion power 1");
            var imp = typeof(ISfx).GetMethod("Impact").GetParameters();
            t.Check((string)imp[1].DefaultValue == "stone", "Impact surface stone");
            var hurt = typeof(ISfx).GetMethod("Hurt").GetParameters();
            t.Check((float)hurt[0].DefaultValue == 10f, "Hurt 10");
            var hit = typeof(ISfx).GetMethod("HitConfirm").GetParameters();
            t.Check((string)hit[0].DefaultValue == "hit", "HitConfirm hit");
            var cp = typeof(ISfx).GetMethod("CrowdPanic").GetParameters();
            t.Check((float)cp[1].DefaultValue == 12f && (float)cp[2].DefaultValue == 20f, "CrowdPanic 12 м, 20 с");
            var veh = typeof(ISfx).GetMethod("Vehicle").GetParameters();
            t.Check((string)veh[1].DefaultValue == "car", "Vehicle car");
            var heli = typeof(ISfx).GetMethod("Heli").GetParameters();
            t.Check((string)heli[1].DefaultValue == "police", "Heli police");

            // Ядро контракта не зависит от UnityEngine
            var refs = typeof(ISfx).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            t.Check(!refs.Any(n => n.StartsWith("UnityEngine")), "контракт без UnityEngine");
        }

        static void Defaults(TestContext t, string method, object[] expected, params int[] indexes)
        {
            var ps = typeof(ISfx).GetMethod(method).GetParameters();
            foreach (int i in indexes)
                t.Check(ps[i].HasDefaultValue && ps[i].DefaultValue.Equals(expected[i]), method + " параметр " + i + " по умолчанию " + expected[i]);
        }
    }
}
