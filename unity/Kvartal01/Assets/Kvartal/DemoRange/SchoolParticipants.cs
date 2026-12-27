using System;
using System.Collections.Generic;
using Kvartal.Actors.Civilian;
using Kvartal.Actors.Navigation;
using Kvartal.Contracts;
using Kvartal.DemoReactions;
using UnityEngine;
using UnityEngine.AI;

namespace Kvartal.DemoRange
{
    sealed class SchoolParticipants : MonoBehaviour
    {
        const float AgentRadius = .26f;

        sealed class Participant
        {
            public SwatActor Actor { get; }
            public CivilianVisual Visual { get; }
            public bool PhysicsPose { get; private set; }

            readonly Animator animator;
            readonly Transform hips, physicsHips;
            readonly List<(Transform source, Transform target, Quaternion offset)> joints = new();

            public Participant(SwatActor actor, CivilianVisual visual)
            {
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
        NavMeshData data;
        NavMeshDataInstance navigableRoom;
        NavMeshAgent agent;
        NavMeshActor walker;
        Participant walkingAdult;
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

            foreach (Transform marker in markers)
            {
                var actor = Instantiate(rig, marker.position, marker.rotation, room).GetComponent<SwatActor>();
                actor.name = marker.name;
                actor.Initialize();
                actor.AlertOnSight = false;
                actor.Body.Armored = false;
                var civilian = new Participant(actor, Instantiate(visual, actor.transform, false));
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
            agent = participant.Actor.gameObject.AddComponent<NavMeshAgent>();
            agent.radius = AgentRadius;
            agent.height = 1.75f;
            agent.acceleration = 6f;
            agent.angularSpeed = 450f;
            walker = new NavMeshActor(agent, "civilian");
            agent.stoppingDistance = .16f;
            if (!agent.isOnNavMesh)
                throw new InvalidOperationException("CourtyardNiva's walking adult is off the school NavMesh.");
        }

        void LateUpdate()
        {
            foreach (Participant adult in adults) adult.UpdatePose();
            Vector3 relative = visitor.position - transform.position;
            started |= relative.x > -3.4f && relative.x < 3.4f && Mathf.Abs(relative.z) < 2.75f;
            if (!started) return;
            if (walkingAdult.PhysicsPose)
            {
                if (agent.enabled) agent.enabled = false;
                requested = false;
                return;
            }
            if (!agent.enabled)
            {
                if (!NavMesh.SamplePosition(agent.transform.position, out _, .16f, NavMesh.AllAreas)) return;
                agent.enabled = true;
            }
            if (!agent.isOnNavMesh || agent.pathPending) return;

            walkingAdult.Visual.SetPlanarSpeed(Vector3.ProjectOnPlane(agent.velocity, Vector3.up).magnitude);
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
            if (navigableRoom.valid) navigableRoom.Remove();
            if (data) Destroy(data);
        }
    }
}
