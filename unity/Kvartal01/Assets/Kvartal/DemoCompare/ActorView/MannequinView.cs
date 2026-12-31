using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorView
{
    /// One component per actor/session. No Update, camera, colliders or automatic wiring.
    [DisallowMultipleComponent]
    public sealed class MannequinView : MonoBehaviour
    {
        readonly Transform[] anchors = new Transform[21];
        readonly Transform[] shells = new Transform[21];
        readonly bool[] seen = new bool[21];
        PoseSource current;
        bool hasFrame;
        Mesh mesh;
        Material surface;

        // The caller supplies the entire presently tracked set for ONE actor, not a delta.
        // An invalid snapshot clears the view including stale contact anchors.
        public bool ApplySnapshot(PoseSource source, IReadOnlyList<PartPose> frame, bool drawShells = true)
        {
            int count = NativePoseMap.Count(source);
            if (!isActiveAndEnabled || count == 0 || frame == null || frame.Count > count || !RigidHierarchy())
                return Reject();
            Array.Clear(seen, 0, seen.Length);
            for (int i = 0; i < frame.Count; ++i)
            {
                var p = frame[i];
                if (p.NativeId < 0 || p.NativeId >= count || seen[p.NativeId] || !NativePoseMap.Valid(p))
                    return Reject();
                seen[p.NativeId] = true;
            }
            if (drawShells && frame.Count != 0)
            {
                if (!surface) surface = MannequinSkin.Surface();
                if (!surface) return Reject();
                if (!mesh) mesh = MannequinSkin.MakeMesh();
            }
            if (hasFrame && current != source) ResetView();
            current = source;
            hasFrame = true;
            for (int id = 0; id < anchors.Length; ++id)
                if (!seen[id]) Retire(id);
            for (int i = 0; i < frame.Count; ++i)
            {
                var p = frame[i];
                Transform anchor = anchors[p.NativeId];
                if (!anchor)
                {
                    var node = new GameObject("C2 anchor " + p.NativeId);
                    node.layer = gameObject.layer;
                    anchor = node.transform;
                    anchor.SetParent(transform, false);
                    anchors[p.NativeId] = anchor;
                    NativePoseMap.TrySlot(source, p.NativeId, out VisualSlot slot);
                    if (drawShells) shells[p.NativeId] = MannequinSkin.Build(anchor, slot, mesh, surface);
                }
                anchor.SetPositionAndRotation(p.Position, p.Rotation.normalized);
                var shell = shells[p.NativeId];
                if (shell) shell.SetLocalPositionAndRotation(p.ShellLocalCenter, p.ShellLocalRotation.normalized);
            }
            return true;
        }

        // Never convert a presentation slot, guessed number, or the other actor's ID to a fallback.
        // A contact and this view must belong to the same session, actor, backend, and snapshot.
        public bool TryAnchor(PoseSource source, int nativeId, out Transform anchor)
        {
            anchor = null;
            if (!isActiveAndEnabled || !hasFrame || current != source || !RigidHierarchy()
                || nativeId < 0 || nativeId >= anchors.Length) return false;
            var t = anchors[nativeId];
            if (!t || !t.gameObject.activeInHierarchy) return false;
            anchor = t;
            return true;
        }

        bool RigidHierarchy()
        {
            for (var t = transform; t != null; t = t.parent)
                if ((t.localScale - Vector3.one).sqrMagnitude > 1e-10f
                    || !NativePoseMap.Finite(t.localScale.sqrMagnitude)) return false;
            return true;
        }

        void Retire(int i)
        {
            var t = anchors[i];
            anchors[i] = null;
            shells[i] = null;
            if (!t) return;
            t.gameObject.SetActive(false); // immediately hides any child marker, even before deferred removal
            Release(t.gameObject);
        }

        public void ResetView()
        {
            hasFrame = false;
            for (int i = 0; i < anchors.Length; ++i) Retire(i);
        }

        bool Reject() { ResetView(); return false; }
        void OnDisable() => ResetView();
        void OnDestroy()
        {
            if (surface) Release(surface);
            if (mesh) Release(mesh);
        }

        static void Release(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
