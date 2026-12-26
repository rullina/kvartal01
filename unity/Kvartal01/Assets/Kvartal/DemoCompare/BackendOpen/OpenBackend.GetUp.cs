using System;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendOpen
{
    // The SDK leaves getting up to the host's animation. The room has no clip, so it raises the lying
    // pose into the standing one and then puts a fresh fighter on the spot.
    public sealed partial class OpenBackend
    {
        // Seconds still before it is due to get up, and the hip height (m) under which it lies.
        const float LieSeconds = 1.5f, LyingPelvis = .55f;
        const int RiseTicks = 100;
        readonly float[] rest = new float[PartCount * 7], lying = new float[PartCount * 7];
        int rising;

        void Remember()
        {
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
                else if (rising == 0 && !down && grabbed < 0 && !carHere &&
                    sdk.Sandbox.ShouldGetUp(agent, LieSeconds) == 1 &&
                    sdk.Check(sdk.Snapshot(agent, lying, PartCount)) == PartCount &&
                    lying[2] < LyingPelvis) rising = 1;
                return Reply.Accept();
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
        }

        // How far the standing pose is from the one the world started with, along the floor.
        float ShiftX => lying[0] - rest[0];
        float ShiftY => lying[1] - rest[1];

        void FinishRise()
        {
            float x = ShiftX, y = ShiftY;
            sdk.CreatePair(out var nextWorld, out var nextAgent, tuning, x, y);
            sdk.DestroyPair(world, agent);
            world = nextWorld;
            agent = nextAgent;
            carHere = false;
            rising = 0;
        }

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
