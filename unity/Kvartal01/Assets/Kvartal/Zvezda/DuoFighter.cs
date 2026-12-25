#if !I13_PORTABLE
using System;
using Kvartal.Contracts;
using Kvartal.DemoReactions;
using UnityEngine;

namespace Kvartal.I13
{
    // World coordinates = Origin + the SDK pose after the existing axis conversion.
    // No shared native world, global current target or transfer of bones across engines.
    internal sealed class DuoFighter : IDisposable
    {
        public readonly NativeBody Body;
        public readonly Officer Rig;
        public readonly Vector3 Spawn;
        public readonly Vector3 Origin;
        public readonly bool Open;
        readonly GameObject root;

        public DuoFighter(bool open, Vector3 spawn, Action<DuoFighter,int,BulletHitInfo> shot)
        {
            Open = open;
            Spawn = spawn;
            Body = new NativeBody(open, 1301, baseline:true);
            try
            {
                Origin = spawn - Vector3.Scale(Body.P[0], new Vector3(1,0,1));
                root = new GameObject("D2 · " + Body.Name);
                var skin = SwatRig.Create(root.transform);
                skin.enabled = false;
                skin.BindPose();
                skin.Rifle.gameObject.SetActive(false);
                Rig = new Officer(root.transform, Body, (slot,hit) => shot(this,slot,hit));
                Rig.Apply(Body, Origin, 0, 0, nativeArms:true);
            }
            catch { Dispose(); throw; }
        }

        public void Step(DuoDrive.Sample car)
        {
            Body.Car(car.Pose, Origin, car.Velocity, car.Spin, car.Com, true);
            Body.Step();
            Rig.Apply(Body, Origin, 0, 0, nativeArms:true);
        }

        public void Dispose()
        {
            if (root)
            {
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
            }
            Body.Dispose();
        }
    }
}
#endif
