// Win64 console probe. Compile against the actual NativeBody partials, outside Assets.
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEngine;

namespace Kvartal.I13;

public sealed partial class NativeBody
{
    [DllImport(B)] static extern int nm_agent_task_running(IntPtr agent);
    [DllImport(B)] static extern int nm_agent_get_param(IntPtr agent, string message, string key, [Out] float[] data);

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static string XYZ(Vector3 p) => $"{p.x},{p.y},{p.z}";
    static float Distance(Vector3 p, Vector3 q) => MathF.Sqrt((p-q).sqrMagnitude);

    Vector3 Param(string message, string key, int count = 3)
    {
        var data = new float[3];
        int n = nm_agent_get_param(a, message, key, data);
        Console.WriteLine($"  {message}.{key} n={n} {string.Join(",", data.AsSpan(0, Math.Max(n, 0)).ToArray())}");
        Require(n == count, key);
        return new(data[0], data[2], data[1]);
    }

    void Contact(string test, int slot, float push)
    {
        var at = P[slot];
        if (test == "offset") at += new Vector3(.01f, .02f, -.03f);
        var dir = new Vector3(.36f, -.48f, .8f);
        var from = at - dir * (push == 30 || push == 11 ? .8f : 4f);
        Console.WriteLine($"{test} slot={slot} from={XYZ(from)} at={XYZ(at)} dir={XYZ(dir)} impulse_Ns={push}");
        string status;
        switch (test)
        {
            case "idle": case "miss":
                Console.WriteLine("  no command");
                break;
            case "mismatch":
                Require(!DuoOpenShot(15, from, at, dir, out status) && status.Contains("part=10"), status);
                Console.WriteLine("  " + status);
                Require(!DuoOpenPunch(15, from, at, dir, out status) && status.Contains("part=10"), status);
                Console.WriteLine("  " + status);
                break;
            case "hit":
                Hit(slot, dir * push);
                Console.WriteLine("  Hit passed Check (void)");
                break;
            case "impulse":
                int code = nm_agent_apply_impulse(a, slot, DuoAxes(at), DuoAxes(dir*push));
                Console.WriteLine($"  apply_impulse rc={code}");
                Require(code == 0, "apply_impulse");
                break;
            case "push":
                int rc = nm_agent_apply_push(a, DuoAxes(at), DuoAxes(dir*push));
                Console.WriteLine($"  push rc={rc}");
                Require(rc == 0, "push");
                break;
            case "offset": case "shot":
                Require(DuoOpenShot(slot, from, at, dir, out status), status);
                Console.WriteLine("  POWERFUL_WEAPON " + status);
                Require(nm_agent_task_running(a) == 1, "no shot task");
                Require(Param("shot","bodyPart",1).x == slot, "wrong part");
                Require(Distance(Param("shot","hitPoint"), at) < .0001f, "wrong hit point");
                Require(Distance(Param("shot","bulletVel"), dir*400) < .001f, "wrong velocity");
                Param("shot","maxSteps",1);
                Param("shot","bodyStiffness",1);
                break;
            case "punch":
                Require(DuoOpenPunch(slot, from, at, dir, out status), status);
                Console.WriteLine("  passive=0 " + status);
                var flinch = Param("upperBodyFlinch","pos");
                var look = Param("bodyBalance","headLookPos");
                Require(Distance(flinch, from) < .0001f || Distance(look, from) < .0001f, "no attacker target");
                break;
            default: throw new ArgumentException(test);
        }
    }

    static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string path = Path.Combine(AppContext.BaseDirectory, B + ".dll");
        string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        Console.WriteLine($"DLL sha256={hash} seed=1301 warmup=45 dt={Dt} Unity xyz, SDK xzy");
        Require(hash == "3e17d200afa3a0ea03639ec098af95b1a139d6de2e20cd2567ee06382498ee15", "wrong DLL");
        NativeLibrary.SetDllImportResolver(typeof(NativeBody).Assembly,
            (name, _, _) => name == B ? NativeLibrary.Load(path) : IntPtr.Zero);
        using var csv = new StreamWriter("steps.csv");
        csv.WriteLine("run,step,task,feet,balancing,fallen,hipX,hipY,hipZ,chestX,chestY,chestZ,armX,armY,armZ");
        Vector3[] Run(string test, int slot = 10, float push = 0, int repeat = 1)
        {
            string id = $"{test}-{slot}-{push}-{repeat}";
            using var body = new NativeBody(true, 1301);
            Require(nm_numbers_are_provisional() == 1 && body.telemetry[6] == 1, "own/balance");
            Console.WriteLine($"[{id}]");
            if (test == "idle")
                for (int k = 0; k < 21; k++)
                    Console.WriteLine($"  centre {k} nearest={nm_agent_nearest_part(body.a, DuoAxes(body.P[k]))}");
            body.Contact(test, slot, push);
            var result = new Vector3[121];
            for (int i = 0; i < result.Length; i++)
            {
                if (i > 0) body.Step();
                int task = nm_agent_task_running(body.a);
                var p = body.P;
                var s = body.telemetry;
                if (i == 0) Require(nm_agent_support_status(body.a, s, s.Length) == 8, "support");
                bool shooting = test == "shot" || test == "offset";
                Require(task == (shooting ? 1 : 0), "task status");
                if (i > 0) Require(s[6] == 1 && s[7] == 0, "balance after step");
                csv.WriteLine($"{id},{i},{task},{s[1]},{s[6]},{s[7]},{XYZ(p[0])},{XYZ(p[10])},{XYZ(p[15])}");
                result[i] = p[slot];
            }
            return result;
        }

        static void Compare(string name, Vector3[] x, Vector3[] y, bool same = false)
        {
            float peak = 0;
            int first = -1;
            for (int i = 0; i < x.Length; i++)
            {
                float d = Distance(x[i], y[i]);
                if (d > .001f && first == -1) first = i;
                peak = MathF.Max(peak, d);
            }
            Console.WriteLine($"delta_m {name} step1={Distance(x[1], y[1])} first_over_1mm={first} peak={peak}");
            Require(Distance(x[0], y[0]) < .00001f && (same ? peak < .00001f : peak > .001f), name);
        }

        Vector3[] Legacy(int slot, float impulse)
        {
            // Hit returns void. Record its ABI return separately and verify the same trajectory.
            var old = Run("hit", slot, impulse);
            Compare($"Hit{slot}-{impulse}-abi", old, Run("impulse", slot, impulse), true);
            return old;
        }

        var idle = Run("idle");
        Compare("miss-idle", Run("miss"), idle, true);
        Compare("mismatch-idle", Run("mismatch"), idle, true);
        foreach (int slot in new[] {10, 15})
        {
            var old = Legacy(slot, 7.5f);
            var control = Run("push", slot, 40);
            var shot = Run("shot", slot, 40);
            Compare($"shot{slot}-Hit7.5", shot, old);
            Compare($"shot{slot}-push40", shot, control);
        }
        var hit = Legacy(10, 11);
        var pushOnly = Run("push", 10, 30);
        for (int i = 1; i <= 4; i++)
        {
            var punch = Run("punch", 10, 30, i);
            Compare($"punch{i}-Hit11", punch, hit);
            Compare($"punch{i}-push30", punch, pushOnly);
        }
        Run("offset", 10, 40);
        Console.WriteLine("PASS");
    }
}
