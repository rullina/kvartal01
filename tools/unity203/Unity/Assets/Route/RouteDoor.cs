using System;
using UnityEngine;

namespace Kvartal.Route
{
    [Serializable]
    public sealed class RouteDoor
    {
        public Transform leaf;
        public BoxCollider panel;
        public Vector3 hinge;
        public AudioSource source;
        public AudioClip opening, creak, shut;
        public int Direction { get; private set; }
        float from, angle, elapsed, duration;
        public bool Moving => elapsed < duration;

        public void Restore(int direction)
        {
            Direction = direction;
            elapsed = duration = 0;
            source.Stop();
            SetPose(direction*105);
        }

        public bool CanUse(Vector3 player)
        {
            if (Moving) return false;
            if (Direction==0) return Mathf.Abs(player.z-hinge.z)>.1f;
            return Mathf.Abs(player.z-hinge.z)>.36f &&
                !panel.bounds.ExpandXZ(RouteRun.Radius).Contains(player+Vector3.up);
        }

        public void Toggle(Vector3 player)
        {
            if (!CanUse(player)) return;
            from = angle;
            Direction = Direction != 0 ? 0 : player.z > hinge.z ? -1 : 1;
            duration = Direction == 0 ? .65f : .8f;
            elapsed = 0;
            source.PlayOneShot(Direction == 0 ? creak : opening, .55f);
            SetPose(angle);
        }

        public void Tick(Vector3 player)
        {
            if (!Moving) return;
            // Do not sweep a moving collider through the capsule. If the player
            // gets in the way while closing, return to the last open side.
            float t = Mathf.Min(duration, elapsed+RouteRun.Dt);
            float next = Mathf.SmoothStep(from, Direction*105, t/duration);
            var q = Quaternion.Euler(0,-next,0);
            var local = Quaternion.Inverse(q) * (player+Vector3.up-hinge);
            var nearest = new Vector3(Mathf.Clamp(local.x,0,1.16f), Mathf.Clamp(local.y,-1.135f,1.135f),0);
            if ((local-nearest).sqrMagnitude < .32f*.32f &&
                (Direction==0 || (player.z-hinge.z)*Direction>0))
            {
                if (Direction == 0)
                {
                    Direction = from>0 ? 1 : -1;
                    from = angle;
                    elapsed = 0;
                    duration = .8f;
                }
                return;
            }
            elapsed = t;
            SetPose(next);
            if (!Moving && Direction == 0) source.PlayOneShot(shut,.55f);
        }

        void SetPose(float value)
        {
            angle = value;
            var rotation = Quaternion.Euler(0,-angle,0);
            leaf.SetPositionAndRotation(hinge + rotation * new Vector3(.58f,0,0), rotation);
            panel.gameObject.layer = Direction != 0 && !Moving ? 9 : 0;
        }
    }

    static class RouteBounds
    {
        public static Bounds ExpandXZ(this Bounds b, float margin)
        {
            b.Expand(new Vector3(2*margin,0,2*margin));
            return b;
        }
    }
}
