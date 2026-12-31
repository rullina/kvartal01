using System;
using System.Numerics;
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
        // NativeSnapshot takes a defensive copy before this workspace is reused.
        private readonly PartPose[] poses = new PartPose[17];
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
            try
            {
                if (pinPart >= 0)
                {
                    var prepare = PreparePin();
                    if (!prepare.Ok) return prepare;
                }
                if(Native.kda_step(world)!=1) return Reject(Status.Failed,"ARSA step failed.");
                if (pinPart >= 0 && !ReadPinFrame())
                    return Reject(Status.Failed, "ARSA pin pose unavailable.");
            }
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
        // Fixed shaft. The SDK owns motion. Track the entry in the struck part's
        // local frame, independently of the rendered mesh and the wall tip.
        float hipShare;
        int pinPart = -1, braceTicks, transferTicks;
        Vector3 pinEntry, pinDelta, transfer;
        Quaternion pinRotation;
        Vector3 pinLocal;
        static Vector3 Vector(Vec3 p) => new Vector3(p.X, p.Y, p.Z);
        static Vec3 Point(Vector3 p) => new Vec3(p.X, p.Y, p.Z);
        Vec3 PinCenter(int part) => new Vec3(frame[part*7], frame[part*7+1], frame[part*7+2]);

        public bool TryGetPinError(out int part, out float metres)
        {
            part = pinPart;
            metres = part < 0 ? 0f : pinDelta.Length();
            return part >= 0;
        }

        public Reply Pin(Vec3 from, Vec3 to, int expectedPart, float strikeImpulse = 0f)
        {
            if (pinPart >= 0 || expectedPart < 0 || expectedPart >= 17 ||
                !(strikeImpulse >= 0f && strikeImpulse <= 190f)) return Invalid("Invalid or duplicate pin.");
            var probe = Probe(from, to);
            if (!probe.Ok) return probe;
            if (probe.Event.Value.PartId != expectedPart)
                return Reply.Reject(Status.Miss, "Pin ray no longer reaches the struck part.");
            var hold = BeginGrab(from, to);
            if (!hold.Ok) return hold;
            var hit = hold.Event.Value;
            if (hit.PartId != expectedPart)
            {
                var release = EndGrab();
                return release.Ok ? Reply.Reject(Status.Miss, "Native pin changed part.") : release;
            }

            pinEntry = Vector(hit.Point.Value);
            pinPart = expectedPart;
            pinDelta = pinLocal = transfer = Vector3.Zero;
            transferTicks = 0;
            braceTicks = 0;
            try
            {
                if (ReadPinFrame())
                {
                    pinLocal = Vector3.Transform(pinEntry - Vector(PinCenter(pinPart)), Quaternion.Inverse(pinRotation));
                    pinDelta = Vector3.Zero;
                    // The school shot already put the full impulse into the shin.
                    // Once trapped, redistribute its trunk share over the first few
                    // solver ticks. The internal forces must sum to zero.
                    if (pinPart == 12 || pinPart == 15)
                    {
                        // Keep the original hip response for the 75 kg rig.
                        // As carried mass increases, progressively include the
                        // 32 N·s chest share and spread the load over up to four ticks.
                        float carried = Math.Clamp(((appliedBody?.mass ?? 75f) - 75f) / 25f, 0f, 1f);
                        float capacity = 13f + 32f * carried;
                        float load = Math.Min(capacity, Math.Max(0f, strikeImpulse - 7.6f));
                        hipShare = 13f / capacity;
                        transferTicks = 1 + (int)Math.Round(3f * carried);
                        transfer = Vector3.Normalize(Vector(to) - Vector(from)) * (load / transferTicks);
                    }
                    if (pinPart == 2 && strikeImpulse > 0f) braceTicks = 18;
                    return hold;
                }
            }
            catch (Exception e) when (LoadError(e)) { var end = EndGrab(); return end.Ok ? Unavailable(e) : end; }
            var cleanup = EndGrab();
            return cleanup.Ok ? Reply.Reject(Status.Failed, "Invalid native pin frame.") : cleanup;
        }

        bool ReadPinFrame()
        {
            if (Native.kda_read(world, frame, new UIntPtr((uint)frame.Length)) != 1) return false;
            int i = pinPart * 7;
            pinRotation = new Quaternion(frame[i+3], frame[i+4], frame[i+5], frame[i+6]);
            if (!(Math.Abs(pinRotation.LengthSquared() - 1f) <= .002f)) return false;
            pinDelta = pinEntry - (Vector(PinCenter(pinPart)) + Vector3.Transform(pinLocal, pinRotation));
            return Point(pinDelta).IsFinite;
        }

        Reply PreparePin()
        {
            // The stock pointer spring is compliant. Add bounded feedback around the
            // original world entry, never integrate the moving body into the target.
            const float gain = 3f, maxOffset = .22f;
            float distance = pinDelta.Length();
            var goal = pinEntry + pinDelta * (distance > maxOffset / gain ? maxOffset / distance : gain);
            if (Native.kda_move_grab(world, goal.X, goal.Y, goal.Z) != 1)
                return Reject(Status.Failed, "ARSA lost the native pin.");

            if (transferTicks > 0 && transfer != Vector3.Zero)
            {
                --transferTicks;
                var unload = Assist(pinPart, PinCenter(pinPart), Point(-transfer));
                if (!unload.Ok) return unload;
                var hips = Assist(0, PinCenter(0), Point(transfer * hipShare));
                return hips.Ok && hipShare < 1f ? Assist(2, PinCenter(2), Point(transfer * (1f - hipShare))) : hips;
            }
            // Brief bilateral stance response only while upright and alive.
            // Both feet are free. The solver decides how far they actually move.
            if (braceTicks <= 0) return Reply.Accept();
            const int left = 13, right = 16;
            Vec3 l = PinCenter(left), r = PinCenter(right);
            if (Down || PinCenter(0).Y < .68f || PinCenter(pinPart).Y < PinCenter(0).Y + .2f ||
                Math.Max(l.Y, r.Y) > .25f)
            {
                braceTicks = 0;
                return Reply.Accept();
            }
            braceTicks--;
            var axis = Vector(r) - Vector(l);
            axis.Y = 0f;
            float width = axis.Length();
            const float supportWidth = .64f;
            if (width < .01f || width >= supportWidth) return Reply.Accept();
            var spread = axis * (Math.Min(7f, (supportWidth - width) * 36f) / width);
            var first = Assist(left, l, Point(-spread));
            return first.Ok ? Assist(right, r, Point(spread)) : first;
        }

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
            if (pinPart >= 0) return Invalid("A fixed pin cannot be dragged.");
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
            try
            {
                if (Native.kda_end_grab(world) != 1) return Invalid("No active grab.");
                pinPart = -1;
                return Reply.Accept();
            }
            catch (EntryPointNotFoundException) { return MissingGrab(); }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
        }

        static Reply MissingGrab() => Reject(Status.Unsupported, "Missing native grab capability.");

        public Reply Snapshot(out NativeSnapshot snapshot)
        {
            snapshot=null; if(!Live) return Invalid("No active ARSA world.");
            try {if(Native.kda_read(world,frame,new UIntPtr((uint)frame.Length))!=1) return Reject(Status.Failed,"Invalid native pose.");}
            catch(Exception e) when(LoadError(e)) {return Unavailable(e);}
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
                pinPart = -1;
                var old=world; world=fresh; Native.kda_free(old);
            } catch(Exception e) when(LoadError(e)) {return Unavailable(e);}
            epoch++; tick=0; sequence=0; used=false; return Reply.Accept();
        }

        public Reply Dispose()
        {
            if(disposed) return Invalid("Already disposed.");
            pinPart = -1;
            disposed=true; var old=world; world=IntPtr.Zero;
            try {if(old!=IntPtr.Zero) Native.kda_free(old);}
            catch(Exception e) when(LoadError(e)) {return Unavailable(e);}
            return Reply.Accept();
        }
    }
}
