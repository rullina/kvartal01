using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Game.PredatorArt;
using UnityEngine;

namespace Kvartal.Game.Predators
{
    // Project a solved pose onto the existing combat anchors and optional Generic Shepherd.
    // The scene root stays upright for terrain queries. The visual holder rotates about the torso.
    internal sealed class PredatorBodyView
    {
        readonly PredatorVisual art;
        readonly Transform root, holder;
        readonly Transform[] rig;
        readonly Transform[] skin;
        readonly Quaternion[] rest;
        readonly float scale;
        readonly CapsuleCollider[] legs = null;
        bool engaged;
        static readonly int[] Thigh = { 25, 31, 42, 48 };

        internal PredatorBodyView(PredatorVisual art, bool wolf)
        {
            this.art = art;
            holder = art.transform;
            root = holder.parent;
            scale = wolf ? 1.17f : 1;
            var paths = AnimalRigPaths.ProceduralBonePaths;
            rig = new Transform[paths.Count];
            for (int i = 0; i < paths.Count; i++)
                rig[i] = holder.Find(paths[i]);
            if (art.UsesShepherd)
            {
                var imported = AnimalRigPaths.ShepherdSkinBonePaths;
                for (int c = 0; c < holder.childCount; ++c)
                {
                    Transform prefab = holder.GetChild(c);
                    if (!prefab.Find(AnimalRigPaths.ShepherdSkinRootPath)) continue;
                    var nodes = new Transform[imported.Count];
                    bool complete = true;
                    for (int i = 0; i < nodes.Length; i++)
                    {
                        nodes[i] = prefab.Find(imported[i]);
                        if (!nodes[i]) { complete = false; break; }
                    }
                    if (complete) { skin = nodes; rest = new Quaternion[nodes.Length]; }
                    break;
                }
                if (skin == null) Debug.LogWarning("KV-ANIMAL Shepherd mapping changed. Only torso overlay available.");
            }
#if KVARTAL_ONE_MAP
            // Supplement existing two chassis triggers for ballistics. The same parent
            // IBulletTarget, damage ledger and shot ID handle these contacts once.
            legs = new CapsuleCollider[8];
            for (int i = 0; i < legs.Length; ++i)
            {
                var segment = new GameObject("Leg contact " + i)
                    { layer = CollisionLayers.ToUnityLayer(CollisionLayers.Hitbox) };
                int j = 9 + (i / 2) * 4 + (i % 2) + 1;
                segment.transform.SetParent(rig[j], false);
                var shape = legs[i] = segment.AddComponent<CapsuleCollider>();
                shape.direction = 1;
                shape.isTrigger = true;
                shape.radius = .043f * scale;
                shape.enabled = false;
            }
#endif
        }

        internal int StruckLeg(IBulletCollider contact)
        {
            if (contact is UnityBulletCollider hit && hit.Collider && legs != null)
                for (int i = 0; i < legs.Length; i++)
                    if (hit.Collider == legs[i]) return i / 2;
            return -1;
        }

        internal void UpdateContacts(bool enabled)
        {
            if (legs == null) return;
            for (int i = 0; i < legs.Length; ++i)
            {
                var shape = legs[i];
                if (!shape) continue;
                shape.enabled = enabled;
                if (!enabled) continue;
                // The imported rear foot is 16.6 cm forward of the procedural bind point.
                // Follow the actual visible chain after the animator and native overlay.
                int leg = i / 2;
                int j = (skin == null ? 9 + leg * 4 : Thigh[leg]) + 1 + i % 2;
                var chain = skin ?? rig;
                Vector3 a = chain[j].position, b = chain[j+1].position;
                shape.transform.SetPositionAndRotation((a + b) * .5f, Quaternion.FromToRotation(Vector3.up, b - a));
                shape.height = (a - b).magnitude + shape.radius * 1.2f;
            }
        }

        internal void Release()
        {
            if (!engaged || !art) return;
            engaged = false;
            holder.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            art.ResetPose();
        }

        internal void Apply(PredatorResponse motion, float dt)
        {
            holder.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            art.Pose(0, false, false, 0, false, dt);
            art.Suspend();
            if (skin != null)
            {
                for (int i = 0; i < skin.Length; i++)
                    if (!engaged) rest[i] = skin[i].localRotation;
                    else skin[i].localRotation = rest[i];
            }
            engaged = true;
            float blend = Mathf.SmoothStep(0, 1, motion.Weight);
            var body = motion.Body;
            Vector3 offset = root.position - body.Feet;
            Quaternion basis = root.rotation;
            Quaternion torso = body.Rotation(0) * Quaternion.Inverse(motion.InitialTorso) * basis;
            Quaternion turn = Quaternion.Slerp(basis, torso, blend);
            Vector3 pivot = Vector3.Lerp(art.Body.position, offset + body.Position(0), blend);
            holder.SetPositionAndRotation(pivot - turn * art.Body.localPosition, turn);
            Quaternion head = body.Rotation(1) * Quaternion.Inverse(motion.InitialHead) * basis;
            art.Head.SetPositionAndRotation(Vector3.Lerp(art.Head.position, offset + body.Position(1), blend),
                Quaternion.Slerp(art.Head.rotation, head, blend));
            if (skin != null)
            {
                var neck = skin[6];
                neck.rotation = Quaternion.Slerp(neck.rotation, head * Quaternion.Inverse(turn) * neck.rotation, blend);
            }
            for (int leg = 0; leg < 4; ++leg)
            {
                int part = 2 + 3 * leg, j = 9 + 4 * leg;
                Vector3 upper = body.Rotation(part) * Vector3.up;
                Vector3 lower = body.Rotation(part+1) * Vector3.up;
                Vector3 elbow = offset + body.Position(part) - upper * (.095f * scale);
                Vector3 ankle = offset + body.Position(part+1) - lower * (.07f * scale);
                Vector3 foot = offset + body.Position(part+2);
                // All four procedural leg points are siblings. Rotate first, then move endpoints.
                Aim(rig[j], rig[j+1], elbow, blend);
                rig[j+1].position = Vector3.Lerp(rig[j+1].position, elbow, blend);
                Aim(rig[j+1], rig[j+2], ankle, blend);
                rig[j+2].position = Vector3.Lerp(rig[j+2].position, ankle, blend);
                Aim(rig[j+2], rig[j+3], foot, blend);
                rig[j+3].SetPositionAndRotation(Vector3.Lerp(rig[j+3].position, foot, blend),
                    Quaternion.Slerp(rig[j+3].rotation, body.Rotation(part+2), blend));
                if (skin == null) continue;
                // The imported chain is hierarchical. Preserve its measured lengths and bind axes.
                int t = Thigh[leg];
                Aim(skin[t], skin[t+1], elbow, blend);
                Aim(skin[t+1], skin[t+2], ankle, blend);
                Aim(skin[t+2], skin[t+3], foot, blend);
            }
        }

        static void Aim(Transform start, Transform end, Vector3 goal, float weight)
        {
            var current = end.position - start.position;
            var desired = goal - start.position;
            if (current.sqrMagnitude < 1e-8f || desired.sqrMagnitude < 1e-8f) return;
            var delta = Quaternion.FromToRotation(current, desired);
            start.rotation = Quaternion.Slerp(Quaternion.identity, delta, weight) * start.rotation;
        }
    }
}
