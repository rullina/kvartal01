using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies
{
    /// <summary>
    /// Ragdoll pose snapshot from ragdoll_freezer.gd. The host calls <see cref="OnSkeletonUpdated"/> on skeleton update
    /// after simulation, when physics controls the bones. Capture once after <see cref="Arm"/>.
    /// </summary>
    public sealed class RagdollFreezer
    {
        public bool Active = true;
        public bool Armed { get; private set; }
        public bool Ready { get; private set; }
        /// <summary>Skeleton pose as an opaque host object containing bone transforms.</summary>
        public object Pose { get; private set; }
        public IReadOnlyList<IBodyBone> Watch = new IBodyBone[0];
        public readonly List<Vector3> WatchPos = new List<Vector3>();

        /// <summary>Pose captured.</summary>
        public event Action Captured;

        public void Arm()
        {
            Armed = true;
            Ready = false;
        }

        /// <param name="pose">Skeleton pose captured by the host during this update.</param>
        public void OnSkeletonUpdated(object pose)
        {
            if (!Armed || !Active) return;
            Pose = pose;
            WatchPos.Clear();
            foreach (var bone in Watch) WatchPos.Add(bone.Position);
            Armed = false;
            Ready = true;
            Captured?.Invoke();
        }
    }
}
