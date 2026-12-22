#if !I13_PORTABLE
using System.Collections.Generic;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.I13
{
    // Record the last close pass of the actual chassis. Replay poses relative to the same
    // marker in both worlds. Neither a second physical car nor a second impulse is needed.
    internal sealed class DuoDrive
    {
        // Value copies only. No live Transform or shared buffer in the history.
        public readonly struct Wheels
        {
            readonly Pose fl, rl, fr, rr;
            public Wheels(NivaPilotCar car)
            {
                fl = car.WheelLocalPose(0);
                rl = car.WheelLocalPose(1);
                fr = car.WheelLocalPose(2);
                rr = car.WheelLocalPose(3);
            }
            public Pose this[int i] => i switch {
                0 => fl, 1 => rl, 2 => fr, 3 => rr,
                _ => throw new System.ArgumentOutOfRangeException(nameof(i))
            };
        }

        public readonly struct Sample
        {
            public readonly Pose Pose;
            public readonly Vector3 Velocity, Spin, Com;
            public readonly Wheels WheelPoses;
            public Sample(Pose pose, Vector3 velocity, Vector3 spin, Vector3 com, Wheels wheelPoses)
            {
                Pose = pose; Velocity = velocity; Spin = spin; Com = com;
                WheelPoses = wheelPoses;
            }
            public Sample Shift(Vector3 delta) =>
                new Sample(new Pose(Pose.position + delta, Pose.rotation), Velocity, Spin, Com + delta, WheelPoses);
        }

        readonly Queue<Sample> history = new Queue<Sample>();
        readonly List<Sample> recording = new List<Sample>();
        Vector3 reference;
        int remaining, cursor = -1;

        public void Observe(Sample current, Vector3 left, Vector3 right)
        {
            history.Enqueue(current);
            if (history.Count > 120) history.Dequeue();
            if (remaining > 0)
            {
                recording.Add(current.Shift(-reference));
                remaining--;
                return;
            }
            var p = current.Pose.position;
            var nearest = (p-left).sqrMagnitude < (p-right).sqrMagnitude ? left : right;
            if ((p-nearest).sqrMagnitude > 9 || Vector3.Dot(current.Velocity, nearest-p) <= 0 ||
                current.Velocity.sqrMagnitude < 1) return;
            reference = nearest;
            recording.Clear();
            foreach (var s in history) recording.Add(s.Shift(-reference));
            remaining = 90;
        }

        public bool Recording => remaining > 0;
        public bool Ready => recording.Count > 0 && remaining == 0;
        public bool Playing => cursor >= 0;
        public void Stop()
        {
            cursor = -1;
            history.Clear();
            if (Recording) recording.Clear();
            remaining = 0;
        }
        public void Replay() { if (Ready) cursor = 0; }

        public Sample Next()
        {
            var s = recording[cursor++];
            if (cursor == recording.Count) Stop();
            return s;
        }
    }
}
#endif
