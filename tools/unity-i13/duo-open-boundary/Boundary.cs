// Test-only companion to the unmodified project's Probe. Game data is never patched.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEngine;
using NUnitLite;

namespace Kvartal.I13;
public sealed partial class NativeBody
{
    [DllImport(B)] static extern int nm_agent_task_running(IntPtr agent);
    sealed class ManagedGuardFixture {}
    // Only used with a resolver that throws on *every* P/Invoke. No SDK in this test.
    NativeBody(ManagedGuardFixture _, bool mode, bool live)
    {
        open = mode;
        a = w = live ? new IntPtr(1) : IntPtr.Zero;
    }
    static void Check(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
    static int ManagedGuards()
    {
        int loads=0, passed=0;
        NativeLibrary.SetDllImportResolver(typeof(NativeBody).Assembly,(n,_,_)=>{ ++loads; throw new InvalidOperationException("unexpected P/Invoke: "+n); });
        var flag=new ManagedGuardFixture();
        void Both(NativeBody b, int slot, Vector3 from, Vector3 at, Vector3 dir, string expected)
        {
            Check(!b.DuoOpenShot(slot,from,at,dir,out var s) && s==expected,s);
            Check(!b.DuoOpenPunch(slot,from,at,dir,out s) && s==expected,s);
            passed+=2;
        }
        var z=Vector3.zero; var d=Vector3.forward;
        Both(new(flag,false,true),17,z,z,d,"Open only");
        Both(new(flag,true,false),17,z,z,d,"Open disposed");
        var live=new NativeBody(flag,true,true);
        Both(live,-1,z,z,d,"invalid slot=-1");
        Both(live,21,z,z,d,"invalid slot=21");
        const string bad="invalid position or non-unit direction";
        Both(live,17,z,z,z,bad);
        Both(live,17,z,z,d*float.NaN,bad);
        Both(live,17,z,d*float.PositiveInfinity,d,bad);
        Both(live,17,d*float.NaN,z,d,bad);
        Check(loads==0,"P/Invoke attempts");
        Console.WriteLine($"PASS managed guards: {passed} rejected; native loads={loads}; not a physical simulation.");
        return 0;
    }
    static string XYZ(Vector3 p)=>$"{p.x:R},{p.y:R},{p.z:R}";
    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if (args.Length==1 && args[0]=="--managed") return ManagedGuards();
        bool win=OperatingSystem.IsWindows();
        string name=win?"delirium_physics.dll":"libdelirium_room.so";
        string path=Path.Combine(AppContext.BaseDirectory,name);
        string actual=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        Check(actual==(win?"3e17d200afa3a0ea03639ec098af95b1a139d6de2e20cd2567ee06382498ee15":"f47f53e7645f243ef4d6be73a65a642dcc106317332bd70d34ae5ced6f47c75b"),"SDK hash "+actual);
        Check(win||OperatingSystem.IsLinux(),"expected Windows or supplemental Linux");
        Console.WriteLine($"platform={RuntimeInformation.OSDescription} arch={RuntimeInformation.ProcessArchitecture} SDK={name} sha256={actual}");
        NativeLibrary.SetDllImportResolver(typeof(NativeBody).Assembly,(n,_,_)=>n==B?NativeLibrary.Load(path):IntPtr.Zero);
        if(args.Length>0 && args[0]=="--suite") return new AutoRun(typeof(NativeBody).Assembly).Execute(args.Skip(1).ToArray());
        Check(args.Length==1 && args[0]=="--boundary","choose --managed, --boundary or --suite");
        using var pts = new StreamWriter("centres.csv");
        using var steps = new StreamWriter("rejection-steps.csv");
        pts.WriteLine("requested,unityLocalX,unityLocalY,unityLocalZ,sdkX,sdkY,sdkZ,sdkNearest");
        steps.WriteLine("case,step,slot,unityX,unityY,unityZ,sdkQx,sdkQy,sdkQz,sdkQw,task,balancing,fallen");
        var golden=new float[121][]; var flags=new float[121][];
        foreach(string scenario in new[]{"idle","reject-shot","reject-punch"})
        {
            using var b=new NativeBody(true,1301);
            Check(nm_numbers_are_provisional()==1 && b.telemetry[6]==1,"expected own/balancing");
            if(scenario=="idle")
                for(int i=0;i<21;++i)
                {
                    var p=b.P[i]; var axis=DuoAxes(p); int k=i*7;
                    // Check independently against the SDK's x,y,z transform in the unchanged native pose.
                    Check(axis.SequenceEqual(b.raw.AsSpan(k,3).ToArray()),$"axes at {i}");
                    int nearest=nm_agent_nearest_part(b.a,axis);
                    pts.WriteLine($"{i},{XYZ(p)},{axis[0]:R},{axis[1]:R},{axis[2]:R},{nearest}");
                    if(i==17 || i==10) Check(nearest==10,$"expected SDK nearest 10 for {i}: {nearest}");
                }
            var at=b.P[17]; var dir=new Vector3(.36f,-.48f,.8f); var from=at-dir*(scenario=="reject-punch"?.8f:4f);
            if(scenario!="idle")
            {
                string s;
                bool accepted=scenario=="reject-shot"?b.DuoOpenShot(17,from,at,dir,out s):b.DuoOpenPunch(17,from,at,dir,out s);
                Check(!accepted && s=="mismatch slot=17 part=10",s);
                Console.WriteLine($"{scenario} unity-local={XYZ(at)} native-status={s} hp={b.duoHealth}");
            }
            for(int i=0;i<=120;++i)
            {
                if(i>0) b.Step();
                // Read from the SDK even at step zero; do not confuse cached Unity arrays with native state.
                var raw=new float[147]; var tel=new float[16];
                Check(nm_agent_get_part_transforms(b.a,raw,21)==21,"pose");
                Check(nm_agent_support_status(b.a,tel,tel.Length)==8,"support");
                int task=nm_agent_task_running(b.a);
                Check(task==0 && b.duoHealth==200,"unexpected task or hp change");
                Check(raw.All(float.IsFinite) && tel.Take(8).All(float.IsFinite),"nonfinite");
                if(scenario=="idle"){golden[i]=raw; flags[i]=tel;}
                else {
                    Check(MemoryMarshal.AsBytes(raw.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(golden[i].AsSpan())),$"pose divergence {scenario}:{i}");
                    Check(MemoryMarshal.AsBytes(tel.AsSpan(0,8)).SequenceEqual(MemoryMarshal.AsBytes(flags[i].AsSpan(0,8))),$"support divergence {scenario}:{i}");
                }
                for(int j=0;j<21;++j){
                    int k=j*7;
                    steps.WriteLine($"{scenario},{i},{j},{raw[k]:R},{raw[k+2]:R},{raw[k+1]:R},{raw[k+3]:R},{raw[k+4]:R},{raw[k+5]:R},{raw[k+6]:R},{task},{tel[6]:R},{tel[7]:R}");
                }
            }
        }
        Console.WriteLine("PASS seed=1301 warmup=45 steps=0..120; reject-shot and reject-punch separately matched idle bit-for-bit: all 147 pose components and 8 support values, no task, HP=200.");
        return 0;
    }
}
