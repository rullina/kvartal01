using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Kvartal.Contracts;

namespace Kvartal.Sound.Tests
{
    /// <summary>
    /// Контракт <see cref="ISfxService"/> (из Kvartal.Contracts) вместе с расширением банка клипов
    /// <see cref="ISfxClipBank"/> покрывает все реальные вызовы Sfx.* из игры на Godot (Data/sfx_usage.json).
    /// </summary>
    static class ContractTests
    {
        // Сигнал узла и «приватный» метод: обращения не к API звука.
        // _echo_tail вызывает вертолёт — он есть в ISfxService как EchoTail.
        static readonly Dictionary<string, string> Special = new Dictionary<string, string>
        {
            { "get_stream", "GetClip" },
            { "streams", "ClipNames" },
            { "_echo_tail", "EchoTail" },
        };
        static readonly HashSet<string> NotApi = new HashSet<string> { "child_entered_tree" };
        // Методы банка клипов, живущие в ISfxClipBank : ISfxService (не в базовом ISfxService).
        static readonly HashSet<string> BankOnly = new HashSet<string> { "GetClip", "ClipNames" };

        static string Pascal(string snake)
        {
            var sb = new StringBuilder();
            foreach (var part in snake.Split('_'))
                if (part.Length > 0) sb.Append(char.ToUpperInvariant(part[0])).Append(part.Substring(1));
            return sb.ToString();
        }

        static HashSet<string> MemberNames(Type type)
        {
            var set = new HashSet<string>();
            foreach (var m in type.GetMembers())
                set.Add(m.Name.StartsWith("get_") ? m.Name.Substring(4) : m.Name);
            foreach (var iface in type.GetInterfaces())
                foreach (var m in iface.GetMembers())
                    set.Add(m.Name.StartsWith("get_") ? m.Name.Substring(4) : m.Name);
            return set;
        }

        public static void Run(TestContext t)
        {
            var serviceMembers = MemberNames(typeof(ISfxService));
            var bankMembers = MemberNames(typeof(ISfxClipBank));

            t.Check(typeof(ISfxService).IsAssignableFrom(typeof(ISfxClipBank)), "ISfxClipBank наследует ISfxService");

            using (var doc = Data.Doc("data/sfx_usage.json"))
            {
                int checkedCount = 0;
                foreach (var m in doc.RootElement.GetProperty("methods").EnumerateArray())
                {
                    string gd = m.GetProperty("name").GetString();
                    if (NotApi.Contains(gd)) continue;
                    string cs = Special.ContainsKey(gd) ? Special[gd] : Pascal(gd);
                    if (BankOnly.Contains(cs))
                        t.Check(bankMembers.Contains(cs), "ISfxClipBank не содержит " + cs + " (Godot: Sfx." + gd + ")");
                    else
                        t.Check(serviceMembers.Contains(cs), "ISfxService не содержит " + cs + " (Godot: Sfx." + gd + ")");
                    checkedCount++;
                }
                t.Check(checkedCount >= 20, "проверено вызовов API: " + checkedCount);
            }
            // Явно перечисленные, но не найденные сканом: play_ui вызывается внутри sound.gd
            t.Check(serviceMembers.Contains("PlayUi"), "PlayUi в ISfxService");
            t.Check(serviceMembers.Contains("HasClip"), "HasClip в ISfxService");
            t.Check(serviceMembers.Contains("Calm"), "Calm в ISfxService");

            // Типы параметров и возвращаемых значений — из Kvartal.Contracts (без дублей V3/ISoundAnchor/ISoundHandle)
            t.Check(typeof(ISfxService).GetMethod("Play").ReturnType == typeof(ISoundHandle), "Play возвращает Contracts.ISoundHandle");
            t.Check(typeof(ISfxService).GetMethod("PlayAt").GetParameters()[1].ParameterType == typeof(Vec3), "PlayAt принимает Contracts.Vec3");
            t.Check(typeof(ISfxService).GetMethod("Attach").GetParameters()[1].ParameterType == typeof(IPositionSource), "Attach принимает Contracts.IPositionSource");
            t.Check(typeof(ISfxService).GetMethod("Attach").GetParameters()[3].ParameterType == typeof(Vec3), "Attach offset — Contracts.Vec3");
            t.Check(typeof(ISfxService).GetMethod("Vehicle").GetParameters()[0].ParameterType == typeof(IPositionSource), "Vehicle принимает Contracts.IPositionSource");
            t.Check(typeof(ISfxService).GetMethod("Heli").GetParameters()[0].ParameterType == typeof(IPositionSource), "Heli принимает Contracts.IPositionSource");

            // Значения по умолчанию совпадают с sound.gd
            Defaults(t, "Play", new object[] { "x", 0f, false }, 1, 2);
            var shot = typeof(ISfxService).GetMethod("Shot").GetParameters();
            t.Check((string)shot[1].DefaultValue == "rifle", "Shot kind по умолчанию rifle");
            var expl = typeof(ISfxService).GetMethod("Explosion").GetParameters();
            t.Check((float)expl[1].DefaultValue == 1f, "Explosion power 1");
            var imp = typeof(ISfxService).GetMethod("Impact").GetParameters();
            t.Check((string)imp[1].DefaultValue == SurfaceKinds.Stone, "Impact surface stone");
            var hurt = typeof(ISfxService).GetMethod("Hurt").GetParameters();
            t.Check((float)hurt[0].DefaultValue == 10f, "Hurt 10");
            var hit = typeof(ISfxService).GetMethod("HitConfirm").GetParameters();
            t.Check((string)hit[0].DefaultValue == "hit", "HitConfirm hit");
            var cp = typeof(ISfxService).GetMethod("CrowdPanic").GetParameters();
            t.Check((float)cp[1].DefaultValue == 12f && (float)cp[2].DefaultValue == 20f, "CrowdPanic 12 м, 20 с");
            var veh = typeof(ISfxService).GetMethod("Vehicle").GetParameters();
            t.Check((string)veh[1].DefaultValue == "car", "Vehicle car");
            var heli = typeof(ISfxService).GetMethod("Heli").GetParameters();
            t.Check((string)heli[1].DefaultValue == "police", "Heli police");

            // В Kvartal.Sound больше нет дублей V3, ISoundHandle, ISoundAnchor, ISfx
            var soundTypes = typeof(SfxRouting).Assembly.GetTypes()
                .Where(x => x.Namespace == "Kvartal.Sound")
                .Select(x => x.Name)
                .ToHashSet();
            t.Check(!soundTypes.Contains("V3"), "дубль Kvartal.Sound.V3 удалён");
            t.Check(!soundTypes.Contains("ISfx"), "дубль Kvartal.Sound.ISfx удалён");
            t.Check(!soundTypes.Contains("ISoundHandle"), "дубль Kvartal.Sound.ISoundHandle удалён");
            t.Check(!soundTypes.Contains("ISoundAnchor"), "дубль Kvartal.Sound.ISoundAnchor удалён");

            // Интеграция с Services.Sfx и правило владельца: NullSfx.Voice возвращает null (без синтеза)
            Services.Reset();
            t.Check(Services.Sfx == NullSfx.Instance, "Services.Sfx по умолчанию NullSfx");
            t.Check(Services.Sfx.Voice("intro_01") == null, "NullSfx.Voice возвращает null (без синтетического голоса)");
            t.Check(Services.Sfx.VoiceCount == 0, "NullSfx.VoiceCount == 0");

            // Ядро контракта не зависит от UnityEngine
            var refs = typeof(ISfxService).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            t.Check(!refs.Any(n => n.StartsWith("UnityEngine")), "контракт без UnityEngine");
        }

        static void Defaults(TestContext t, string method, object[] expected, params int[] indexes)
        {
            var ps = typeof(ISfxService).GetMethod(method).GetParameters();
            foreach (int i in indexes)
                t.Check(ps[i].HasDefaultValue && ps[i].DefaultValue.Equals(expected[i]), method + " параметр " + i + " по умолчанию " + expected[i]);
        }
    }
}
