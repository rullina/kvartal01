using System;
using System.Collections.Generic;
using Kvartal.Actors.Civilian;
using Kvartal.Actors.Navigation;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoReactions;
using UnityEngine;
using UnityEngine.AI;

namespace Kvartal.DemoRange
{
    sealed class SchoolParticipants : MonoBehaviour
    {
        const float AgentRadius = .26f;
        const int World = 1 << 8;

        sealed class Participant
        {
            public SwatActor Actor { get; }
            public CivilianVisual Visual { get; }
            public bool PhysicsPose { get; private set; }
            public CivilianMind Mind { get; }
            public NavMeshAgent Agent;
            public Vector3 Refuge;
            public int Hits;

            readonly Animator animator;
            readonly Transform hips, physicsHips;
            readonly List<(Transform source, Transform target, Quaternion offset)> joints = new();

            public Participant(SwatActor actor, CivilianVisual visual, float reaction)
            {
                Mind = new CivilianMind(reaction);
                Actor = actor;
                Visual = visual;
                animator = visual.GetComponentInChildren<Animator>();
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                physicsHips = actor.Rig.Bone("Bip01 Pelvis");
                foreach (var skin in actor.Rig.Skins) skin.enabled = false;
                actor.Rig.Rifle.gameObject.SetActive(false);

                // Both models use Rocketbox joint names, with different bind axes.
                var profile = actor.Rig.Profile;
                var bindRotations = new Dictionary<string, Quaternion>();
                var rotations = new Quaternion[profile.slots.Length];
                for (int i = 0; i < rotations.Length; ++i)
                {
                    int parent = profile.parents[i];
                    rotations[i] = (parent < 0 ? actor.Rig.transform.rotation : rotations[parent])
                        * profile.bindRotations[i];
                    bindRotations.Add(profile.slots[i], rotations[i]);
                }
                foreach (var joint in hips.GetComponentsInChildren<Transform>())
                {
                    if (bindRotations.TryGetValue(joint.name, out var bind))
                        joints.Add((actor.Rig.Bone(joint.name), joint, Quaternion.Inverse(bind) * joint.rotation));
                }
                Visual.ResetPose();
            }

            public void UpdatePose()
            {
                var body = Actor.Body;
                bool physical = body.Staggered || body.Down || body.Rising;
                if (physical != PhysicsPose)
                {
                    PhysicsPose = physical;
                    animator.enabled = !physical;
                    if (!physical) Visual.ResetPose();
                }
                if (!physical) return;

                // Keep the civilian's limb lengths and mesh. Only the pelvis translates.
                hips.position = physicsHips.position;
                foreach (var (source, target, offset) in joints)
                    target.rotation = source.rotation * offset;
            }
        }

        readonly List<Participant> adults = new(3);
        NavMeshData data;
        NavMeshDataInstance navigableRoom;
        NavMeshAgent agent;
        NavMeshActor walker;
        Participant walkingAdult;
        BulletSimulator shots;
        NavMeshPath probe;
        readonly List<Refuge> refuges = new();
        readonly List<Vec3> taken = new();
        Transform visitor;
        Vector3 start, end, goal;
        bool started, requested;
        float resumeAt;
        int arrivals;

        public static SchoolParticipants Install(Transform room, Transform player, CivilianVisual visual)
        {
            var markers = room.Find("Test characters");
            var destination = room.Find("End of passage");
            var rig = Resources.Load<GameObject>("D2Officer");
            if (!markers || !destination || !visual || !rig)
                throw new InvalidOperationException("CourtyardNiva needs the school markers, civilian prefab and physics rig.");

            var setup = room.gameObject.AddComponent<SchoolParticipants>();
            setup.enabled = false;
            setup.visitor = player;
            setup.BakeRoom();
            var obstacle = player.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.radius = .31f;
            obstacle.height = 1.75f;
            obstacle.center = Vector3.up * .875f;
            obstacle.carving = true;
            obstacle.carvingMoveThreshold = .12f;
            obstacle.carvingTimeToStationary = .3f;

            // The bake skips rigid bodies, so carve the movable crate where it rests.
            var crate = room.Find("Movable crate");
            if (crate && crate.TryGetComponent(out BoxCollider shell))
            {
                var block = crate.gameObject.AddComponent<NavMeshObstacle>();
                block.shape = NavMeshObstacleShape.Box;
                block.center = shell.center;
                block.size = shell.size;
                block.carving = true;
            }

            foreach (Transform marker in markers)
            {
                var actor = Instantiate(rig, marker.position, marker.rotation, room).GetComponent<SwatActor>();
                actor.name = marker.name;
                actor.Initialize();
                actor.AlertOnSight = false;
                var civilian = new Participant(actor, Instantiate(visual, actor.transform, false),
                    .25f + .2f * setup.adults.Count);
                setup.adults.Add(civilian);
                if (marker.name == "In passage") setup.SetRoute(civilian, destination.position);
            }
            if (!setup.agent) throw new InvalidOperationException("CourtyardNiva is missing its walking adult.");
            setup.enabled = true;
            return setup;
        }

        // Same collider-based bake as the I-26 passage, limited to the playable room.
        void BakeRoom()
        {
            var sources = new List<NavMeshBuildSource>();
            Physics.SyncTransforms();
            NavMeshBuilder.CollectSources(transform, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(source => source.component is Collider collider && collider.attachedRigidbody);
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = AgentRadius;
            settings.agentHeight = 1.75f;
            settings.agentClimb = .25f;
            var bounds = new Bounds(transform.position + Vector3.up * .8f, new Vector3(8.4f, 3.2f, 6.2f));
            data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (!data) throw new InvalidOperationException("CourtyardNiva could not bake the school NavMesh.");
            navigableRoom = NavMesh.AddNavMeshData(data);
        }

        void SetRoute(Participant participant, Vector3 destination)
        {
            walkingAdult = participant;
            start = participant.Actor.transform.position;
            end = goal = destination;
            agent = EnsureAgent(participant);
            if (!agent || !agent.isOnNavMesh)
                throw new InvalidOperationException("CourtyardNiva's walking adult is off the school NavMesh.");
            walker = new NavMeshActor(agent, "civilian");
            agent.stoppingDistance = .16f;
        }

        // Standing adults get an agent only once they have to move.
        static NavMeshAgent EnsureAgent(Participant adult)
        {
            if (adult.Agent) return adult.Agent;
            if (!NavMesh.SamplePosition(adult.Actor.transform.position, out _, .3f, NavMesh.AllAreas)) return null;
            var added = adult.Actor.gameObject.AddComponent<NavMeshAgent>();
            added.radius = AgentRadius;
            added.height = 1.75f;
            added.acceleration = 6f;
            added.angularSpeed = 450f;
            added.stoppingDistance = .16f;
            return adult.Agent = added;
        }

        /// <summary>Every discharge is heard, whoever fired.</summary>
        public void Listen(BulletSimulator simulation)
        {
            if (shots != null) shots.Discharged -= Heard;
            shots = simulation;
            if (shots != null) shots.Discharged += Heard;
        }

        void Heard(Vec3 origin, string source)
        {
            foreach (Participant adult in adults)
                if (adult.Actor.IsAlive) adult.Mind.Hear(origin, adult.Actor.Position);
        }

        void LateUpdate()
        {
            Vector3 relative = visitor.position - transform.position;
            started |= relative.x > -3.4f && relative.x < 3.4f && Mathf.Abs(relative.z) < 2.75f;
            foreach (Participant adult in adults) Drive(adult);
        }

        void Drive(Participant adult)
        {
            adult.UpdatePose();
            var moving = adult.Agent;
            int hits = adult.Actor.Body.HitCount;
            // A blow without a shot still alarms: blame the visitor.
            if (hits > adult.Hits && !adult.Mind.Alarmed)
                adult.Mind.Hear(UnityAxes.ToCore(visitor.position + Vector3.up * 1.4f), adult.Actor.Position);
            adult.Hits = hits;

            if (adult.PhysicsPose || !adult.Actor.IsAlive)
            {
                if (moving) moving.enabled = false;
                if (adult == walkingAdult) requested = false;
                adult.Mind.Stumble();
                return;
            }
            if (moving && !moving.enabled)
            {
                if (!NavMesh.SamplePosition(moving.transform.position, out _, .16f, NavMesh.AllAreas)) return;
                moving.enabled = true;
            }

            bool alarmed = adult.Mind.Alarmed;
            bool exposed = adult.Mind.State == CivilianState.Hiding &&
                Exposed(UnityAxes.ToUnity(adult.Mind.Threat), adult.Actor.transform.position);
            bool plan = adult.Mind.Tick(Time.deltaTime, exposed);
            if (plan) Flee(adult);
            moving = adult.Agent;
            if (!moving || !moving.isOnNavMesh) return;

            if (alarmed && !adult.Mind.Alarmed) moving.ResetPath();
            if (adult.Mind.State == CivilianState.Startled && moving.hasPath) moving.ResetPath();
            // A path requested this frame is not ready to be judged.
            if (!plan && adult.Mind.State == CivilianState.Fleeing && !moving.pathPending &&
                (!moving.hasPath || moving.remainingDistance <= moving.stoppingDistance + .05f))
            {
                moving.ResetPath();
                adult.Mind.Arrived();
            }
            adult.Visual.SetPlanarSpeed(Vector3.ProjectOnPlane(moving.velocity, Vector3.up).magnitude);

            if (adult != walkingAdult) return;
            if (adult.Mind.Alarmed) requested = false;
            else if (started) Patrol();
        }

        void Patrol()
        {
            if (agent.pathPending) return;
            if (requested && Vector3.ProjectOnPlane(goal - agent.transform.position, Vector3.up).sqrMagnitude < .065f)
            {
                ++arrivals;
                goal = goal == end ? start : end;
                agent.ResetPath();
                requested = false;
                resumeAt = Time.time + .65f;
            }
            if (Time.time < resumeAt || (requested && agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete))
                return;
            walker.WalkTo(UnityAxes.ToCore(goal), CivilianVisual.WalkSpeed);
            requested = true;
            resumeAt = Time.time + .35f;
        }

        // Head or chest visible from the threat.
        static bool Exposed(Vector3 threat, Vector3 feet) =>
            !Physics.Linecast(threat, feet + Vector3.up * 1.6f, World, QueryTriggerInteraction.Ignore) ||
            !Physics.Linecast(threat, feet + Vector3.up * 1.1f, World, QueryTriggerInteraction.Ignore);

        void Flee(Participant adult)
        {
            var moving = EnsureAgent(adult);
            if (!moving || !moving.isOnNavMesh) return;
            probe ??= new NavMeshPath();
            Vec3 threat = adult.Mind.Threat;
            Vector3 eye = UnityAxes.ToUnity(threat), at = moving.transform.position;
            Vec3 self = UnityAxes.ToCore(at);

            refuges.Clear();
            refuges.Add(new Refuge(self, 0, CivilianMind.LegDistance(threat, self, self), !Exposed(eye, at)));
            // Grid over the room floor, in room space. Walls and furniture drop out through the NavMesh.
            for (int x = -4; x <= 4; ++x)
            for (int z = -3; z <= 3; ++z)
            {
                Vector3 point = transform.TransformPoint(new Vector3(x * .8f, 0, z * .8f));
                if (!NavMesh.SamplePosition(point, out var ground, .25f, NavMesh.AllAreas) ||
                    !moving.CalculatePath(ground.position, probe) || probe.status != NavMeshPathStatus.PathComplete)
                    continue;
                var corners = probe.corners;
                float walk = 0, closest = float.MaxValue;
                for (int i = 1; i < corners.Length; ++i)
                {
                    walk += Vector3.Distance(corners[i - 1], corners[i]);
                    closest = Mathf.Min(closest, CivilianMind.LegDistance(threat,
                        UnityAxes.ToCore(corners[i - 1]), UnityAxes.ToCore(corners[i])));
                }
                if (corners.Length < 2) continue;
                refuges.Add(new Refuge(UnityAxes.ToCore(ground.position), walk, closest,
                    !Exposed(eye, ground.position)));
            }

            taken.Clear();
            foreach (Participant other in adults)
                if (other != adult)
                    taken.Add(UnityAxes.ToCore(other.Mind.State >= CivilianState.Fleeing
                        ? other.Refuge : other.Actor.transform.position));

            int best = CivilianMind.Choose(self, threat, refuges, taken);
            Refuge chosen = refuges[best];
            adult.Refuge = UnityAxes.ToUnity(chosen.Point);
            moving.speed = CivilianMind.FleeSpeed;
            bool run = best > 0 && moving.SetDestination(adult.Refuge);
            if (!run)
            {
                moving.ResetPath();
                adult.Refuge = at;
            }
            adult.Mind.Go(run);
            Debug.Log(FormattableString.Invariant(
                $"KV-CIVIL {adult.Actor.name}: {adult.Mind.State} hidden={(chosen.Hidden ? 1 : 0)} walk={chosen.Walk:F1} to={adult.Refuge.x:F2},{adult.Refuge.z:F2}"));
        }

        public string Trace(Vector3 player)
        {
            int count = 0;
            float nearest = 99f;
            foreach (Participant adult in adults)
            {
                if (!adult.Actor.isActiveAndEnabled) continue;
                ++count;
                nearest = Mathf.Min(nearest, Vector3.ProjectOnPlane(player - adult.Actor.transform.position, Vector3.up).magnitude);
            }
            Vector3 position = agent.transform.position;
            return FormattableString.Invariant(
                $" adults={count} npc_gap={nearest:F3} npc_x={position.x:F3} npc_z={position.z:F3} npc_arrivals={arrivals}");
        }

        void OnDestroy()
        {
            Listen(null);
            if (navigableRoom.valid) navigableRoom.Remove();
            if (data) Destroy(data);
        }
    }
}
