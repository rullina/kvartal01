using System;
using System.Runtime.InteropServices;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendArsa
{
    /// <summary>One native game world per DemoSession. No Unity physics, cached pose or other engine fallback.</summary>
    public sealed partial class ArsaBackend : IRoomBackend
    {
        public const string SdkRevision = "f93b0d864304123d0ca2f792dc8d5a20e5de368a";
        public const string Flat = "flat-lab", Trip = "trip-test";
        public const string Standard = "arsa-standard", NoGetUp = "arsa-standard-no-get-up";
        public string BackendId => "arsa";
        private IntPtr world;
        private string loadedRevision;
        private int scene, epoch;
        private byte auto;
        private long tick, sequence;
        private bool used, disposed;
        private readonly float[] frame = new float[17*7];
        private readonly float[] point = new float[3];

        private static class Native
        {
            const string Lib = "kv_dc_arsa";
            const CallingConvention C = CallingConvention.Cdecl;
            [DllImport(Lib, CallingConvention=C)] internal static extern uint kda_abi();
            [DllImport(Lib, CallingConvention=C)] internal static extern IntPtr kda_revision();
            [DllImport(Lib, CallingConvention=C)] internal static extern IntPtr kda_new(int scene, byte auto);
            [DllImport(Lib, CallingConvention=C)] internal static extern void kda_free(IntPtr world);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_step(IntPtr world);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_read(IntPtr world, [Out] float[] data, UIntPtr count);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_contact(IntPtr world, float fx, float fy, float fz,
                float tx, float ty, float tz, float strength, [Out] float[] point);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_probe(IntPtr world,
                float fx, float fy, float fz, float tx, float ty, float tz, [Out] float[] point);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_strike(IntPtr world,
                float fx, float fy, float fz, float tx, float ty, float tz, float strength, int expected,
                [Out] float[] point);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_plate_impact(IntPtr world,
                float fx, float fy, float fz, float tx, float ty, float tz, float strength, int expected,
                float px, float py, float pz, [Out] float[] point);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_begin_grab(IntPtr world, float fx, float fy, float fz,
                float tx, float ty, float tz, [Out] float[] point);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_move_grab(IntPtr world, float x, float y, float z);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_end_grab(IntPtr world);
        }
        static Reply Reject(Status s,string why) => Reply.Reject(s,why);
        static Reply Invalid(string why) => Reject(Status.Invalid,why);
        static bool LoadError(Exception e) => e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException;
        static Reply Unavailable(Exception e) => Reject(Status.Unavailable,"ARSA bridge: "+e.GetType().Name);
        bool Live => !disposed && world!=IntPtr.Zero;

        public Reply Init(SessionConfig c)
        {
            if(disposed || world!=IntPtr.Zero || c==null) return Invalid("Invalid lifecycle/config.");
            if(!Schema.Supports(c.Major,c.Minor) || c.TickHz!=60 || c.Seed!=0) return Reject(Status.Unsupported,"Requires supported schema, 60 Hz and fixed seed slot 0.");
            if(c.Scenario!=Flat && c.Scenario!=Trip) return Reject(Status.Unsupported,"Unsupported ARSA scene.");
            if(c.NativeProfile!=Standard && c.NativeProfile!=NoGetUp) return Reject(Status.Unsupported,"Unsupported ARSA profile.");
            scene=c.Scenario==Flat?0:3; auto=(byte)(c.NativeProfile==Standard?1:0);
            try {
                if(Native.kda_abi()!=0x3160004) return Reject(Status.Unavailable,"Wrong ARSA bridge ABI.");
                loadedRevision=Marshal.PtrToStringAnsi(Native.kda_revision());
                if(loadedRevision!=SdkRevision) return Reject(Status.Unavailable,"Wrong native ARSA SDK revision.");
                world=Native.kda_new(scene,auto);
            } catch(Exception e) when(LoadError(e)) {return Unavailable(e);}
            return Live?Reply.Accept():Reject(Status.Failed,"Native creation rejected.");
        }

        public Reply Step(long next)
        {
            if(!Live || tick==long.MaxValue || next!=tick+1) return Invalid("Not next tick.");
            try { if(Native.kda_step(world)!=1) return Reject(Status.Failed,"ARSA step failed."); }
            catch(Exception e) when(LoadError(e)) {return Unavailable(e);}
            tick=next; used=true; return Reply.Accept();
        }

        public Reply Contact(ContactCommand c) => ApplyContact(c, null, null);

        public Reply Strike(ContactCommand c, int expectedPart, Vec3? platePoint = null) =>
            ApplyContact(c, expectedPart, platePoint);

        public Reply Probe(Vec3 from, Vec3 to)
        {
            if (!Live || !from.IsFinite || !to.IsFinite) return Invalid("Invalid probe segment or world.");
            try
            {
                return ReadContact(Native.kda_probe(world, from.X, from.Y, from.Z, to.X, to.Y, to.Z, point));
            }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
        }

        Reply ApplyContact(ContactCommand c, int? expected, Vec3? platePoint)
        {
            if (!Live || c.Epoch != epoch || c.Tick != tick || c.Sequence <= sequence)
                return Invalid("Stale or repeated contact.");
            if (!c.From.IsFinite || !c.To.IsFinite || float.IsNaN(c.Strength) || float.IsInfinity(c.Strength)
                || c.Strength <= 0 || (c.From.X == c.To.X && c.From.Y == c.To.Y && c.From.Z == c.To.Z))
                return Invalid("Invalid segment or strength.");
            sequence = c.Sequence;
            used = true;
            var a = c.From;
            var b = c.To;
            try
            {
                int id;
                if (platePoint.HasValue)
                {
                    var p = platePoint.Value;
                    id = Native.kda_plate_impact(world, a.X, a.Y, a.Z, b.X, b.Y, b.Z, c.Strength,
                        expected.Value, p.X, p.Y, p.Z, point);
                }
                else if (expected.HasValue)
                    id = Native.kda_strike(world, a.X, a.Y, a.Z, b.X, b.Y, b.Z, c.Strength, expected.Value, point);
                else
                    id = Native.kda_contact(world, a.X, a.Y, a.Z, b.X, b.Y, b.Z, c.Strength, point);
                if (id >= 0 && expected.HasValue && id != expected.Value)
                    return Reject(Status.Failed, "ARSA contact returned a different native part.");
                return ReadContact(id);
            }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
        }

        Reply ReadContact(int id)
        {
            if (id == -1) return Reject(Status.Miss, "No mannequin in segment.");
            if (id == -2) return Invalid("Nonrepresentable segment.");
            if (id == -3) return Reject(Status.Unsupported, "ARSA bounded contact supports up to 100 m and strength up to 190.");
            var position = new Vec3(point[0], point[1], point[2]);
            if (id < 0 || id >= 17 || !position.IsFinite)
                return Reject(Status.Failed, "Unexpected native contact result.");
            return Reply.Hit(new ContactEvent(id, position));
        }

        // Engine-specific capability; the common B1 contact remains a one-shot shove.
        public Reply BeginGrab(Vec3 from, Vec3 to)
        {
            if (!Live || !from.IsFinite || !to.IsFinite) return Invalid("Invalid grab segment or world.");
            int id;
            try { id = Native.kda_begin_grab(world, from.X, from.Y, from.Z, to.X, to.Y, to.Z, point); }
            catch (EntryPointNotFoundException) { return MissingGrab(); }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
            if (id == -1) return Reject(Status.Miss, "No mannequin in grab segment.");
            if (id == -2) return Invalid("Invalid segment or grab already active.");
            if (id == -3) return Reject(Status.Unsupported, "ARSA grab supports segments up to 100 m.");
            var target = new Vec3(point[0], point[1], point[2]);
            if (id < 0 || id >= 17 || !target.IsFinite) return Reject(Status.Failed, "Unexpected native grab result.");
            used = true;
            return Reply.Hit(new ContactEvent(id, target));
        }

        public Reply MoveGrab(Vec3 target)
        {
            if (!Live || !target.IsFinite) return Invalid("Invalid grab target or world.");
            try
            {
                return Native.kda_move_grab(world, target.X, target.Y, target.Z) == 1
                    ? Reply.Accept() : Invalid("No active grab.");
            }
            catch (EntryPointNotFoundException) { return MissingGrab(); }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
        }

        public Reply EndGrab()
        {
            if (!Live) return Invalid("No active ARSA world.");
            try { return Native.kda_end_grab(world) == 1 ? Reply.Accept() : Invalid("No active grab."); }
            catch (EntryPointNotFoundException) { return MissingGrab(); }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
        }

        static Reply MissingGrab() => Reject(Status.Unsupported, "Missing native grab capability.");

        public Reply Snapshot(out NativeSnapshot snapshot)
        {
            snapshot=null; if(!Live) return Invalid("No active ARSA world.");
            try {if(Native.kda_read(world,frame,new UIntPtr((uint)frame.Length))!=1) return Reject(Status.Failed,"Invalid native pose.");}
            catch(Exception e) when(LoadError(e)) {return Unavailable(e);}
            var poses=new PartPose[17];
            for(int i=0;i<poses.Length;i++){int j=i*7; poses[i]=new PartPose(i,new Vec3(frame[j],frame[j+1],frame[j+2]),
                new Rotation(frame[j+3],frame[j+4],frame[j+5],frame[j+6]));}
            snapshot=new NativeSnapshot(BackendId,loadedRevision,tick,poses); return Reply.Accept();
        }

        public Reply Reset()
        {
            if(!Live || !used || epoch==int.MaxValue) return Invalid("Reset requires new input.");
            try {
                IntPtr fresh=Native.kda_new(scene,auto);
                if(fresh==IntPtr.Zero) return Reject(Status.Failed,"Reset could not recreate world.");
                var tuned=Apply(fresh);
                if(!tuned.Ok) { Native.kda_free(fresh); return tuned; }
                carHere=false;
                var old=world; world=fresh; Native.kda_free(old);
            } catch(Exception e) when(LoadError(e)) {return Unavailable(e);}
            epoch++; tick=0; sequence=0; used=false; return Reply.Accept();
        }

        public Reply Dispose()
        {
            if(disposed) return Invalid("Already disposed.");
            disposed=true; var old=world; world=IntPtr.Zero;
            try {if(old!=IntPtr.Zero) Native.kda_free(old);}
            catch(Exception e) when(LoadError(e)) {return Unavailable(e);}
            return Reply.Accept();
        }
    }
}
