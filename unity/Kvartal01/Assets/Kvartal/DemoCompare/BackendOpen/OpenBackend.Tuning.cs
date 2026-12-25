using System;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendOpen
{
    // The SDK has no health, so the adapter keeps it under ARSA's rule.
    public sealed partial class OpenBackend : ISandboxBody
    {
        const int Agility = 50;
        BodyTuning tuning;
        readonly float[] carBox = new float[13];
        float health = SandboxRules.FullHealth;
        bool down, carHere;

        public float Health => health;
        public bool Down => down;

        void Revive()
        {
            health = SandboxRules.FullHealth;
            down = carHere = false;
        }

        // Build settings need a new fighter, so this replaces the current one.
        public Reply Tune(BodyTuning next)
        {
            if (!Live || next?.open == null) return Invalid("Invalid tuning or world.");
            try
            {
                sdk.CreatePair(out var nextWorld, out var nextAgent, next);
                sdk.DestroyPair(world, agent);
                world = nextWorld;
                agent = nextAgent;
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            tuning = next;
            grabbed = -1;
            Revive();
            return Reply.Accept();
        }

        // wound is unused: the SDK's reaction comes from the push.
        public Reply Damage(int part, float amount, bool wound)
        {
            if (!Live || part < 0 || part >= PartCount || !(amount >= 0f) || float.IsInfinity(amount))
                return Invalid("Invalid part or damage.");
            used = true;
            health = Math.Max(0f, health - amount);
            if (down || health > SandboxRules.DownHealth) return Reply.Accept();
            down = true;
            try
            {
                sdk.Check(sdk.Sandbox.Dead(agent, 1));
                sdk.Check(sdk.Sandbox.Limp(agent, -1f, -1f));
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            return Reply.Accept();
        }

        public Reply Car(CarBox? box)
        {
            if (!Live) return Invalid("No active Open Delirium++ world.");
            try
            {
                if (!box.HasValue)
                {
                    if (carHere) sdk.Check(sdk.Sandbox.Boxes(world, null, 0));
                    carHere = false;
                    return Reply.Accept();
                }
                // The SDK's axes swap Y and Z.
                var b = box.Value;
                carBox[0] = b.Center.X; carBox[1] = b.Center.Z; carBox[2] = b.Center.Y;
                carBox[3] = -b.Rotation.X; carBox[4] = -b.Rotation.Z; carBox[5] = -b.Rotation.Y; carBox[6] = b.Rotation.W;
                carBox[7] = b.Half.X; carBox[8] = b.Half.Z; carBox[9] = b.Half.Y;
                carBox[10] = b.Velocity.X; carBox[11] = b.Velocity.Z; carBox[12] = b.Velocity.Y;
                sdk.Check(sdk.Sandbox.Boxes(world, carBox, 1));
                carHere = true;
                used = true;
                return Reply.Accept();
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
        }

        // The SDK reports a hit a few ticks after contact and reacts by itself.
        public Reply CarHit()
        {
            if (!Live) return Invalid("No active Open Delirium++ world.");
            if (down) return Reply.Accept();
            try { sdk.Check(sdk.Sandbox.CarHit(agent, world, Math.Max(health, 1f), Agility, 1, out _, out _)); }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            return Reply.Accept();
        }
    }
}
