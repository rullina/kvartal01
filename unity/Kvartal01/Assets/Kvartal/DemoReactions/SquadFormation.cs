using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    // Each officer owns its senses and tactics. The squad shares only a reported point.
    internal sealed class SquadFormation
    {
        readonly Transform[] starts = new Transform[SquadFireControl.Capacity], covers = new Transform[SquadFireControl.Capacity];
        readonly bool[] deployed = new bool[SquadFireControl.Capacity];
        readonly SquadFireControl fire = new SquadFireControl();
        readonly IReadOnlyList<SwatActor> officers;
        readonly Transform eye;
        readonly Func<bool> combatAllowed;
        readonly int hitboxes = 1 << CollisionLayers.ToUnityLayer(CollisionLayers.Hitbox);
        readonly int ground = 1 | CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);

        public int Count => starts.Length;
        public Transform Start(int index) => starts[index];
        public Transform Cover(int index) => covers[index];

        public SquadFormation(Transform yard, IReadOnlyList<SwatActor> officers, Transform eye, Func<bool> combatAllowed)
        {
            this.officers = officers;
            this.eye = eye;
            this.combatAllowed = combatAllowed;
            starts[0] = yard.Find("SwatStart");
            covers[0] = yard.Find("Cover");
            BuildPosts(yard, this);
        }

        internal static void BuildPosts(Transform yard, SquadFormation formation = null)
        {
            // Keep the driveway, school entrance, practice plate and dispatch window clear.
            var curb = yard.parent ? yard.parent.Find("Courtyard curb") : null;
            var cement = curb && curb.TryGetComponent<Renderer>(out var renderer) ? renderer.sharedMaterial : null;
            AddPost(1, -5.65f, 10.55f, 8.3f, 90);
            AddPost(2, -5.65f, .35f, 2.1f, 55);
            AddPost(3, 6.65f, -3.25f, -.65f, -50);

            Transform Marker(string name, float x, float z, float yaw)
            {
                var t = new GameObject(name).transform;
                t.SetParent(yard, false);
                t.SetLocalPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, yaw, 0));
                return t;
            }

            void AddPost(int i, float x, float startZ, float coverZ, float yaw)
            {
                if (formation != null) formation.starts[i] = Marker($"SwatStart {i + 1}", x, startZ, yaw);
                var cover = Marker($"Cover {i + 1}", x, coverZ, yaw);
                if (formation != null) formation.covers[i] = cover;
                // An actual world obstacle, low enough for the standing muzzle to clear.
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = "Concrete barrier";
                block.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
                block.transform.SetParent(cover, false);
                block.transform.localPosition = new Vector3(0, .59f, 1.13f);
                block.transform.localScale = new Vector3(2.1f, 1.18f, .42f);
                if (cement) block.GetComponent<Renderer>().sharedMaterial = cement;
                block.AddComponent<BulletSurface>().surface = SurfaceKinds.Concrete;
            }
        }

        public void Bind(D2Encounter.BindGuards bindGuards)
        {
            for (int i = 0; i < Count; ++i)
            {
                int slot = i;
                var actor = officers[slot];
                actor.AlertOnSight = false;
                bindGuards(actor, (from, to) => CanFire(slot, from, to),
                    (from, to) => ClearOfOthers(actor, from, to, .82f, true));
            }
        }

        public void Reset()
        {
            fire.Reset();
            Array.Clear(deployed, 0, deployed.Length);
        }

        public bool TryDeploy()
        {
            if (Array.IndexOf(deployed, false) < 0) return true;
            #if KVARTAL_ONE_MAP
            // Presence is independent of player mode and the permission to fire.
            if (!eye) return false;
#else
            if (!eye || !combatAllowed()) return false;
#endif
            Physics.SyncTransforms();
            bool complete = true;
            for (int i = 0; i < Count; i++)
            {
                if (deployed[i]) continue;
                var actor = officers[i];
                var at = starts[i].position;
                // A parked car at the destination must not suppress a safe spawn.
                // The actor checks the route and selects alternate cover after deployment.
                if (!Safe(at))
                {
                    complete = false;
                    continue;
                }
                actor.gameObject.SetActive(true);
                actor.ResetActor();
                deployed[i] = true;
                Debug.Log($"KV-SQUAD deployed={i + 1} start={at} cover={covers[i].position}");
            }
            return complete;
        }

        bool Safe(Vector3 at)
        {
            var offset = at - eye.position;
            offset.y = 0;
            return offset.sqrMagnitude >= 4 &&
                Physics.Raycast(at + Vector3.up * .15f, Vector3.down, out var floor, .22f,
                    ground, QueryTriggerInteraction.Ignore) && floor.normal.y > .95f &&
                Mathf.Abs(floor.point.y - at.y) < .05f &&
                !Physics.CheckCapsule(at + Vector3.up * .46f, at + Vector3.up * 1.52f, .41f,
                    D2Encounter.BulletMask, QueryTriggerInteraction.Collide);
        }

        static bool Able(SwatActor actor) => actor && actor.isActiveAndEnabled &&
            actor.IsAlive && !actor.Body.Down && !actor.Body.Rising;

        bool CanFire(int slot, Vector3 muzzle, Vector3 goal)
        {
            var actor = officers[slot];
            var shot = goal - muzzle;
            if (!combatAllowed() || !Able(actor) || !actor.Alert || !actor.Peeking ||
                !(shot.sqrMagnitude > .01f) ||
                !ClearOfOthers(actor, muzzle, goal, .52f, false) ||
                Physics.CheckSphere(muzzle, .06f, hitboxes, QueryTriggerInteraction.Collide) ||
                Physics.SphereCast(muzzle, .06f, shot.normalized, out _, shot.magnitude,
                    hitboxes, QueryTriggerInteraction.Collide)) return false;

            // Match SwatActor's alignment gate. A clear but turning actor
            // must wait without cancelling its burst or taking a firing slot.
            if (Vector3.Angle(actor.transform.forward, Vector3.ProjectOnPlane(shot, Vector3.up)) >= 12)
                return true;

            int eligible = 0;
            for (int i = 0; i < Count; ++i)
                if (Able(officers[i]) && officers[i].Peeking) eligible |= 1 << i;
            if (!fire.TryReserve(slot, Time.fixedTimeAsDouble, eligible, out bool report)) return false;
            if (report) Report(actor, goal);
            return true;
        }

        void Report(SwatActor sender, Vector3 aimPoint)
        {
            // D03 calls CanFire only on fresh sight and a clear muzzle path.
            // Relay the estimated aim point once as a clue, never a live target or sight.
            var clue = UnityAxes.ToCore(aimPoint);
            for (int i = 0; i < Count; ++i)
            {
                var peer = officers[i];
                if (peer == sender || !Able(peer) || peer.Alert) continue;
                peer.HearShot(clue, "squad-report");
            }
        }

        bool ClearOfOthers(SwatActor self, Vector3 from, Vector3 to, float radius, bool moving)
        {
            for (int i = 0; i < officers.Count; ++i)
            {
                var other = officers[i];
                if (other == self || !other || !other.gameObject.activeInHierarchy) continue;
                // D03 probes destinations with a zero-length step. Reserve an able
                // peer's assigned post during cover selection, never the path past it.
                if (moving && from.Equals(to) && self.GoingToCover && Able(other) &&
                    !SquadRules.Clear(from, to, covers[i].position, 2.2f, true)) return false;
                if (!SquadRules.Clear(from, to, other.transform.position, radius, moving)) return false;
            }
            return true;
        }
    }
}
