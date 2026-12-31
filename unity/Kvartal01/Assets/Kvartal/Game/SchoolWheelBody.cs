#if KVARTAL_ONE_MAP
using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.DemoCompare.Contracts;
using Kvartal.Vehicles.Drive;

namespace Kvartal.Game
{
    // Live native part frames in school axes. Nominal shell sizes in metres from
    // ActorView/MannequinSkin.Build, IDs from Contracts/Tuning and NativePoseMap.
    // A short chain of overlapping spheres approximates each rounded segment.
    internal sealed class SchoolWheelBody
    {
        enum Part { Pelvis, Spine, Chest, Neck, Head, Arm, Forearm, Hand, Thigh, Shin, Foot, ExtraSpine, Clavicle }
        static readonly Part[] Arsa =
        {
            Part.Pelvis, Part.Spine, Part.Chest, Part.Neck, Part.Head,
            Part.Arm, Part.Forearm, Part.Hand, Part.Arm, Part.Forearm, Part.Hand,
            Part.Thigh, Part.Shin, Part.Foot, Part.Thigh, Part.Shin, Part.Foot
        };
        static readonly Part[] Open =
        {
            Part.Pelvis, Part.Thigh, Part.Shin, Part.Foot, Part.Thigh, Part.Shin, Part.Foot,
            Part.Spine, Part.ExtraSpine, Part.ExtraSpine, Part.Chest, Part.Neck, Part.Head,
            Part.Clavicle, Part.Arm, Part.Forearm, Part.Hand,
            Part.Clavicle, Part.Arm, Part.Forearm, Part.Hand
        };

        readonly List<SupportBall> balls = new List<SupportBall>(128);

        internal bool Publish(WheelSupportSet set, int roadId, NativeSnapshot frame, Vector3 lane, int excludedParts = 0)
        {
            set.Remove(roadId);
            balls.Clear();
            if (!SchoolPose.TryMeasure(frame, out var pose) || !pose.Grounded ||
                Math.Abs(pose.TorsoUp) > .75f || string.IsNullOrWhiteSpace(frame.Revision) ||
                !(lane.LengthSquared() < float.PositiveInfinity)) return false;
            var parts = frame.BackendId == "arsa" ? Arsa : Open;
            foreach (var p in frame.Parts)
            {
                if ((excludedParts & (1 << p.PartId)) != 0) continue;
                if (!p.Orientation.HasValue || !p.Orientation.Value.IsUnit) return false;
                var q = p.Orientation.Value;
                var rotation = new Quaternion(q.X, q.Y, q.Z, q.W);
                var center = new Vector3(p.Position.X, p.Position.Y, p.Position.Z);
                int id = p.PartId;
                switch (parts[id])
                {
                    case Part.Pelvis: Add(Vector3.UnitX, .060f, .100f); break;
                    case Part.Spine: Add(Vector3.UnitX, .055f, .095f); break;
                    case Part.Chest:
                        Add(Vector3.UnitX, .095f, .110f, -.035f);
                        Add(Vector3.UnitX, .095f, .110f, .035f);
                        break;
                    case Part.Neck: Add(Vector3.UnitY, 0, .060f); break;
                    case Part.Head: Add(Vector3.UnitY, .020f, .105f); break;
                    case Part.Arm: Add(Vector3.UnitY, .0775f, .065f); break;
                    case Part.Forearm: Add(Vector3.UnitY, .070f, .0525f); break;
                    case Part.Hand: Add(Vector3.UnitY, .035f, .040f); break;
                    case Part.Thigh: Add(Vector3.UnitY, .120f, .080f); break;
                    case Part.Shin: Add(Vector3.UnitY, .117f, .063f); break;
                    case Part.Foot: Add(Vector3.UnitZ, .0675f, .050f); break;
                    // Additional Open anchors have no shell. Use conservative joint cores.
                    case Part.ExtraSpine: Add(Vector3.UnitY, 0, .080f); break;
                    case Part.Clavicle: Add(Vector3.UnitY, 0, .050f); break;
                }

                void Add(Vector3 axis, float half, float radius, float y = 0)
                {
                    Vector3 line = Vector3.Transform(axis, rotation);
                    Vector3 origin = center + Vector3.Transform(Vector3.UnitY * y, rotation);
                    int steps = (int)Math.Ceiling(2 * half / radius);
                    for (int i = 0; i <= steps; i++)
                    {
                        var local = origin + line * (steps == 0 ? 0 : half * (2f * i / steps - 1f));
                        // The flat native floor carries the reaction. Exclude elevated limbs.
                        if (local.Y - radius > .075f || local.Y + radius <= 0) continue;
                        var world = local + lane;
                        balls.Add(new SupportBall(id, new Vector3(world.X, world.Y, -world.Z), radius));
                    }
                }
            }
            if (balls.Count == 0) return false;
            set.Replace(roadId, balls);
            return true;
        }
    }
}
#endif
