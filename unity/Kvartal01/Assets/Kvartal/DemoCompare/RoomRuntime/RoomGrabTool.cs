using System;
using Kvartal.DemoCompare.InputView;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    internal sealed class RoomGrabTool : IDisposable
    {
        // Keep the float endpoint within the native 100 m limit after normalizing the ray.
        internal const float RayLength = 99.999f;
        const float MinimumTargetY = .06f;
        readonly Camera camera;
        readonly InputViewPresenter input;
        readonly Transform owner;
        Transform anchor;
        Vector3 localPoint;
        LineRenderer tether;
        Material tetherMaterial;
        Plane dragPlane;
        Vector2 pointer;
        Vector3 target;
        int startedFrame;

        public RoomActor Actor { get; private set; }
        public bool Active => Actor != null;
        public Vector2 Pointer => pointer;

        public RoomGrabTool(Camera camera, Transform owner, InputViewPresenter input)
        {
            this.camera = camera;
            this.owner = owner;
            this.input = input;
        }

        public void Begin(RoomActor actor, Vector3 from, Vector3 to)
        {
            if (Active) return;
            var reply = actor.BeginGrab(from, to);
            RoomActor.Require(reply);
            Actor = actor;
            var hit = reply.Event.Value;
            anchor = actor.Anchor(hit.PartId);
            target = actor.World(hit.Point.Value);
            localPoint = anchor.InverseTransformPoint(target);
            dragPlane = new Plane(camera.transform.forward, target);
            pointer = camera.pixelRect.center;
            startedFrame = Time.frameCount;
            input.MouseLookBlocked = true;
            EnsureLine();
        }

        public void UpdatePointer(Vector2 delta)
        {
            if (!Active) return;
            if (!anchor)
            {
                Release();
                return;
            }
            if (startedFrame != Time.frameCount && delta.sqrMagnitude > 0f)
            {
                var viewport = camera.pixelRect;
                pointer = new Vector2(Mathf.Clamp(pointer.x + delta.x, viewport.xMin, viewport.xMax),
                    Mathf.Clamp(pointer.y + delta.y, viewport.yMin, viewport.yMax));
                if (TryTarget(dragPlane, camera.ScreenPointToRay(pointer), out var destination))
                {
                    Actor.MoveGrab(destination);
                    target = destination;
                }
            }
        }

        public void Draw()
        {
            if (!Active || !anchor) return;
            tether.SetPosition(0, anchor.TransformPoint(localPoint));
            tether.SetPosition(1, target);
        }

        internal static bool TryTarget(Plane plane, Ray ray, out Vector3 destination)
        {
            destination = default;
            if (!plane.Raycast(ray, out var distance)) return false;
            var point = ray.GetPoint(distance);
            if (float.IsNaN(point.sqrMagnitude) || float.IsInfinity(point.sqrMagnitude)) return false;
            destination = new Vector3(point.x, Mathf.Max(MinimumTargetY, point.y), point.z);
            return true;
        }

        public void Release()
        {
            if (!Active) return;
            var actor = Actor;
            Clear();
            actor.EndGrab();
        }

        public void Dispose()
        {
            try { Release(); }
            finally { if (tetherMaterial) UnityEngine.Object.Destroy(tetherMaterial); }
        }

        void Clear()
        {
            Actor = null;
            anchor = null;
            if (input) input.MouseLookBlocked = false;
            if (tether) tether.enabled = false;
        }

        void EnsureLine()
        {
            if (!tether)
            {
                var shader = Resources.Load<Shader>("DemoCompareActor319/C2Surface");
                if (!shader) throw new InvalidOperationException("DemoCompare: Tether shader unavailable.");
                tetherMaterial = new Material(shader);
                tetherMaterial.SetColor("_BaseColor", new Color(.30f, .91f, .95f));
                tether = owner.gameObject.AddComponent<LineRenderer>();
                tether.sharedMaterial = tetherMaterial;
                tether.positionCount = 2;
                tether.widthMultiplier = .025f;
                tether.useWorldSpace = true;
                tether.generateLightingData = true;
            }
            tether.SetPosition(0, anchor.TransformPoint(localPoint));
            tether.SetPosition(1, target);
            tether.enabled = true;
        }
    }
}
