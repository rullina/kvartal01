using System;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendOpen
{
    // The SDK leaves getting up to the host's animation. The room has no clip, so it raises the lying
    // pose into the standing one and then puts a fresh fighter on the spot.
    public sealed partial class OpenBackend
    {
        // It gets up after lying this long with its hips this low and slower than this (m per tick).
        // The SDK's own rule is not used: a car hit can leave it curled up or bracing for good.
        const int LieTicks = 90, RiseTicks = 100;
        const float LyingPelvis = .55f, StillStep = .005f;
        Vec3 lastPelvis;
        int still;
        // The car's boxes last passed to the world; only one right over the body keeps it down.
        readonly CarBox[] over = new CarBox[CarBoxes];
        int overCount;
        readonly float[] rest = new float[PartCount * 7], lying = new float[PartCount * 7];
        int rising;
        bool recoveryEnabled = true;

        float floorX, floorY;
        // Road actors call FollowGround every snapshot. After a rise they
        // start with one tile and grow on the same 40 m grid as they move.
        bool tiledFloor;
        readonly System.Collections.Generic.HashSet<(int, int)> floorTiles =
            new System.Collections.Generic.HashSet<(int, int)>();

        // The host supplies the most recent native pelvis, in Unity axes.
        public void FollowGround(Vec3 pelvis)
        {
            if (!Live || !pelvis.IsFinite) throw new InvalidOperationException("No valid Open ground position.");
            sdk.ExtendFloor(world, floorX, floorY, floorTiles, pelvis.X, pelvis.Z, tiledFloor);
        }

        void Remember()
        {
            floorTiles.Clear();
            floorX = floorY = 0f;
            tiledFloor = false;
            still = 0;
            if (sdk.Check(sdk.Snapshot(agent, rest, PartCount)) != PartCount)
                throw new InvalidOperationException("Open Delirium++: Incomplete native snapshot.");
        }

        // After a step, on the main thread: a living fighter that has lain still gets up.
        public Reply AfterStep()
        {
            if (!Live) return Invalid("No active Open Delirium++ world.");
            try
            {
                if (rising >= RiseTicks) FinishRise();
                else if (rising > 0 && prepareDuringRise) PrepareStandingBody(false);
                else if (rising == 0 && !down && grabbed < 0)
                {
                    if (sdk.Check(sdk.Snapshot(agent, lying, PartCount)) != PartCount)
                        return Failed("Open Delirium++: Incomplete native snapshot.");
                    var pelvis = At(lying, 0);
                    if (legReactionUntil > 0 && tick >= legReactionUntil)
                    {
                        legReactionUntil = 0;
                        if (pelvis.Y > .68f && !Covered(pelvis)) sdk.ResumeBalance(agent, world);
                    }
                    float x = pelvis.X - lastPelvis.X, y = pelvis.Y - lastPelvis.Y, z = pelvis.Z - lastPelvis.Z;
                    lastPelvis = pelvis;
                    if (!recoveryEnabled) return Reply.Accept();
                    still = pelvis.Y < LyingPelvis && x * x + y * y + z * z < StillStep * StillStep ? still + 1 : 0;
                    var delay = (int)(Math.Min(1f, Math.Max(0f, tuning?.recoveryDelay ?? 0f)) * 60f);
                    if (still >= LieTicks + delay && !Covered(pelvis)) rising = 1;
                }
                return Reply.Accept();
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
        }

        // Whether a car box stands over the spot, with room to rise beside it.
        bool Covered(Vec3 spot)
        {
            const float Room = .6f;
            if (!carHere) return false;
            for (int i = 0; i < overCount; i++)
            {
                var box = over[i];
                var q = box.Rotation;
                // The offset turned back into the box's own axes.
                float x = spot.X - box.Center.X, z = spot.Z - box.Center.Z;
                float ux = -q.X, uy = -q.Y, uz = -q.Z;
                float tx = 2f * (uy * z), ty = 2f * (uz * x - ux * z), tz = 2f * (-uy * x);
                float localX = x + q.W * tx + uy * tz - uz * ty;
                float localZ = z + q.W * tz + ux * ty - uy * tx;
                if (Math.Abs(localX) < box.Half.X + Room && Math.Abs(localZ) < box.Half.Z + Room) return true;
            }
            return false;
        }

        // How far the standing pose is from the one the world started with, along the floor.
        float ShiftX => lying[0] - rest[0];
        float ShiftY => lying[1] - rest[1];

        IntPtr preparedWorld, preparedAgent;
        int preparedSteps;

        void DiscardPreparation()
        {
            if (preparedAgent != IntPtr.Zero) sdk.DestroyPair(preparedWorld, preparedAgent);
            preparedWorld = preparedAgent = IntPtr.Zero;
            preparedSteps = 0;
        }

        // While rising we only show the interpolated pose. Warm its replacement
        // on the main thread, one native step per tick, without touching the
        // live lying body. An interrupt still needs the full standing pose now.
        void PrepareStandingBody(bool finish)
        {
            if (preparedSteps == OpenSdk.WarmupSteps) return;
            try
            {
                if (preparedAgent == IntPtr.Zero)
                    sdk.CreatePair(out preparedWorld, out preparedAgent, tuning, ShiftX, ShiftY, warmUp: false, tiled: true);
                do
                {
                    sdk.Check(sdk.Step(preparedAgent, preparedWorld, 1f / 60));
                    preparedSteps++;
                } while (finish && preparedSteps < OpenSdk.WarmupSteps);
            }
            catch
            {
                DiscardPreparation();
                throw;
            }
        }

        void FinishRise()
        {
            float x = ShiftX, y = ShiftY;
            IntPtr nextWorld, nextAgent;
            if (prepareDuringRise)
            {
                PrepareStandingBody(true);
                nextWorld = preparedWorld;
                nextAgent = preparedAgent;
                preparedWorld = preparedAgent = IntPtr.Zero;
                preparedSteps = 0;
            }
            else sdk.CreatePair(out nextWorld, out nextAgent, tuning, x, y);
            sdk.DestroyPair(world, agent);
            floorTiles.Clear();
            tiledFloor = prepareDuringRise;
            floorX = OpenSdk.FloorCentre(x, tiledFloor);
            floorY = OpenSdk.FloorCentre(y, tiledFloor);
            world = nextWorld;
            agent = nextAgent;
            carHere = false;
            rising = 0;
            still = 0;
        }

        // While rising the native agent still lies, so a ray meets the shown pose: a ball per part.
        Reply ProbeRising(Vec3 from, Vec3 delta, float length)
        {
            const float Radius = .13f;
            var shown = new float[PartCount * 7];
            RisingPose(shown);
            float dx = delta.X / length, dy = delta.Y / length, dz = delta.Z / length, nearest = length;
            int part = -1;
            for (int i = 0; i < PartCount; i++)
            {
                var centre = At(shown, i);
                float x = centre.X - from.X, y = centre.Y - from.Y, z = centre.Z - from.Z;
                float along = x * dx + y * dy + z * dz;
                float inside = Radius * Radius - (x * x + y * y + z * z - along * along);
                if (inside < 0f) continue;
                float half = (float)Math.Sqrt(inside), entry = Math.Max(0f, along - half);
                if (along + half < 0f || entry > nearest) continue;
                nearest = entry;
                part = i;
            }
            if (part < 0) return Reply.Reject(Status.Miss, "The ray missed the dummy.");
            return Reply.Hit(new ContactEvent(part,
                new Vec3(from.X + dx * nearest, from.Y + dy * nearest, from.Z + dz * nearest)));
        }

        // A hit ends the rise; it lands on the same part of the standing fighter, at its middle.
        Vec3 EndRise(int part)
        {
            FinishRise();
            if (sdk.Check(sdk.Snapshot(agent, raw, PartCount)) != PartCount)
                throw new InvalidOperationException("Open Delirium++: Incomplete native snapshot.");
            return At(raw, part);
        }

        Reply StrikeRising(ContactCommand command, int? expectedPart, Vec3 impulse)
        {
            int part;
            if (expectedPart.HasValue) part = expectedPart.Value;
            else
            {
                var seen = Probe(command.From, command.To);
                if (!seen.Ok) return seen;
                part = seen.Event.Value.PartId;
            }
            var at = EndRise(part);
            sdk.Check(sdk.Impulse(agent, part, Coordinates(at), Coordinates(impulse)));
            return Reply.Hit(new ContactEvent(part, at));
        }

        static Vec3 At(float[] pose, int part) => new Vec3(pose[part * 7], pose[part * 7 + 2], pose[part * 7 + 1]);

        // Every part swings about the pelvis, so limbs keep their length on the way up.
        void RisingPose(float[] into)
        {
            float t = rising / (float)RiseTicks;
            t = t * t * (3f - 2f * t);
            float x = ShiftX, y = ShiftY;
            float px = lying[0], py = lying[1], pz = lying[2] + (rest[2] - lying[2]) * t;
            for (int i = 0; i < PartCount; i++)
            {
                int j = i * 7;
                float ax = lying[j] - lying[0], ay = lying[j + 1] - lying[1], az = lying[j + 2] - lying[2];
                float bx = rest[j] - rest[0], by = rest[j + 1] - rest[1], bz = rest[j + 2] - rest[2];
                float a = (float)Math.Sqrt(ax * ax + ay * ay + az * az);
                float b = (float)Math.Sqrt(bx * bx + by * by + bz * bz);
                float cx = ax + (bx - ax) * t, cy = ay + (by - ay) * t, cz = az + (bz - az) * t;
                float c = (float)Math.Sqrt(cx * cx + cy * cy + cz * cz);
                float length = c > 1e-5f ? (a + (b - a) * t) / c : 0f;
                into[j] = px + cx * length;
                into[j + 1] = py + cy * length;
                into[j + 2] = pz + cz * length;
                float dot = 0f, norm = 0f;
                for (int k = 3; k < 7; k++) dot += lying[j + k] * rest[j + k];
                float sign = dot < 0f ? -1f : 1f;
                for (int k = 3; k < 7; k++)
                {
                    into[j + k] = lying[j + k] + (sign * rest[j + k] - lying[j + k]) * t;
                    norm += into[j + k] * into[j + k];
                }
                norm = (float)Math.Sqrt(norm);
                for (int k = 3; k < 7; k++) into[j + k] /= norm;
            }
            // The end of the rise meets the fresh fighter exactly.
            if (rising >= RiseTicks)
                for (int i = 0; i < PartCount; i++)
                {
                    into[i * 7] = rest[i * 7] + x;
                    into[i * 7 + 1] = rest[i * 7 + 1] + y;
                }
        }
    }
}
