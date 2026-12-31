using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.School.Fire;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.SceneManagement;
using Point = System.Numerics.Vector3;

namespace Kvartal.DemoRange
{
    [DisallowMultipleComponent]
    public sealed class CourtyardFire : MonoBehaviour
    {
        CourtyardDestruction scene;
        NivaPilot pilot;
        PlayerHealth health;
        Func<bool> canPlay;
        PropFire fire;
        CratePlumes plumes;
        IActor[] actors;
        FirePath path;
        Transform recipient;

        public int BurningCount => fire?.BurningCount ?? 0;
        public int ParticleCount => plumes?.Count ?? 0;

        bool Running => isActiveAndEnabled && canPlay() &&
            pilot && pilot.isActiveAndEnabled && !pilot.MenuPaused && !pilot.InCutscene &&
            !pilot.ComparisonOpen && !health.IsDowned &&
            scene && scene.isActiveAndEnabled;

        public static CourtyardFire Install(CourtyardDestruction destruction, NivaPilot driver,
            PlayerHealth player, Func<bool> canPlay)
        {
            if (canPlay == null) throw new ArgumentNullException(nameof(canPlay));
            if (!destruction || !driver || player == null)
                throw new ArgumentException("Fire requires the courtyard, pilot and shared player health.");
            if (destruction.TryGetComponent<CourtyardFire>(out var installed)) return installed;
            if (destruction.Props.Count != PropFire.MaxProps)
                throw new InvalidOperationException("Fire expects the three marked school crates.");
            var effect = new CratePlumes(destruction.transform);
            var result = destruction.gameObject.AddComponent<CourtyardFire>();
            result.scene = destruction;
            result.pilot = driver;
            result.health = player;
            result.canPlay = canPlay;
            result.path = new FirePath(destruction.gameObject.scene.GetPhysicsScene());
            result.actors = destruction.GetComponentsInChildren<IActor>(true);
            result.plumes = effect;
            if (result.isActiveAndEnabled) result.Bind();
            return result;
        }

        void OnEnable()
        {
            if (scene) Bind();
        }

        void Bind()
        {
            if (fire == null) ResetFire();
            scene.PropHit += OnHit;
        }

        void OnDisable()
        {
            if (scene) scene.PropHit -= OnHit;
            Extinguish();
        }

        void OnDestroy() => plumes?.Dispose();

        // Suppression keeps consumed wood spent. Only a full run reset may restore it.
        public void Extinguish()
        {
            fire?.Extinguish();
            plumes?.Clear();
        }

        public void ResetFire()
        {
            plumes.Clear();
            fire = new PropFire(scene.Props.Count, Visible, Scorch, Contact, WindowDraft);
        }

        void OnHit(CourtyardBreakable prop, DamageInfo hit)
        {
            if (hit.Kind == DamageKind.Fire || !Running) return;
            for (int i = 0; i < scene.Props.Count; i++)
                if (scene.Props[i] == prop) fire.Hit(i, hit);
        }

        void Update()
        {
            if (fire == null || (fire.Sleeping && ParticleCount == 0) || !Running) return;
            float delta = Time.deltaTime;
            if (delta <= 0) return;
            var props = scene.Props;
            for (int i = 0; i < props.Count; i++)
            {
                var prop = props[i];
                fire.Sync(i, Geo.FromContract(UnityAxes.ToCore(prop.transform.position)), prop.IsAlive);
            }
            fire.Advance(delta);
            if (fire != null && Running) plumes.Tick(delta, fire, props, path);
        }

        // Probe only burning slots at the heat step. Restored panes stop contributing immediately.
        Point WindowDraft(int slot)
        {
            var crate = scene.Props[slot].transform;
            Point draft = Point.Zero;
            var windows = scene.Windows;
            for (int i = 0; i < windows.Count; i++)
            {
                var pane = windows[i];
                if (!pane.Broken) continue;
                var center = pane.Center;
                var outward = pane.transform.forward;
                var flow = PropFire.WindowDraft(Geo.FromContract(UnityAxes.ToCore(center)),
                    Geo.FromContract(UnityAxes.ToCore(outward)), Geo.FromContract(UnityAxes.ToCore(crate.position)));
                if (flow != Point.Zero && path.Clear(center - outward * .12f, crate.position, null, crate))
                    draft += flow;
            }
            return draft;
        }

        void Scorch(int slot, double amount)
        {
            var prop = scene.Props[slot];
            if (Running && prop.IsAlive) prop.ApplyFire(amount);
        }

        void Contact()
        {
            foreach (var actor in actors)
            {
                if (!(actor is Behaviour body) || !body || !body.isActiveAndEnabled || !actor.IsAlive) continue;
                recipient = body.transform;
                var hit = fire.Exposure(Geo.FromContract(actor.Position) + Point.UnitY * .55f, false);
                recipient = null;
                if (hit.Amount > 0) actor.TakeDamage(hit);
            }

            if (pilot.IsDriving || !pilot.WalkingController || !pilot.WalkingController.enabled) return;
            recipient = pilot.WalkingController.transform;
            var feet = UnityAxes.ToCore(pilot.PlayerPosition);
            var burn = fire.Exposure(Geo.FromContract(feet) + Point.UnitY * .42f, true);
            recipient = null;
            if (burn.Amount > 0) health.Damage(burn.Amount, burn.Origin);
        }

        Transform CrateAt(Vector3 point)
        {
            var props = scene.Props;
            for (int i = 0; i < props.Count; i++)
                if (props[i].transform.position == point) return props[i].transform;
            return null;
        }

        bool Visible(Point a, Point b)
        {
            var start = UnityAxes.ToUnity(Geo.ToContract(a));
            var end = UnityAxes.ToUnity(Geo.ToContract(b));
            return path.Clear(start, end, CrateAt(start), recipient ? recipient : CrateAt(end));
        }
    }
}
