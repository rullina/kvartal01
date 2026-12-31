using System.Collections.Generic;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Game.Injuries;
using UnityEngine;

namespace Kvartal.Game.WoundVisuals
{
    // The same nearest triangle as the stain, independent of blood settings and decal recycling.
    internal readonly struct SkinPoint
    {
        readonly int a, b, c;
        readonly Vector3 weights;

        public SkinPoint(List<Vector3> world, List<int> faces, StainProjection.Contact hit)
        {
            a = faces[hit.Face];
            b = faces[hit.Face + 1];
            c = faces[hit.Face + 2];
            Vector3 x = world[b] - world[a], y = world[c] - world[a], p = hit.Point - world[a];
            float area = Vector3.Dot(hit.Normal, Vector3.Cross(x, y));
            float v = Vector3.Dot(hit.Normal, Vector3.Cross(p, y)) / area;
            float w = Vector3.Dot(hit.Normal, Vector3.Cross(x, p)) / area;
            weights = new Vector3(1 - v - w, v, w);
        }

        public Vector3 At(List<Vector3> pose) => pose[a] * weights.x + pose[b] * weights.y + pose[c] * weights.z;
    }

    // Run after actor poses and the predator animation anchors, before replay observations.
    [DefaultExecutionOrder(9100)]
    public sealed class ArrowContacts : MonoBehaviour
    {
        D1Session session;
        WoundSystem wounds;
        StainSurface surface;
        readonly Dictionary<SkinnedMeshRenderer, List<Vector3>> poses = new();
        readonly List<List<Vector3>> buffers = new();

        internal void Bind(D1Session weapons, WoundSystem system)
        {
            session = weapons;
            wounds = system;
            session.BindArrowWounds(Attach);
        }

        ArrowWound Attach(Collider host, Vector3 point)
        {
            var target = wounds.Carrier(host.transform);
            if (target == null) return null;
            int life = target.Generation;
            surface ??= new StainSurface();
            var skin = surface.Find(target.Root, point, null, out _, out var hit);
            var mesh = skin ? skin.sharedMesh : null;
            Vector3? Position()
            {
                if (!skin || !mesh || skin.sharedMesh != mesh || !skin.gameObject.activeInHierarchy) return null;
                // One skin sample per renderer per frame, even with interleaved hits on several actors.
                if (!poses.TryGetValue(skin, out var pose))
                {
                    if (buffers.Count == poses.Count) buffers.Add(new List<Vector3>());
                    pose = buffers[poses.Count];
                    surface.Sample(skin, pose);
                    poses.Add(skin, pose);
                }
                return skin.transform.TransformPoint(hit.At(pose));
            }
            var segment = host.GetComponent<SwatSegment>();
            System.Func<System.Action> hold = segment ? segment.HoldWallPin : null;
            return new ArrowWound(target.Root, () => life == target.Generation, Position, hold);
        }

        void LateUpdate()
        {
            poses.Clear();
            if (session) session.PoseArrows();
        }

        void OnDestroy()
        {
            if (session) session.BindArrowWounds(null);
            surface?.Release();
        }
    }
}
