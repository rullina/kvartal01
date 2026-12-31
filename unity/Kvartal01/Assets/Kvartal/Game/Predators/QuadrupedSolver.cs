using System;
using UnityEngine;

namespace Kvartal.Game.Predators
{
    public enum QuadrupedBackend { Arsa, OpenDelirium }

    // One private passive world per downed animal. Single-threaded, fixed tick.
    public sealed partial class QuadrupedSolver : IDisposable
    {
        public const float Dt = 1f / 60f;
        const int Parts = 14;
        readonly Vector3 origin;
        readonly Quaternion yaw;
        readonly float cos, sin;
        readonly Box[] boxes = new Box[Parts];
        readonly Vector3[] positions = new Vector3[Parts];
        readonly Quaternion[] rotations = new Quaternion[Parts];
        readonly float[] raw = new float[7 * Parts];
        readonly float[] at = new float[3], push = new float[3];
        bool closed;

        public QuadrupedBackend Backend { get; }
        public int Count => Parts;
        public Vector3 Position(int part) => positions[part];
        public Quaternion Rotation(int part) => rotations[part];
        public Vector3 Feet => new Vector3(positions[0].x, origin.y, positions[0].z);
        public bool Supported { get; private set; }
        public int LastPart { get; private set; } = -1;
        public string Error { get; private set; } = "";

        struct Box
        {
            public int Parent;
            public Vector3 Center, Half, Pivot;
            public float Mass, Swing, Twist;
        }

        QuadrupedSolver(QuadrupedBackend backend, bool wolf, Vector3 feet, Quaternion heading)
        {
            Backend = backend;
            origin = feet;
            float k = 1f / (float)Math.Sqrt(heading.y * heading.y + heading.w * heading.w);
            yaw = new Quaternion(0, heading.y * k, 0, heading.w * k);
            cos = 1 - 2 * yaw.y * yaw.y;
            sin = 2 * yaw.y * yaw.w;
            float s = wolf ? 1.17f : 1;
            Vector3 V(float x, float y, float z) => new Vector3(x * s, y * s, z * s);
            void Add(int i, int parent, float mass, Vector3 center, Vector3 half, Vector3 pivot, float swing, float twist)
            {
                boxes[i] = new Box { Parent = parent, Mass = mass * (wolf ? 1.5f : 1),
                    Center = center, Half = half, Pivot = pivot, Swing = swing, Twist = twist };
            }
            Add(0, -1, 16, V(0,.52f,0), V(.125f,.125f,.315f), V(0,.52f,0), .7f,.3f);
            Add(1, 0, 4, V(0,.63f,.43f), V(.098f,.11f,.115f), V(0,.57f,.315f), .7f,.3f);
            // Same leg order as CanineRig. Elbow/stifle, wrist/hock and paw use separate bodies.
            for (int leg = 0; leg < 4; ++leg)
            {
                int j = 2 + 3 * leg;
                float x = leg % 2 == 0 ? -.102f : .102f;
                float z = leg < 2 ? .225f : -.225f;
                Add(j, 0, 1.5f, V(x,.305f,z), V(.046f,.095f,.052f), V(x,.4f,z), .85f,.32f);
                Add(j+1, j, .75f, V(x,.14f,z), V(.035f,.07f,.035f), V(x,.21f,z), .94f,.12f);
                Add(j+2, j+1, .25f, V(x,.035f,z+.024f), V(.04f,.035f,.067f), V(x,.07f,z), .5f,.22f);
            }
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        static float Sq(Vector3 v) => v.x*v.x + v.y*v.y + v.z*v.z;
        static Vector3 Sub(Vector3 a, Vector3 b) => new Vector3(a.x-b.x, a.y-b.y, a.z-b.z);

        public static bool TryCreate(QuadrupedBackend backend, bool wolf, Vector3 feet, Quaternion heading,
            out QuadrupedSolver solver, out string error)
        {
            solver = null;
            error = "Unsupported quadruped backend " + backend;
            if (backend != QuadrupedBackend.Arsa && backend != QuadrupedBackend.OpenDelirium) return false;
            error = "Invalid spawn position or yaw";
            float length = heading.y*heading.y + heading.w*heading.w;
            if (!Finite(feet) || !(Math.Abs(heading.x) < .0001f && Math.Abs(heading.z) < .0001f &&
                Math.Abs(length-1) < .001f)) return false;
            var animal = new QuadrupedSolver(backend, wolf, feet, heading);
            try
            {
                animal.OpenNative();
                animal.Sample(false);
                for (int i = 0; i < Parts; ++i)
                    if (Sq(Sub(animal.positions[i], animal.World(animal.boxes[i].Center))) > .000025f)
                        throw new InvalidOperationException("Unexpected native bind pose at " + i);
                solver = animal;
                error = "";
                return true;
            }
            catch (Exception ex)
            {
                animal.Dispose();
                error = backend + " quadruped unsupported: " + ex.Message;
                return false;
            }
        }

        Vector3 World(Vector3 v) => new Vector3(origin.x + cos*v.x + sin*v.z, origin.y + v.y, origin.z - sin*v.x + cos*v.z);
        void NativeVector(Vector3 v, float[] dest)
        {
            float x = cos*v.x - sin*v.z, z = sin*v.x + cos*v.z;
            if (Backend == QuadrupedBackend.Arsa) { dest[0] = -x; dest[1] = v.y; dest[2] = z; }
            else { dest[0] = x; dest[1] = z; dest[2] = v.y; }
        }

        public bool TryImpulse(Vector3 point, Vector3 impulse) => TryImpulse(point, impulse, -1);

        // Leg triggers identify the chain even when the animated paws cross. Select the
        // closest member of that chain, not a neighbouring leg on the opposite side.
        internal bool TryImpulse(Vector3 point, Vector3 impulse, int leg)
        {
            if (closed) return false;
            float magnitude2 = Sq(impulse);
            if (leg < -1 || leg > 3 || !Finite(point) || !(magnitude2 > 0 && magnitude2 <= 450*450))
                return Fail("Invalid hit point or impulse");
            int part = -1;
            float best = 4f;
            int first = leg < 0 ? 0 : 2 + leg * 3;
            int limit = leg < 0 ? Parts : first + 3;
            for (int i = first; i < limit; ++i)
            {
                float d = Sq(Sub(point, positions[i]));
                if (d <= best) { best = d; part = i; }
            }
            if (part < 0) return Fail("Impact outside animal envelope");
            if (leg >= 0)
            {
                // Keep the applied torque local when a run cycle displaces the visible limb
                // from the solver's initial stance.
                var q = rotations[part];
                var local = new Quaternion(-q.x, -q.y, -q.z, q.w) * Sub(point, positions[part]);
                var half = boxes[part].Half;
                float Clip(float v, float h) => Math.Max(-h, Math.Min(h, v));
                point = positions[part] + q * new Vector3(Clip(local.x,half.x),Clip(local.y,half.y),Clip(local.z,half.z));
            }
            NativeVector(Sub(point, origin), at);
            NativeVector(impulse, push);
            try
            {
                ApplyNative(part);
                LastPart = part;
                return true;
            }
            catch (Exception ex) { return Fail(ex.Message); }
        }

        public bool TryStep()
        {
            if (closed) return false;
            try { Sample(true); return true; }
            catch (Exception ex) { return Fail(ex.Message); }
        }

        void Sample(bool advance)
        {
            ReadNative(advance);
            bool arsa = Backend == QuadrupedBackend.Arsa;
            Supported = false;
            for (int i = 0; i < Parts; ++i)
            {
                int j = i*7;
                Vector3 p = arsa ? new Vector3(-raw[j],raw[j+1],raw[j+2]) : new Vector3(raw[j],raw[j+2],raw[j+1]);
                float x = arsa ? raw[j+3] : -raw[j+3], y = arsa ? -raw[j+4] : -raw[j+5],
                    z = arsa ? -raw[j+5] : -raw[j+4], w = raw[j+6];
                if (!(Sq(p) < 64*64 && p.y > -.25f && Math.Abs(x*x+y*y+z*z+w*w-1) < .01f))
                    throw new InvalidOperationException("Invalid or escaped native pose at " + i);
                positions[i] = World(p);
                rotations[i] = new Quaternion(yaw.w*x+yaw.y*z, yaw.w*y+yaw.y*w, yaw.w*z-yaw.y*x, yaw.w*w-yaw.y*y);
                // Lowest corner of the solved OBB. No humanoid foot indices or SDK-specific contact flags.
                Vector3 h = boxes[i].Half;
                float bottom = p.y - Math.Abs(2*(x*y+w*z))*h.x - Math.Abs(1-2*(x*x+z*z))*h.y - Math.Abs(2*(y*z-w*x))*h.z;
                Supported |= bottom <= .012f && bottom >= -.06f;
            }
        }

        bool Fail(string reason)
        {
            Error = Backend + ": " + reason;
            Dispose();
            return false;
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            Supported = false;
            if (Error.Length == 0) Error = "Disposed";
            CloseNative();
        }
    }
}
