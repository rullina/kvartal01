using System;
using System.Runtime.InteropServices;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendOpen
{
    // Per-fighter builds and the sandbox calls of the pinned SDK.
    public sealed partial class OpenSdk
    {
        const float FloorHalf = 100f;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetWeight(IntPtr build, float kg);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int EditPart(IntPtr build, int part,
            float x, float y, float z, float radial, float axial);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int SetOverride(IntPtr agent, string behaviour, string param, float value);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetStrength(IntPtr agent, float strength);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetHold(IntPtr agent, string mask,
            float stiffness, float damping, float opposeGravity);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetSurface(int material, float friction, float elasticity);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int SetDead(IntPtr agent, int dead);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Relax(IntPtr agent, float stiffness, float damping);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int SetBoxes(IntPtr world, float[] boxes, int count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int HitByCar(IntPtr agent, IntPtr world,
            float health, int agility, int playerDriver, out float damage, out int box);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Ask(IntPtr agent);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int CatchFall(IntPtr agent, IntPtr set);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int ShotTask(IntPtr agent, IntPtr world,
            [MarshalAs(UnmanagedType.LPStr)] string set, int part, float[] at, float[] direction, float health, float force);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Switch(int on);

        internal sealed class SandboxCalls
        {
            internal Ask StopTask;
            internal CatchFall Catch;
            internal ShotTask Shot;
            internal SetOverride Override;
            internal SetDead Dead;
            internal Relax Limp;
            internal SetBoxes Boxes;
            internal HitByCar CarHit;
        }

        SandboxCalls sandbox;
        internal SandboxCalls Sandbox => sandbox ?? (sandbox = Calls());

        SandboxCalls Calls()
        {
            // The room decides who dies: a slider may make a head shot survivable.
            Export<Switch>("nm_set_headshot_kills")(0);
            return new SandboxCalls
            {
            StopTask = Export<Ask>("nm_agent_task_stop"),
            Catch = Export<CatchFall>("nm_agent_task_catch_fall"),
            Shot = Export<ShotTask>("nm_agent_task_shot_force"),
            Override = Export<SetOverride>("nm_agent_set_override"),
            Dead = Export<SetDead>("nm_agent_set_dead"),
            Limp = Export<Relax>("nm_agent_task_relax"),
            Boxes = Export<SetBoxes>("nm_world_set_boxes"),
            CarHit = Export<HitByCar>("nm_agent_car_hit")
            };
        }

        internal void ResumeBalance(IntPtr agent, IntPtr world)
        {
            Check(Sandbox.StopTask(agent));
            Check(balance(agent, world, IntPtr.Zero, IntPtr.Zero));
        }

        internal void TuneShot(IntPtr agent, bool reach)
        {
            Check(Sandbox.Override(agent, "shot", "stableHandsAndNeck", 1f));
            Check(Sandbox.Override(agent, "shot", "reachForWound", reach ? 1f : 0f));
            Check(Sandbox.Override(agent, "shot", "spinePainTwistMultiplier", reach ? .65f : .32f));
            Check(Sandbox.Override(agent, "shot", "headLookAtWoundMinTimer", reach ? .10f : .04f));
            Check(Sandbox.Override(agent, "shot", "headLookAtWoundMaxTimer", reach ? .45f : .12f));
        }

        static float Within(float value, float min, float max) =>
            float.IsNaN(value) ? min : Math.Min(max, Math.Max(min, value));

        IntPtr BuildFor(BodyTuning tuning)
        {
            var open = tuning.open;
            if (open?.partRadius?.Length != OpenTuning.Parts || open.partLength?.Length != OpenTuning.Parts || open.behaviour == null)
                throw new InvalidOperationException("Open Delirium++: tuning tables have the wrong size.");
            var own = Export<BuildCharacter>("nm_build_from_character")(character);
            if (own == IntPtr.Zero) throw new InvalidOperationException("Open Delirium++: build not created.");
            try
            {
                Check(Export<SetWeight>("nm_build_set_weight")(own, Within(tuning.mass, 30f, 220f)));
                var edit = Export<EditPart>("nm_build_edit_part");
                for (int i = 0; i < OpenTuning.Parts; i++)
                {
                    float radius = Within(open.partRadius[i], .35f, 2.5f), length = Within(open.partLength[i], .35f, 2.5f);
                    if (radius != 1f || length != 1f) Check(edit(own, i, 0f, 0f, 0f, radius, length));
                }
                return own;
            }
            catch
            {
                destroyBuild(own);
                throw;
            }
        }

        // Surfaces are global in the SDK; every fighter of the room shares them.
        void Surface(OpenTuning open) => Check(Export<SetSurface>("nm_set_surface")(0,
            Within(open.floorFriction, 0f, 5f), Within(open.floorBounce, 0f, 1f)));

        // Overrides reach behaviours started afterwards, so this runs before the balance task.
        void Override(IntPtr agent, OpenTuning open)
        {
            Check(Export<SetStrength>("nm_agent_set_strength")(agent, Within(open.strength, .1f, 10f)));
            var set = Export<SetOverride>("nm_agent_set_override");
            foreach (var p in open.behaviour)
                if (p != null && p.set)
                    Check(set(agent, p.message, p.name, Within(p.value, p.min, p.max)));
        }

        void Hold(IntPtr agent, OpenTuning open)
        {
            if (open.holdStiffness <= 0f) return;
            Check(Export<SetHold>("nm_agent_hold")(agent, "fb", open.holdStiffness, open.holdDamping, open.holdGravity));
        }
    }
}
