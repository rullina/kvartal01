using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies
{
    /// <summary>
    /// Снимок позы рэгдолла (порт ragdoll_freezer.gd). Хост вызывает <see cref="OnSkeletonUpdated"/> на обновлении скелета
    /// после симулятора: тогда позы костей отдаёт физика, а не анимация. Снимок происходит один раз после <see cref="Arm"/>.
    /// </summary>
    public sealed class RagdollFreezer
    {
        public bool Active = true;
        public bool Armed { get; private set; }
        public bool Ready { get; private set; }
        /// <summary>Поза скелета: непрозрачный для логики объект хоста (набор трансформаций костей).</summary>
        public object Pose { get; private set; }
        public IReadOnlyList<IBodyBone> Watch = new IBodyBone[0];
        public readonly List<Vector3> WatchPos = new List<Vector3>();

        /// <summary>Поза снята.</summary>
        public event Action Captured;

        public void Arm()
        {
            Armed = true;
            Ready = false;
        }

        /// <param name="pose">Поза скелета, снятая хостом на этом обновлении.</param>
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
