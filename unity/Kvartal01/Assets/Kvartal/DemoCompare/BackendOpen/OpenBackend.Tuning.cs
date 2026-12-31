using System;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendOpen
{
    // The SDK has no health, so the adapter keeps it under ARSA's rule.
    public sealed partial class OpenBackend : ISandboxBody
    {
        const int Agility = 50;
        const float KnockSpeed = 2f;
        // Part, share of the car's speed, share of the body's mass the push stands for.
        static readonly (int part, float share, float weight)[] KnockParts =
            { (2, .9f, .1f), (5, .9f, .1f), (1, .7f, .15f), (4, .7f, .15f), (0, .45f, .3f), (10, .1f, .15f) };
        BodyTuning tuning;
        const int CarBoxes = 2;
        readonly float[] carBox = new float[13 * CarBoxes];
        float health = SandboxRules.FullHealth;
        bool down, carHere;
        readonly float[] assistCenter = new float[3], assistImpulse = new float[3];
        long legReactionUntil;

        public float Health => health;
        public bool Down => down;

        void Revive()
        {
            health = SandboxRules.FullHealth;
            down = carHere = false;
            DiscardPreparation();
            rising = 0;
            legReactionUntil = 0;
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
            pinPart = grabbed = -1;
            Revive();
            try { Remember(); }
            catch (InvalidOperationException e) { return Failed(e.Message); }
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
            legReactionUntil = 0;
            try
            {
                // Lying already, or half way up: it stays where it is.
                if (rising > 0) FinishRise();
                sdk.Check(sdk.Sandbox.Dead(agent, 1));
                sdk.Check(sdk.Sandbox.Limp(agent, -1f, -1f));
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            return Reply.Accept();
        }

        public Reply Car(CarBox[] boxes)
        {
            if (!Live) return Invalid("No active Open Delirium++ world.");
            try
            {
                if (boxes == null)
                {
                    if (carHere) sdk.Check(sdk.Sandbox.Boxes(world, null, 0));
                    carHere = false;
                    return Reply.Accept();
                }
                if (boxes.Length < 1 || boxes.Length > CarBoxes) return Invalid("Invalid car boxes.");
                // The SDK's axes swap Y and Z.
                for (int i = 0; i < boxes.Length; i++)
                {
                    var b = boxes[i];
                    int at = i * 13;
                    carBox[at] = b.Center.X; carBox[at + 1] = b.Center.Z; carBox[at + 2] = b.Center.Y;
                    carBox[at + 3] = -b.Rotation.X; carBox[at + 4] = -b.Rotation.Z;
                    carBox[at + 5] = -b.Rotation.Y; carBox[at + 6] = b.Rotation.W;
                    carBox[at + 7] = b.Half.X; carBox[at + 8] = b.Half.Z; carBox[at + 9] = b.Half.Y;
                    carBox[at + 10] = b.Velocity.X; carBox[at + 11] = b.Velocity.Z; carBox[at + 12] = b.Velocity.Y;
                }
                Array.Copy(boxes, over, boxes.Length);
                overCount = boxes.Length;
                sdk.Check(sdk.Sandbox.Boxes(world, carBox, boxes.Length));
                carHere = true;
                used = true;
                return Reply.Accept();
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
        }

        // Its own balance rides out a car and only slides along. Take the legs from under it instead:
        // it lets go, tries to catch the fall, and the car's low nose turns it over onto the hood.
        public Reply Knock(Vec3 velocity)
        {
            if (!Live || !velocity.IsFinite) return Invalid("No active Open Delirium++ world.");
            var flat = new Vec3(velocity.X, 0f, velocity.Z);
            float speed = Length(flat);
            if (speed < KnockSpeed) return Reply.Accept();
            legReactionUntil = 0;
            try
            {
                if (rising > 0) FinishRise();
                used = true;
                if (!down)
                {
                    sdk.Check(sdk.Sandbox.StopTask(agent));
                    sdk.Check(sdk.Sandbox.Catch(agent, IntPtr.Zero));
                }
                if (sdk.Check(sdk.Snapshot(agent, raw, PartCount)) != PartCount)
                    return Failed("Open Delirium++: Incomplete native snapshot.");
                float lift = Math.Min(3.5f, speed * .3f), mass = tuning?.mass ?? 75f;
                foreach (var (part, share, weight) in KnockParts)
                {
                    var at = new[] { raw[part * 7], raw[part * 7 + 1], raw[part * 7 + 2] };
                    var push = new[] { flat.X * share * mass * weight, flat.Z * share * mass * weight,
                        lift * mass * weight };
                    sdk.Check(sdk.Impulse(agent, part, at, push));
                }
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            return Reply.Accept();
        }

        // The SDK's shot reaction: it flinches, holds the wound and staggers, and stays up if it can.
        public Reply React(int part, float damage, Vec3 direction)
        {
            if (!Live || part < 0 || part >= PartCount || !direction.IsFinite)
                return Invalid("Invalid part or direction.");
            if (down) return Reply.Accept();
            try
            {
                if (rising > 0) FinishRise();
                if (sdk.Check(sdk.Snapshot(agent, raw, PartCount)) != PartCount)
                    return Failed("Open Delirium++: Incomplete native snapshot.");
                var at = new[] { raw[part * 7], raw[part * 7 + 1], raw[part * 7 + 2] };
                // Let a light thigh/shin hit reach for the wound briefly, then return to balance.
                // A car, a hard hit or a fall takes over from the short wound reaction.
                bool lightLeg = part >= 1 && part <= 6 && damage < 23f && health > 45f;
                bool arm = part >= 13;
                bool belowThigh = part == 2 || part == 3 || part == 5 || part == 6;
                // The stock task will keep twisting an arm or the neck for an unreachable hit.
                // Arena hands instead use a reach tested against the free arm's length.
                sdk.TuneShot(agent, !arm && !belowThigh && part != 11 && part != 12);
                float force = lightLeg || (arm && damage < 25f) ? 155f : 400f;
                legReactionUntil = lightLeg ? tick + 40 : 0;
                sdk.Check(sdk.Sandbox.Shot(agent, world, "*", part, at, Coordinates(direction), 100f + health, force));
                used = true;
                return Reply.Accept();
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
        }

        // The SDK reports a hit a few ticks after contact and reacts by itself.
        public Reply CarHit()
        {
            if (!Live) return Invalid("No active Open Delirium++ world.");
            if (down || rising > 0) return Reply.Accept();
            try { sdk.Check(sdk.Sandbox.CarHit(agent, world, Math.Max(health, 1f), Agility, 1, out _, out _)); }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            return Reply.Accept();
        }

        public Reply Assist(int part, Vec3 center, Vec3 impulse)
        {
            if (!Live || part < 0 || part >= PartCount || !center.IsFinite || !impulse.IsFinite ||
                Length(impulse) > 32f) return Invalid("Invalid Open Delirium++ assistance.");
            if (rising > 0) return Reply.Accept();
            assistCenter[0] = center.X; assistCenter[1] = center.Z; assistCenter[2] = center.Y;
            assistImpulse[0] = impulse.X; assistImpulse[1] = impulse.Z; assistImpulse[2] = impulse.Y;
            try { sdk.Check(sdk.Impulse(agent, part, assistCenter, assistImpulse)); }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            return Reply.Accept();
        }
    }
}
