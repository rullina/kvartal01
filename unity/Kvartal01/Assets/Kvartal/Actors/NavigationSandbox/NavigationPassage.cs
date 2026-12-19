using System;
using System.Collections;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.AI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Actors.Navigation.Sandbox
{
    public sealed class NavigationPassage : MonoBehaviour
    {
        public const float AgentRadius = .32f;
        const float PassageEdge = 1.65f;
        const string Marker = "KV-NAV-SANDBOX";

        public Transform geometry;
        public NavMeshObstacle trolley;
        public NavMeshAgent[] agents;
        public Transform[] starts;
        public Transform[] goals;
        public string buildRevision = "local";

        NavMeshData data;
        NavMeshDataInstance mesh;
        NavMeshActor[] actors;
        NavMeshPath probe;
        bool checking;
        bool ready;
        bool running;
        string status;

        void Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            checking = Array.IndexOf(args, "-kvNavigationCheck") >= 0;
            int revision = Array.IndexOf(args, "-kvNavigationRevision");
            if (checking && (gameObject.scene.name != "NavigationPassage" ||
                (revision >= 0 && (revision + 1 >= args.Length || args[revision + 1] != buildRevision))))
            {
                Fail("Scene or source revision does not match the run");
                return;
            }

            data = BakeMesh();
            if (!data)
            {
                Fail("Unity did not bake the passage NavMesh");
                return;
            }
            mesh = NavMesh.AddNavMeshData(data);
            probe = new NavMeshPath();
            actors = new NavMeshActor[agents.Length];
            for (int i = 0; i < agents.Length; ++i)
            {
                agents[i].enabled = true;
                actors[i] = new NavMeshActor(agents[i], "civilian");
                if (!agents[i].isOnNavMesh)
                {
                    Fail($"Agent {i + 1} is off the baked NavMesh at the start");
                    return;
                }
            }
            ready = true;
            StartCoroutine(Exercise());
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            bool replay = Keyboard.current?.rKey.wasPressedThisFrame == true;
#else
            bool replay = Input.GetKeyDown(KeyCode.R);
#endif
            if (!checking && ready && !running && replay) StartCoroutine(Exercise());
        }

        void OnGUI()
        {
            if (!checking && !string.IsNullOrEmpty(status))
                GUI.Label(new Rect(20, 14, 470, 24), ready && !running ? $"{status}  ·  R — повторить" : status);
        }

        void OnDestroy()
        {
            if (mesh.valid) mesh.Remove();
            if (data) Destroy(data);
        }

        public NavMeshData BakeMesh()
        {
            var sources = new List<NavMeshBuildSource>();
            Physics.SyncTransforms();
            NavMeshBuilder.CollectSources(geometry, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            var settings = NavMesh.GetSettingsByID(agents[0].agentTypeID);
            settings.agentRadius = AgentRadius;
            settings.agentHeight = 1.75f;
            settings.agentClimb = .25f;
            var bounds = new Bounds(geometry.position + Vector3.up, new Vector3(12f, 5f, 16f));
            return NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        }

        IEnumerator Exercise()
        {
            running = true;
            var positionsBeforeReroute = new Vector3[agents.Length];
            var previous = new Vector3[agents.Length];
            var crossing = new float[agents.Length];

            for (int pass = 0; pass < 2; ++pass)
            {
                bool reroute = pass == 1;
                trolley.gameObject.SetActive(false);
                status = "Проход открыт";
                for (int i = 0; i < agents.Length; ++i)
                {
                    actors[i].Place(UnityAxes.ToCore(starts[i].position), 0f);
                    crossing[i] = float.NaN;
                }
                yield return Until(() => RoutesCross(-1), 6f);
                if (!RoutesCross(-1))
                {
                    Fail("No complete route through the open passage");
                    yield break;
                }
                SendToGoals();

                if (reroute)
                {
                    yield return Until(LeftStartingPads, 6f);
                    if (!LeftStartingPads())
                    {
                        Fail("Agents did not start moving before the passage was closed");
                        yield break;
                    }

                    for (int i = 0; i < agents.Length; ++i)
                    {
                        positionsBeforeReroute[i] = agents[i].transform.position;
                        agents[i].isStopped = true;
                    }
                    trolley.gameObject.SetActive(true);
                    status = "Проход перекрыт тумбой · поиск обхода";
                    yield return Until(() => RoutesCross(1), 6f);
                    if (!RoutesCross(1) || !KeptPosition(positionsBeforeReroute))
                    {
                        Fail("Closing the passage did not yield a complete detour from the current positions");
                        yield break;
                    }
                    SendToGoals();
                    status = "Обход справа";
                }

                for (int i = 0; i < agents.Length; ++i)
                    previous[i] = transform.InverseTransformPoint(agents[i].transform.position);
                float deadline = Time.realtimeSinceStartup + 22f;
                while (true)
                {
                    for (int i = 0; i < agents.Length; ++i)
                    {
                        Vector3 current = transform.InverseTransformPoint(agents[i].transform.position);
                        if (float.IsNaN(crossing[i]) && TryCrossing(previous[i], current, out float x)) crossing[i] = x;
                        previous[i] = current;
                    }

                    if (ReachedGoals()) break;
                    if (Time.realtimeSinceStartup >= deadline)
                    {
                        Fail(reroute ? "An agent did not reach its goal after the detour" : "An agent did not reach its goal on the open route");
                        yield break;
                    }
                    yield return null;
                }

                int expected = reroute ? 1 : -1;
                foreach (float x in crossing)
                {
                    if (!(x * expected > PassageEdge))
                    {
                        Fail($"Agent reached the wrong passage, crossing={x:F2}");
                        yield break;
                    }
                }
                Debug.Log($"{Marker} {(reroute ? "DETOUR" : "OPEN")} agents={agents.Length} crossingA={crossing[0]:F2} crossingB={crossing[1]:F2}");
                if (!checking && !reroute) yield return new WaitForSeconds(.8f);
            }

            running = false;
            status = "Оба маршрута пройдены";
            if (checking)
            {
                Debug.Log($"{Marker} PASS sha={buildRevision} scene=NavigationPassage agents={agents.Length} routes=2");
                Application.Quit(0);
            }
        }

        void SendToGoals()
        {
            for (int i = 0; i < agents.Length; ++i)
            {
                agents[i].isStopped = false;
                actors[i].RunTo(UnityAxes.ToCore(goals[i].position));
            }
        }

        bool RoutesCross(int side)
        {
            for (int i = 0; i < agents.Length; ++i)
                if (!PathCrosses(agents[i].transform.position, goals[i].position, agents[i].agentTypeID, side, probe))
                    return false;
            return true;
        }

        public bool PathCrosses(Vector3 from, Vector3 to, int agentType, int side, NavMeshPath path)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
            if (!NavMesh.CalculatePath(from, to, filter, path) || path.status != NavMeshPathStatus.PathComplete)
                return false;
            Vector3[] corners = path.corners;
            for (int i = 1; i < corners.Length; ++i)
                if (TryCrossing(transform.InverseTransformPoint(corners[i - 1]), transform.InverseTransformPoint(corners[i]), out float x))
                    return x * side > PassageEdge;
            return false;
        }

        static bool TryCrossing(Vector3 from, Vector3 to, out float x)
        {
            x = 0f;
            if (from.z >= 0f || to.z < 0f) return false;
            x = Mathf.Lerp(from.x, to.x, -from.z / (to.z - from.z));
            return true;
        }

        bool LeftStartingPads()
        {
            for (int i = 0; i < agents.Length; ++i)
                if (Vector3.Distance(starts[i].position, agents[i].transform.position) < .33f) return false;
            return true;
        }

        bool KeptPosition(Vector3[] before)
        {
            for (int i = 0; i < agents.Length; ++i)
                if (Vector3.Distance(before[i], agents[i].transform.position) > .20f) return false;
            return true;
        }

        bool ReachedGoals()
        {
            for (int i = 0; i < agents.Length; ++i)
                if (!agents[i].isOnNavMesh || actors[i].HasGoal || Vector3.Distance(goals[i].position, agents[i].transform.position) > .65f)
                    return false;
            return true;
        }

        static WaitUntil Until(Func<bool> ready, float timeout)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            return new WaitUntil(() => ready() || Time.realtimeSinceStartup >= deadline);
        }

        void Fail(string reason)
        {
            foreach (var agent in agents)
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            running = false;
            status = "Маршрут не завершён";
            Debug.LogError($"{Marker} FAIL {reason}");
            if (checking) Application.Quit(1);
        }
    }
}
