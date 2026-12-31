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
    public sealed class SchoolParticipants : MonoBehaviour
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
            public readonly int Priority;
            public Vector3? BlockedGoal;
            public bool Rejoining;
            public float RetryAt;

            readonly Animator animator;
            readonly Transform hips, physicsHips;
            readonly List<(Transform source, Transform target, Quaternion offset)> joints = new();

            public Participant(SwatActor actor, CivilianVisual visual, int index)
            {
                Mind = new CivilianMind(.25f + .2f * index);
                Priority = 40 + index * 5;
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
                bool physical = body.Reacting || body.Down || body.Rising;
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
#if KVARTAL_ONE_MAP
        public int WalkerCount => adults.Count;

        // Expose only the moving actor root and its separate presentation child.
        public bool TryWalkingVisual(int index, out Transform actor, out Transform visual)
        {
            var adult = adults[index];
            var agent = adult.Agent;
            actor = adult.Actor ? adult.Actor.transform : null;
            visual = adult.Visual ? adult.Visual.transform : null;
            if (!actor || !visual || !isActiveAndEnabled || !adult.Actor.isActiveAndEnabled ||
                !adult.Actor.IsAlive || adult.PhysicsPose || !agent || !agent.isActiveAndEnabled ||
                !agent.isOnNavMesh || agent.isOnOffMeshLink) return false;
            var body = adult.Actor.Body;
            return !body.Reacting && !body.Down && !body.Rising;
        }
#endif
        NavMeshData data;
        NavMeshDataInstance navigableRoom;
        NavMeshAgent agent;
        NavMeshActor walker;
        Participant walkingAdult;
        BulletSimulator shots;
        IDisposable hitListener;
        NavMeshObstacle visitorObstacle, crateObstacle;
        NavMeshPath probe;
        readonly Collider[] obstacles = new Collider[64];
        static readonly int occupants = CollisionLayers.ToUnityMask(
            CollisionLayers.Bit(CollisionLayers.Hitbox) | CollisionLayers.Bit(CollisionLayers.Player) |
            CollisionLayers.Bit(CollisionLayers.Vehicle) | CollisionLayers.Bit(CollisionLayers.MovementCapsule));
        readonly Vector3[] corners = new Vector3[32];
        readonly List<Refuge> refuges = new();
        readonly List<Vec3> taken = new();
        Transform visitor;
        Vector3 start, end, goal;
        bool started, requested;
        float resumeAt;
        int arrivals;

        public static SchoolParticipants Install(Transform room, Transform player, CivilianVisual visual, MeshCollider outdoorFloor=null)
        {
            var markers = room.Find("Test characters");
            var destination = room.Find("End of passage");
            var rig = Resources.Load<GameObject>("D2Officer");
            if (!markers || !destination || !visual || !rig)
                throw new InvalidOperationException("CourtyardNiva needs the school markers, civilian prefab and physics rig.");

            var setup = room.gameObject.AddComponent<SchoolParticipants>();
            setup.enabled = false;
            setup.visitor = player;
            setup.BakeRoom(outdoorFloor);
            setup.started = outdoorFloor != null;
            var obstacle = setup.visitorObstacle = player.gameObject.AddComponent<NavMeshObstacle>();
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
                var block = setup.crateObstacle = crate.gameObject.AddComponent<NavMeshObstacle>();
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
                actor.Body.Armored = false;
                actor.Body.CanStandAt = feet => setup.CanRejoin(actor, feet, out _);
                var civilian = new Participant(actor, Instantiate(visual, actor.transform, false),
                    setup.adults.Count);
                setup.adults.Add(civilian);
                if (marker.name == "In passage") setup.SetRoute(civilian, destination.position);
            }
            if (!setup.agent) throw new InvalidOperationException("CourtyardNiva is missing its walking adult.");
            setup.enabled = true;
            return setup;
        }

        // Same collider-based bake as the I-26 passage, limited to the playable room.
        void BakeRoom(MeshCollider outdoorFloor)
        {
            var sources = new List<NavMeshBuildSource>();
            Physics.SyncTransforms();
            if (outdoorFloor)
            {
                // Use the actual welded district surface. No proxy slab or invisible building.
                sources.Add(new NavMeshBuildSource {
                    shape = NavMeshBuildSourceShape.Mesh, sourceObject = outdoorFloor.sharedMesh,
                    transform = outdoorFloor.transform.localToWorldMatrix, area = 0
                });
            }
            else
            {
                NavMeshBuilder.CollectSources(transform, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                    new List<NavMeshBuildMarkup>(), sources);
                sources.RemoveAll(source => source.component is Collider collider && collider.attachedRigidbody);
            }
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

        // The room has one level. SamplePosition alone can return the other side of a wall.
        // Check the whole approach, including triggers used for actors and vehicles.
        bool CanRejoin(SwatActor actor, Vector3 feet, out Vector3 target)
        {
            target = feet;
            if (!navigableRoom.valid || !NavMesh.SamplePosition(feet, out var hit, 1.25f, NavMesh.AllAreas))
                return false;
            Vector3 local = transform.InverseTransformPoint(hit.position);
            if (Mathf.Abs(local.x) > 4.2f || Mathf.Abs(local.z) > 3.1f || Mathf.Abs(local.y) > .15f ||
                Mathf.Abs(feet.y - transform.position.y) > .15f) return false;

            Vector3 from = feet;
            from.y = transform.position.y;
            Vector3 to = hit.position;
            to.y = from.y;
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            Quaternion facing = distance > .001f ? Quaternion.LookRotation(delta) : actor.transform.rotation;
            int count = Physics.OverlapBoxNonAlloc((from + to) * .5f + Vector3.up * .9f,
                new Vector3(AgentRadius, .85f, distance * .5f + AgentRadius), obstacles,
                facing, Physics.AllLayers, QueryTriggerInteraction.Collide);
            if (count == obstacles.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Collider other = obstacles[i];
                if (!other.transform.IsChildOf(actor.transform) &&
                    (!other.isTrigger || (occupants & (1 << other.gameObject.layer)) != 0)) return false;
            }

            // Require stable support under both feet, including the last step onto the baked surface.
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / .15f));
            Vector3 side = facing * Vector3.right * .15f;
            for (int i = 0; i <= steps; i++)
            {
                Vector3 at = Vector3.Lerp(from, to, (float)i / steps);
                if (!Supported(at) || !Supported(at - side) || !Supported(at + side)) return false;
            }
            target = to;
            return true;
        }

        static bool Supported(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * .10f, Vector3.down, out var floor, .16f,
                World | 1, QueryTriggerInteraction.Ignore) && !floor.rigidbody && floor.normal.y >= .98f &&
            Mathf.Abs(floor.point.y - at.y) <= .035f;

        // Walk back under our own control only while the body and agent are both idle.
        // A blocked approach waits for clearance without consuming escape attempts.
        bool Rejoin(Participant adult)
        {
            if (Time.time < adult.RetryAt) return false;
            Transform root = adult.Actor.transform;
            if (!CanRejoin(adult.Actor, root.position, out var target))
            {
                adult.RetryAt = Time.time + .2f;
                adult.Visual.SetPlanarSpeed(0);
                return false;
            }
            Vector3 direction = Vector3.ProjectOnPlane(target - root.position, Vector3.up);
            if (direction.sqrMagnitude > .02f * .02f)
            {
                float step = Mathf.Min(direction.magnitude, CivilianVisual.WalkSpeed * Time.deltaTime);
                root.rotation = Quaternion.RotateTowards(root.rotation, Quaternion.LookRotation(direction),
                    450f * Time.deltaTime);
                root.position += direction.normalized * step;
                adult.Visual.SetPlanarSpeed(step / Time.deltaTime);
                return false;
            }
            adult.Visual.SetPlanarSpeed(0);
            if (adult.Agent) adult.Agent.enabled = true;
            var moving = EnsureAgent(adult);
            if (!moving || !moving.isOnNavMesh)
            {
                if (moving) moving.enabled = false;
                adult.RetryAt = Time.time + .2f;
                return false;
            }
            Stop(adult);
            adult.Rejoining = false;
            adult.BlockedGoal = null;
            adult.Mind.Stumble();
            return true;
        }

        static bool OnSurface(Vector3 feet) =>
            NavMesh.SamplePosition(feet, out var hit, .15f, NavMesh.AllAreas) &&
            Vector3.ProjectOnPlane(hit.position - feet, Vector3.up).sqrMagnitude <= .02f * .02f;

        // Standing adults get an agent only once they have to move.
        static NavMeshAgent EnsureAgent(Participant adult)
        {
            if (adult.Agent) return adult.Agent;
            if (!OnSurface(adult.Actor.transform.position)) return null;
            var added = adult.Actor.gameObject.AddComponent<NavMeshAgent>();
            added.radius = AgentRadius;
            added.avoidancePriority = adult.Priority;
            added.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            added.height = 1.75f;
            added.acceleration = 6f;
            added.angularSpeed = 450f;
            added.stoppingDistance = .16f;
            return adult.Agent = added;
        }

        public void Listen(BulletSimulator simulation)
        {
            if (shots != null) shots.Discharged -= Heard;
            shots = simulation;
            if (isActiveAndEnabled && shots != null) shots.Discharged += Heard;
        }

        void OnEnable()
        {
            hitListener = GameEvents.Subscribe<ActorHit>(OnHit);
            if (shots != null) shots.Discharged += Heard;
        }

        void OnDisable()
        {
            hitListener?.Dispose();
            hitListener = null;
            if (shots != null) shots.Discharged -= Heard;
            requested = false;
            foreach (Participant adult in adults)
            {
                var moving = adult.Agent;
                if (moving && moving.isActiveAndEnabled && moving.isOnNavMesh)
                {
                    moving.isStopped = true;
                    moving.ResetPath();
                }
                if (adult.Mind.State == CivilianState.Fleeing) adult.Mind.Stumble();
            }
        }

        // A distant impact can still startle its victim. Infer direction from the hit,
        // never from the current location of an unseen visitor.
        void OnHit(ActorHit hit)
        {
            if (hit.Info == null) return;
            foreach (Participant adult in adults)
                if (ReferenceEquals(adult.Actor, hit.Actor) && adult.Actor.IsAlive && !adult.Mind.Alarmed)
                    adult.Mind.Hear(hit.Info.Position - hit.Info.Velocity.Normalized() * 3, adult.Actor.Position);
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

        static void Stop(Participant adult)
        {
            var moving = adult.Agent;
            if (moving && moving.isActiveAndEnabled && moving.isOnNavMesh)
            {
                moving.isStopped = true;
                moving.ResetPath();
            }
            if (!adult.PhysicsPose) adult.Visual.SetPlanarSpeed(0);
        }

        public void ResetParticipants()
        {
            started = requested = false;
            arrivals = 0;
            resumeAt = 0;
            goal = end;
            foreach (Participant adult in adults)
            {
                Stop(adult);
                if (adult.Agent) adult.Agent.enabled = false;
                adult.Mind.Reset();
                adult.Rejoining = false;
                adult.RetryAt = 0;
                adult.BlockedGoal = null;
                adult.Actor.ResetActor();
                adult.UpdatePose();
                adult.Visual.ResetPose();
                adult.Refuge = adult.Actor.transform.position;
                if (adult == walkingAdult && OnSurface(adult.Refuge))
                    agent.enabled = true;
            }
        }

        void Drive(Participant adult)
        {
            adult.UpdatePose();
            var moving = adult.Agent;
            if (adult.PhysicsPose || !adult.Actor.IsAlive)
            {
                if (moving && moving.enabled)
                {
                    Stop(adult);
                    moving.enabled = false;
                }
                if (adult == walkingAdult) requested = false;
                adult.Rejoining = adult.Actor.IsAlive && (adult == walkingAdult || adult.Mind.Alarmed);
                adult.RetryAt = 0;
                adult.Mind.Stumble();
                return;
            }

            if (Time.deltaTime <= 0) return;
            var mind = adult.Mind;
            if (moving && (!moving.enabled || !moving.isOnNavMesh) && (adult == walkingAdult || mind.Alarmed))
            {
                if (moving.enabled) moving.enabled = false;
                adult.Rejoining = true;
                if (adult == walkingAdult) requested = false;
            }
            if (adult.Rejoining)
            {
                if (!Rejoin(adult))
                {
                    mind.Tick(Time.deltaTime, false);
                    return;
                }
                moving = adult.Agent;
            }
            bool alarmed = mind.Alarmed;
            if (alarmed && adult == walkingAdult) requested = false;
            if (mind.State == CivilianState.Startled && moving && moving.enabled && moving.isOnNavMesh &&
                (!moving.isStopped || moving.hasPath || moving.pathPending)) Stop(adult);

            bool exposed = mind.CheckExposure &&
                Exposed(UnityAxes.ToUnity(mind.Threat), adult.Actor.transform.position);
            if (mind.Tick(Time.deltaTime, exposed)) Flee(adult);
            else if (mind.State == CivilianState.Fleeing) Follow(adult);
            else if (alarmed && !mind.Alarmed)
            {
                Stop(adult);
                adult.BlockedGoal = null;
            }

            moving = adult.Agent;
            if (!moving || !moving.enabled || !moving.isOnNavMesh) return;
            if (adult == walkingAdult && !mind.Alarmed && started) Patrol();
            adult.Visual.SetPlanarSpeed(moving.isStopped ? 0 :
                Vector3.ProjectOnPlane(moving.velocity, Vector3.up).magnitude);
        }

        static void Blocked(Participant adult)
        {
            Stop(adult);
            if (adult.Mind.State == CivilianState.Fleeing) adult.BlockedGoal = adult.Refuge;
            adult.Mind.Blocked();
        }

        static void Follow(Participant adult)
        {
            var moving = adult.Agent;
            if (!moving || !moving.enabled || !moving.isOnNavMesh)
            {
                Blocked(adult);
                return;
            }
            var gap = Vector3.ProjectOnPlane(adult.Refuge - moving.transform.position, Vector3.up);
            bool complete = moving.hasPath && !moving.isPathStale &&
                moving.pathStatus == NavMeshPathStatus.PathComplete;
            adult.Mind.TrackRoute(Time.deltaTime, gap.magnitude, complete, moving.remainingDistance);
            if (adult.Mind.State == CivilianState.Fleeing) return;
            if (adult.Mind.State == CivilianState.Startled) adult.BlockedGoal = adult.Refuge;
            Stop(adult);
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
            agent.isStopped = false;
            agent.autoRepath = true;
            agent.stoppingDistance = .16f;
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
            // A stationary adult can be displaced before ever receiving an agent.
            if (!adult.Agent && !OnSurface(adult.Actor.transform.position))
            {
                adult.Rejoining = true;
                return;
            }
            var moving = EnsureAgent(adult);
            if (!moving || !moving.enabled || !moving.isOnNavMesh)
            {
                Blocked(adult);
                return;
            }
            probe ??= new NavMeshPath();
            Vec3 threat = adult.Mind.Threat;
            Vector3 eye = UnityAxes.ToUnity(threat), at = moving.transform.position;
            Vec3 self = UnityAxes.ToCore(at);

            taken.Clear();
            foreach (Participant other in adults)
            {
                if (other == adult) continue;
                taken.Add(other.Actor.Position);
                if (other.Mind.State == CivilianState.Fleeing)
                    taken.Add(UnityAxes.ToCore(other.Refuge));
            }
            if (adult.BlockedGoal.HasValue) taken.Add(UnityAxes.ToCore(adult.BlockedGoal.Value));
            adult.BlockedGoal = null;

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
                Vector3 local = transform.InverseTransformPoint(ground.position);
                // Leave the classroom opening and the outer entrance clear for the next adult.
                if (Mathf.Abs(local.z) < 1.2f && (Mathf.Abs(local.x - .48f) < .75f || local.x > 2.55f))
                    continue;
                int count = probe.GetCornersNonAlloc(corners);
                if (count < 2 || count == corners.Length) continue;
                float walk = 0, closest = float.MaxValue;
                for (int i = 1; i < count; ++i)
                {
                    walk += Vector3.Distance(corners[i - 1], corners[i]);
                    closest = Mathf.Min(closest, CivilianMind.LegDistance(threat,
                        UnityAxes.ToCore(corners[i - 1]), UnityAxes.ToCore(corners[i])));
                }
                if (walk < .25f) continue;
                refuges.Add(new Refuge(UnityAxes.ToCore(ground.position), walk, closest,
                    !Exposed(eye, ground.position)));
            }

            int best = CivilianMind.Choose(self, threat, refuges, taken);
            Refuge chosen = refuges[best];
            adult.Refuge = UnityAxes.ToUnity(chosen.Point);
            if (best == 0)
            {
                Stop(adult);
                if (chosen.Hidden) adult.Mind.Go(false);
                else adult.Mind.Blocked();
            }
            else
            {
                // Follow only a complete measured path. Re-evaluate danger if carving invalidates it.
                moving.autoRepath = false;
                moving.stoppingDistance = CivilianMind.StopDistance;
                moving.speed = CivilianMind.FleeSpeed;
                if (!moving.CalculatePath(adult.Refuge, probe) || probe.status != NavMeshPathStatus.PathComplete ||
                    !moving.SetPath(probe))
                {
                    Blocked(adult);
                    return;
                }
                moving.isStopped = false;
                adult.Mind.Go(true);
            }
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
            if (visitorObstacle) Destroy(visitorObstacle);
            if (crateObstacle) Destroy(crateObstacle);
            if (navigableRoom.valid) navigableRoom.Remove();
            if (data) Destroy(data);
        }
    }
}
