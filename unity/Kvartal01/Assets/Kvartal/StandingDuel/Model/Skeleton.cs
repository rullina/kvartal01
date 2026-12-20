using System;
using System.Numerics;
using static System.MathF;
using static Kvartal.Duel.Motion;

namespace Kvartal.Duel
{
    // Only the swinging foot is integrated. The other ankle stays in world space, including turns.
    internal sealed class Footwork
    {
        public Vector3 Left, RightFoot;
        public float LeftYaw, RightYaw;
        public bool LeftAirborne => phase > 0 && left;
        Vector3 origin, destination;
        bool left;
        float phase, startYaw, turn;

        public Footwork(Fighter f)
        {
            LeftYaw = RightYaw = f.Yaw;
            Left = Anchor(f, -1);
            RightFoot = Anchor(f, 1);
        }

        static Vector3 Anchor(Fighter f, int side) => f.Root + Up * .104f +
            side * (Right(f.Yaw) * .157f - f.Facing * .162f);

        public void Advance(Fighter f)
        {
            if (f.Down) return;
            var l = Anchor(f, -1);
            var r = Anchor(f, 1);
            bool kick = f.Strike == Strike.Kick;
            if (phase <= 0)
            {
                float dl = Vector3.Distance(l, Left), dr = Vector3.Distance(r, RightFoot);
                if (kick ? dr < .055f : Max(dl, dr) < .09f) return;
                left = !kick && dl + .00001f >= dr;
                origin = left ? Left : RightFoot;
                startYaw = left ? LeftYaw : RightYaw;
                turn = Atan2(Sin(f.Yaw - startYaw), Cos(f.Yaw - startYaw));
                destination = (left ? l : r) + Limit(f.Velocity * .135f, .19f);
            }
            phase = Min(1, phase + Bout.Dt * (8 + 1.9f * f.Velocity.Length()));
            var ankle = Vector3.Lerp(origin, destination, Ease(phase)) + Up * (.055f * Sin(PI * phase));
            float angle = startYaw + turn * Ease(phase);
            if (left) { Left = ankle; LeftYaw = angle; }
            else { RightFoot = ankle; RightYaw = angle; }
            if (phase >= 1) phase = 0;
        }
    }

    public struct Limb
    {
        public Vector3 Start, Joint, End;
        // D2 two-link solution. The hand extends the forearm to the centre of the glove.
        public static Limb Solve(Vector3 root, Vector3 target, Vector3 pole, float a, float b)
        {
            Vector3 offset = target - root;
            Vector3 axis = offset.LengthSquared() < .000001f ? Up : Vector3.Normalize(offset);
            float d = Math.Clamp(offset.Length(), Abs(a - b) + .003f, a + b - .002f);
            Vector3 bend = pole - Vector3.Dot(pole, axis) * axis;
            if (bend.LengthSquared() < .000001f)
                bend = Vector3.Cross(axis, Abs(axis.Y) > .9f ? Vector3.UnitX : Up);
            float along = (a * a - b * b + d * d) / (2 * d);
            return new Limb {
                Start = root, End = root + axis * d,
                Joint = root + axis * along + Vector3.Normalize(bend) * Sqrt(Max(0, a * a - along * along))
            };
        }
    }

    // Pose, swept volumes and rendering use the same world-space landmarks.
    public struct Skeleton
    {
        public Vector3 Pelvis, Chest, Head;
        public Limb Left, RightArm, FrontLeg, RearLeg;
        public float Hips, Shoulders, Tilt;
        public Vector3 Tip(Strike s) => s == Strike.Kick ? RearLeg.End :
            s == Strike.Jab ? Left.End : RightArm.End;

        internal static Skeleton Sample(Fighter f)
        {
            float load = f.Strike == Strike.None ? 0 : Ease(f.Age / f.Load);
            float extend = f.Reach * (1 - f.Withdrawal);
            float coil = load * (1 - f.Reach) * (1 - f.Withdrawal);
            float kick = f.Strike == Strike.Kick ? extend + coil : 0;
            float sign = f.Strike == Strike.Jab ? 1 : -1;
            float fall = Ease(f.FallTime / .53f);
            var forward = f.Facing;
            var right = Right(f.Yaw);
            var tilt = f.FallDirection * fall;
            Vector3 shift = forward * (.091f * extend - .032f * coil - .045f * f.Flinch) -
                right * (.091f * kick + .029f * sign * extend);
            var s = new Skeleton {
                Hips = f.Yaw + .13f + sign * (.32f * extend - .12f * coil),
                Shoulders = f.Yaw + .18f + sign * (.62f * extend - .21f * coil),
                Tilt = fall * 1.48f,
                Pelvis = f.Root + shift + tilt * .49f
            };
            var axis = Right(s.Hips);
            var left = f.Feet.Left;
            var rear = Vector3.Lerp(f.Feet.RightFoot, f.Root + right * .108f + forward * .29f + Up * .77f, kick);
            if (f.Strike == Strike.Kick)
                rear = Vector3.Lerp(rear, f.Root + forward * 1.01f + right * (.035f + f.Error) +
                    Up * (1.23f + f.Pitch * .26f), extend);

            // Lower the hips before the leg would need to stretch to reach a planted sole.
            float height = Min(.806f - .022f * coil - .075f * f.Flinch,
                MaxHeight(s.Pelvis - axis * .088f, left));
            if (kick == 0) height = Min(height, MaxHeight(s.Pelvis + axis * .088f, rear));
            s.Pelvis.Y = height * (1 - fall) + .155f * fall;
            s.FrontLeg = Limb.Solve(s.Pelvis - axis * .088f, left, forward - right * .24f, .399f, .397f);
            s.RearLeg = Limb.Solve(s.Pelvis + axis * .088f, rear, forward + right * .26f + Up * kick * 1.9f, .399f, .397f);
            var spine = Up * Cos(s.Tilt) + f.FallDirection * Sin(s.Tilt);
            s.Chest = s.Pelvis + spine * .424f +
                forward * (.042f + .058f * extend - .096f * kick - .115f * f.Flinch);
            s.Head = s.Chest + spine * .337f + forward * (.048f - .076f * f.Flinch);
            s.Left = s.Arm(f, -1, coil, extend);
            s.RightArm = s.Arm(f, 1, coil, extend);
            return s;
        }

        static float MaxHeight(Vector3 hip, Vector3 ankle) =>
            ankle.Y + Sqrt(Max(.18f, .793f * .793f - Flat(hip - ankle).LengthSquared()));

        Limb Arm(Fighter f, int side, float coil, float extend)
        {
            Vector3 right = Right(f.Yaw) * side;
            var front = f.Facing;
            var shoulder = Chest + Right(Shoulders) * (.21f * side) + Up * .107f;
            var idle = Chest + right * .251f + Up * .174f + front * (side < 0 ? .354f : .277f);
            var high = Chest + right * .087f + Up * .405f + front * .324f;
            var low = Chest + right * .081f - Up * .105f + front * .297f;
            var hand = idle + (high - idle) * f.High + (low - idle) * f.Low;
            hand -= (front * .087f + Up * .057f) * f.ArmKick;
            bool striking = side < 0 ? f.Strike == Strike.Jab : f.Strike == Strike.Cross;
            if (striking)
            {
                hand += (Up * .118f - right * .085f + front * .037f) * coil;
                var aim = Chest + front * .79f + right * (.024f + f.Error) +
                    Up * (.36f + Math.Clamp(f.Pitch, -.85f, .6f) * .86f);
                hand = Vector3.Lerp(hand, aim, extend) - front * (.045f * f.HandShock);
            }
            hand = Vector3.Lerp(hand, Chest + right * .38f + Up * .04f, Unit(Tilt));
            return Limb.Solve(shoulder, hand, right * .39f - Up + front * .17f, .286f, .36f);
        }
    }
}
