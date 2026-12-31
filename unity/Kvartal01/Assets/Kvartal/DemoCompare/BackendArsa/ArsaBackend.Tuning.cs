using System;
using System.Runtime.InteropServices;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendArsa
{
    // Sandbox settings, damage and the car box. Needs a bridge built from tools/demo-compare/arsa/native.
    public sealed partial class ArsaBackend : ISandboxBody
    {
        static class Sandbox
        {
            const string Lib = "kv_dc_arsa";
            const CallingConvention C = CallingConvention.Cdecl;
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_tune_world(IntPtr world,
                float gravity, float floorFriction, int substeps, int iterations);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_tune_body(IntPtr world,
                float height, float mass, float muscle, byte autoGetUp);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_tune_part(IntPtr world,
                int part, float massScale, float friction, float bounce);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_tune_joint(IntPtr world,
                int joint, float damping, float swing, float twist);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_damage(IntPtr world,
                int part, float amount, byte wound);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_health(IntPtr world, out float health);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_set_health(IntPtr world, float health);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_car(IntPtr world,
                float[] boxes, int count, float mass);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_knock(IntPtr world,
                float x, float y, float z);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_assist(IntPtr world,
                int part, float x, float y, float z);
            [DllImport(Lib, CallingConvention=C)] internal static extern int kda_recovery_delay(IntPtr world, float seconds);
        }

        BodyTuning tuning;
        // Tune retains a mutable preset. Keep the accepted body arguments separate for live recovery.
        (float height, float mass, float muscle, bool autoGetUp)? appliedBody;
        const int CarBoxes = 2;
        readonly float[] carBox = new float[13 * CarBoxes];
        float healthBeforeStep;
        bool carHere, downBeforeStep;

        public float Health
        {
            get
            {
                if (!Live) return 0f;
                return Sandbox.kda_health(world, out var health) < 0 ? 0f : health;
            }
        }

        public bool Down => Live && Sandbox.kda_health(world, out _) == 1;

        public Reply Tune(BodyTuning next)
        {
            if (!Live || next?.arsa == null) return Invalid("Invalid tuning or world.");
            var a = next.arsa;
            if (a.partMass?.Length != ArsaTuning.Parts || a.partFriction?.Length != ArsaTuning.Parts ||
                a.partBounce?.Length != ArsaTuning.Parts || a.jointDamping?.Length != ArsaTuning.Joints ||
                a.jointSwing?.Length != ArsaTuning.Joints || a.jointTwist?.Length != ArsaTuning.Joints)
                return Invalid("Tuning tables have the wrong size.");
            tuning = next;
            return Apply(world);
        }

        Reply Apply(IntPtr target)
        {
            if (tuning == null)
            {
                appliedBody = null;
                return Reply.Accept();
            }
            var a = tuning.arsa;
            var body = (a.height, tuning.mass, a.muscle, a.autoGetUp);
            // A failed live Apply may leave partial native changes. A failed Reset keeps the old world.
            if (target == world) appliedBody = null;
            try
            {
                bool ok = Sandbox.kda_tune_world(target, a.gravity, a.floorFriction,
                    (int)Math.Round(a.substeps), (int)Math.Round(a.iterations)) == 1;
                ok &= Sandbox.kda_tune_body(target, body.height, body.mass, body.muscle, (byte)(body.autoGetUp ? 1 : 0)) == 1;
                ok &= Sandbox.kda_recovery_delay(target, tuning.recoveryDelay) == 1;
                for (int i = 0; i < ArsaTuning.Parts; i++)
                    ok &= Sandbox.kda_tune_part(target, i, a.partMass[i], a.partFriction[i], a.partBounce[i]) == 1;
                for (int i = 0; i < ArsaTuning.Joints; i++)
                    ok &= Sandbox.kda_tune_joint(target, i, a.jointDamping[i], a.jointSwing[i], a.jointTwist[i]) == 1;
                if (ok) appliedBody = body;
                return ok ? Reply.Accept() : Reject(Status.Failed, "ARSA rejected a setting.");
            }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
        }

        public Reply Damage(int part, float amount, bool wound)
        {
            if (!Live) return Invalid("No active ARSA world.");
            try
            {
                if (Sandbox.kda_damage(world, part, amount, (byte)(wound ? 1 : 0)) != 1)
                    return Invalid("Invalid part or damage.");
            }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
            used = true;
            return Reply.Accept();
        }

        public Reply Car(CarBox[] boxes)
        {
            if (!Live) return Invalid("No active ARSA world.");
            try
            {
                if (boxes == null)
                {
                    if (carHere) Sandbox.kda_car(world, null, 0, 0f);
                    carHere = false;
                    return Reply.Accept();
                }
                if (boxes.Length < 1 || boxes.Length > CarBoxes) return Invalid("Invalid car boxes.");
                for (int i = 0; i < boxes.Length; i++)
                {
                    var b = boxes[i];
                    int at = i * 13;
                    carBox[at] = b.Center.X; carBox[at + 1] = b.Center.Y; carBox[at + 2] = b.Center.Z;
                    carBox[at + 3] = b.Rotation.X; carBox[at + 4] = b.Rotation.Y;
                    carBox[at + 5] = b.Rotation.Z; carBox[at + 6] = b.Rotation.W;
                    carBox[at + 7] = b.Half.X; carBox[at + 8] = b.Half.Y; carBox[at + 9] = b.Half.Z;
                    carBox[at + 10] = b.Velocity.X; carBox[at + 11] = b.Velocity.Y; carBox[at + 12] = b.Velocity.Z;
                }
                if (Sandbox.kda_car(world, carBox, boxes.Length, boxes[0].Mass) != 1) return Invalid("Invalid car box.");
                carHere = true;
                healthBeforeStep = Health;
                downBeforeStep = Down;
                used = true;
                return Reply.Accept();
            }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
        }

        public Reply Knock(Vec3 velocity)
        {
            if (!Live || !velocity.IsFinite) return Invalid("No active ARSA world.");
            try
            {
                if (Sandbox.kda_knock(world, velocity.X, velocity.Y, velocity.Z) != 1) return Invalid("Invalid knock.");
            }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }
            used = true;
            return Reply.Accept();
        }

        // ARSA gets up by itself.
        public Reply AfterStep() => Live ? Reply.Accept() : Invalid("No active ARSA world.");

        // ARSA's own reflexes react to the wound that Damage registers: nothing more to start.
        public Reply React(int part, float damage, Vec3 direction) =>
            Live ? Reply.Accept() : Invalid("No active ARSA world.");

        public Reply Assist(int part, Vec3 center, Vec3 impulse)
        {
            if (!Live || !impulse.IsFinite) return Invalid("Invalid ARSA assistance.");
            return Sandbox.kda_assist(world, part, impulse.X, impulse.Y, impulse.Z) == 1
                ? Reply.Accept() : Invalid("Invalid ARSA assistance.");
        }

        // ARSA hurts on every contact tick above 2.5 m/s, which kills in a blink: give that health back.
        public Reply CarHit()
        {
            if (!Live) return Invalid("No active ARSA world.");
            if (carHere && !downBeforeStep && (Health < healthBeforeStep || Down))
                Sandbox.kda_set_health(world, healthBeforeStep);
            return Reply.Accept();
        }
    }
}
