// Standalone runner. Links the unmodified game adapter, ARSA path and project-provided
// Unity value types. Never called from the shipped game. No fallback or loosened check.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEngine;

namespace Kvartal.I13 {
    public sealed partial class NativeBody {
        static void Need(bool ok,string message) { if(!ok) throw new Exception(message); }
        static string Digest(float[] src,int n) {
            return Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(src.AsSpan(0,n)))).ToLowerInvariant();
        }
        static float F(string s) => float.Parse(s,CultureInfo.InvariantCulture);
        static void Replay(string[] cells) {
            int frame=int.Parse(cells[0]); string name=cells[1];
            Vector3 Vec(int i) => new(F(cells[i]),F(cells[i+1]),F(cells[i+2]));
            var from=Vec(2);var direction=Vec(5);var contact=Vec(8);
            int pc=int.Parse(cells[26]);var poseExpected=cells[27];
            if(name=="native_center"||name=="d2_center")Need(pc==4,"missing positive head control");
            if(name=="both_miss")Need(pc==-1,"missing negative control");
            string originalResult=null;
            for (int generation=0;generation<3;++generation) {
                using var b=new NativeBody(false,1301,baseline:true);
                Need(b.Part(12)==4,"unexpected slot map");
                for(int j=0;j<frame;++j)b.Step();
                string before=Digest(b.raw,119);Need(before==poseExpected,"unmatched pre-contact pose");
                Need(b.telemetry[11]==100f&&b.telemetry[12]==0,"unclean reset");
                // Input parsed once outside the reset loop; no re-aim to a new centre.
                bool accepted=b.DuoArsaShot(12,from,contact,direction,out var status);
                Need(accepted==(pc==4),"adapter versus preflight: "+status);
                string expected=pc==4?"ARSA pistol part=4 hits=1":pc<0?"ARSA miss":$"ARSA mismatch part={pc} expected=4";
                Need(status==expected,"unexpected status: "+status);
                Need(arsa_world_get_ragdoll_telemetry(b.w,b.telemetry,(UIntPtr)16)==(UIntPtr)16,"telemetry size");
                Need(b.telemetry[11]==(accepted?78f:100f),"unexpected post-contact health");
                float hp=b.telemetry[11];
                b.Step();
                var after=Digest(b.raw,119);
                var result=$"{status}/{hp}/{after}";
                if(generation==0)originalResult=result;
                Need(result==originalResult,"reset drift: "+name);
                Console.WriteLine($"{frame},{name},{generation},{accepted},{pc},{status},{hp},{before},{after}");
                // Make the retiring world non-pristine even after a rejected command.
                b.Hit(10,new Vector3(.5f,0,1));b.Step();
            }
        }
        public static void Main(string[] args) {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            var cases=File.ReadLines(args[0]).Skip(1).ToArray();
            Need(cases.Length==28,"incomplete fixture");
            Console.WriteLine("frame,case,reset_count,accepted,preflight_native_part,status,post_hp,pre_pose_sha256,step1_pose_sha256");
            foreach(var line in cases)Replay(line.Split(','));
        }
    }
}
