using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    /// <summary>One encounter per courtyard root. The original officer remains Yarik's target.</summary>
    [DisallowMultipleComponent]
    public sealed class D2Encounter : MonoBehaviour
    {
        public const int BulletMask = 1 | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11);
        readonly List<SwatActor> officers = new List<SwatActor>(4);
        public IReadOnlyList<SwatActor> Officers => officers;
        public SwatActor Officer => officers.Count == 0 ? null : officers[0];
        public DemoPane Window { get; private set; }
        SquadFormation squad;

        public static D2Encounter Install(Transform yard, Transform playerEye,
            BulletSimulator sharedSimulation = null, PlayerHealth playerHealth = null)
        {
            if (!yard || !playerEye) throw new ArgumentNullException(!yard ? nameof(yard) : nameof(playerEye));
            if (yard.TryGetComponent<D2Encounter>(out var existing)) return existing;
            var start = yard.Find("SwatStart");
            var cover = yard.Find("Cover");
            var pane = yard.Find("Pane");
            if (!start || !cover || !pane)
                throw new InvalidOperationException("D2 requires SwatStart, Cover and Pane under the supplied yard.");
            var actor = Resources.Load<GameObject>("D2Officer");
            var window = Resources.Load<GameObject>("D2Window");
            if (!actor || !window) throw new InvalidOperationException("Missing D2Officer or D2Window prefab.");
            var result = InstallWindow(yard, pane, window);
            result.AddOfficer(actor, start, cover, playerEye, sharedSimulation, playerHealth);
            return result;
        }

        static D2Encounter InstallWindow(Transform yard, Transform pane, GameObject window)
        {
            var result = yard.gameObject.AddComponent<D2Encounter>();
            result.Window = Instantiate(window, pane.position, pane.rotation, yard).GetComponent<DemoPane>();
            result.Window.Initialize();
            return result;
        }

#if KVARTAL_ONE_MAP
        // Tavda keeps the field props without creating a squad, even in standby.
        public static D2Encounter InstallCoverOnly(Transform yard)
        {
            if (!yard) throw new ArgumentNullException(nameof(yard));
            if (yard.TryGetComponent<D2Encounter>(out var existing))
            {
                if (existing.Officers.Count == 0) return existing;
                throw new InvalidOperationException("Cover must have its own root.");
            }
            var pane = yard.Find("Pane");
            var window = Resources.Load<GameObject>("D2Window");
            if (!pane || !window) throw new InvalidOperationException("Missing Pane or D2Window prefab.");
            var result = InstallWindow(yard, pane, window);
            SquadFormation.BuildPosts(yard);
            return result;
        }
#endif

        void AddOfficer(GameObject prefab, Transform start, Transform cover, Transform eye,
            BulletSimulator simulation, PlayerHealth health)
        {
            var actor = Instantiate(prefab, start.position, start.rotation, transform).GetComponent<SwatActor>();
            actor.Bind(start, cover, eye, simulation, health);
            actor.StandBy();
            officers.Add(actor);
        }

        // The game composition root binds the live actor decisions. No optional fallback for squads.
        public delegate void BindGuards(SwatActor actor, Func<Vector3, Vector3, bool> canFire,
            Func<Vector3, Vector3, bool> canMove);

        // Check ownership again on impact. A body can enter a clear lane during projectile flight.
        public static bool BlocksPoliceHit(SwatSegment segment, BulletHitInfo info)
        {
            if (info.Source != "police" && info.Source != "swat") return false;
            var encounter = segment.GetComponentInParent<D2Encounter>();
            if (!encounter || encounter.squad == null) return false;
            foreach (var officer in encounter.officers)
                if (officer && officer.Body == segment.Owner) return true;
            return false;
        }

        public static D2Encounter InstallCourtyard(Transform yard, Transform playerEye,
            BulletSimulator simulation, PlayerHealth health, Func<bool> combatAllowed, BindGuards bindGuards)
        {
            bool trace = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") == "1";
            if (SquadRules.UseSquad(Environment.GetCommandLineArgs(), trace))
                return InstallSquad(yard, playerEye, simulation, health, combatAllowed, bindGuards);
            var encounter = Install(yard, playerEye, simulation, health);
            encounter.Officer.AlertOnSight = false;
            return encounter;
        }

        // Only the normal game opts in. Demos and single-officer fixtures keep Install.
        public static D2Encounter InstallSquad(Transform yard, Transform playerEye,
            BulletSimulator simulation, PlayerHealth health, Func<bool> combatAllowed, BindGuards bindGuards)
        {
            if (simulation == null) throw new ArgumentNullException(nameof(simulation));
            if (health == null) throw new ArgumentNullException(nameof(health));
            if (combatAllowed == null) throw new ArgumentNullException(nameof(combatAllowed));
            if (bindGuards == null) throw new ArgumentNullException(nameof(bindGuards));
            if (yard && yard.TryGetComponent<D2Encounter>(out var existing))
            {
                if (existing.squad != null) return existing;
                throw new InvalidOperationException("Choose the squad before installing the single encounter.");
            }

            var encounter = Install(yard, playerEye, simulation, health);
            var formation = new SquadFormation(yard, encounter.Officers, playerEye, combatAllowed);
            var prefab = Resources.Load<GameObject>("D2Officer");
            for (int i = 1; i < formation.Count; i++)
                encounter.AddOfficer(prefab, formation.Start(i), formation.Cover(i), playerEye, simulation, health);
            formation.Bind(bindGuards);
            encounter.squad = formation;
            return encounter;
        }

        public void AfterExit()
        {
            if (officers.Count == 0) return;
            if (squad == null)
            {
                if (Officer.gameObject.activeSelf) return;
                Officer.gameObject.SetActive(true);
                Officer.ResetActor();
                return;
            }
            CancelInvoke(nameof(Deploy));
            Deploy();
        }

        void Deploy()
        {
            if (!squad.TryDeploy()) Invoke(nameof(Deploy), .5f);
        }

        // Call after the session owner's ResetSession, before the next drive.
        public void ResetEncounter()
        {
            CancelInvoke(nameof(Deploy));
            squad?.Reset();
            foreach (var actor in officers) actor.StandBy();
            Window.ResetPane();
        }
    }
}
