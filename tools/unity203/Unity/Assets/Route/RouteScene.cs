using System;
using UnityEngine;

namespace Kvartal.Route
{
    // Baked into the additive scene. The standalone Room203 component is
    // removed by the route editor, so only this body owns the inherited capsule.
    public sealed class RouteScene : MonoBehaviour, IRouteBody
    {
        public Camera eye;
        public CharacterController capsule;
        public Material labelMaterial;
        public Font labelFont;
        public RouteCar car;
        public RouteDoor lower, upper;
        public AudioClip[] boots;
        public AudioSource footsteps;
        ChairPush push;
        Rigidbody[] chairs;
        Vector3[] initialPositions;
        Quaternion[] initialRotations;
        int foot;
        float stride;
        Vector3 before;
        bool ignoreDoors, ignorePosters;
        public int Restores { get; private set; }
        public int Moves { get; private set; }
        public int Door103 => lower.Direction;
        public int Door203 => upper.Direction;
        public bool Grounded => capsule.enabled && capsule.isGrounded;
        public Feet Position
        {
            get
            {
                var p = capsule.transform.position;
                return new Feet(p.x,p.y,-p.z);
            }
        }

        void Awake()
        {
            push = capsule.GetComponent<ChairPush>();
            ignoreDoors = Physics.GetIgnoreLayerCollision(8,9);
            ignorePosters = Physics.GetIgnoreLayerCollision(8,10);
            Physics.IgnoreLayerCollision(8,9,true);
            Physics.IgnoreLayerCollision(8,10,true);
            chairs = GetComponentsInChildren<Rigidbody>();
            initialPositions = Array.ConvertAll(chairs,c => c.position);
            initialRotations = Array.ConvertAll(chairs,c => c.rotation);
            Font.textureRebuilt += SyncAtlas;
            SyncAtlas(labelFont);
        }

        void SyncAtlas(Font font)
        {
            if (font && font == labelFont && labelMaterial)
                labelMaterial.mainTexture = font.material.mainTexture;
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= SyncAtlas;
            Physics.IgnoreLayerCollision(8,9,ignoreDoors);
            Physics.IgnoreLayerCollision(8,10,ignorePosters);
        }

        public void Restore(RouteSave point)
        {
            capsule.enabled = false;
            footsteps.Stop();
            car.motor.Stop();
            car.effects.Stop();
            stride = 0;
            foot = 0;
            for (int i=0; i<chairs.Length; i++)
            {
                var chair = chairs[i];
                if (!chair.isKinematic)
                {
                    chair.linearVelocity = Vector3.zero;
                    chair.angularVelocity = Vector3.zero;
                    chair.isKinematic = true;
                }
                chair.position = initialPositions[i];
                chair.rotation = initialRotations[i];
            }
            lower.Restore(point.Door103);
            upper.Restore(point.Door203);
            var p = point.At;
            before = new Vector3(p.X,p.Y,-p.Z);
            capsule.transform.position = before;
            capsule.enabled = true;
            Physics.SyncTransforms();
            Restores++;
        }

        public void Move(float dx, float dy, float dz)
        {
            before = capsule.transform.position;
            if (lower.Moving || upper.Moving)
            {
                lower.Tick(before);
                upper.Tick(before);
                Physics.SyncTransforms();
            }
            var delta = new Vector3(dx,dy,-dz);
            push.wish = new Vector3(dx,0,-dz) * RouteRun.Hz;
            push.lastHit = "";
            push.touched.Clear();
            capsule.Move(delta);
            Moves++;
            if (!Grounded) return;
            stride += (capsule.transform.position-before).magnitude;
            bool sprint = push.wish.sqrMagnitude>16;
            if (stride < (sprint ? 1.65f : 1.45f)) return;
            stride = 0;
            if (Position.Z > 17.4f && Position.Z < 38.05f && (Position.X < RoutePlan.DriveLeft || Position.X > RoutePlan.DriveRight))
                footsteps.PlayOneShot(boots[2+foot%3],.48f);
            else footsteps.PlayOneShot(boots[foot%2],sprint?.54f:.38f);
            foot++;
        }

        public RouteDoor TargetDoor()
        {
            if (!Physics.Raycast(eye.transform.position, eye.transform.forward, out var hit, 2.2f,
                1 | (1 << 9), QueryTriggerInteraction.Ignore)) return null;
            var door = hit.collider == upper.panel ? upper : hit.collider == lower.panel ? lower : null;
            return door!=null && door.CanUse(capsule.transform.position) ? door : null;
        }

        public void Present(RouteRun run, float horizontalFov, float blend)
        {
            car.Present(run,eye);
            if (run.Stage != Phase.Walking) return;
            var feet = Vector3.Lerp(before,capsule.transform.position,blend);
            eye.transform.SetPositionAndRotation(feet + Vector3.up*RouteRun.Eye,Quaternion.Euler(run.Pitch,run.Yaw,0));
            eye.fieldOfView = Camera.HorizontalToVerticalFieldOfView(horizontalFov,eye.aspect);
        }
    }
}
