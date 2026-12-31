using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoRange;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace Kvartal.Game.Checks
{
    public sealed partial class VehicleProof
    {
        Collider expected;
        bool landed;
        CourtyardBreakable crate;
        int fireTicks, crateShots;
        double firstHealth;

        void Expect(Transform target, Vector3 origin, Vector3 direction, float distance)
        {
            var world = new UnityBulletWorld
            {
                mask = DemoReactions.D2Encounter.BulletMask,
                playerRoot = game.Range.Feet,
                ignoredCollider = Pilot.WalkingController
            };
            Require(world.Raycast(UnityAxes.ToCore(origin), UnityAxes.ToCore(origin + direction * distance),
                true, out var hit), $"clear ray to {target.name} from {origin:F3}");
            expected = (hit.Collider as UnityBulletCollider)?.Collider;
            Require(expected && expected.transform.IsChildOf(target) && hit.Collider.Target != null,
                $"expected {target.name}, first collider {expected} from {origin:F3}");
            landed = false;
        }

        void OnHit(BulletHitInfo hit)
        {
            if (hit.Source != "rifle" || hit.Damage != 25 || !expected ||
                !(hit.Collider is UnityBulletCollider actual) || actual.Collider != expected) return;
            hits++;
            landed = true;
            Debug.Log($"KV-VEHICLE HIT {hits} via={(stage == "pistol" ? "input" : "simulator")} collider={expected.name} at={UnityAxes.ToUnity(hit.Position):F3}");
            expected = null;
        }

        // Probe a known face using the live session's mask, physics steps and damage receivers.
        // No manual simulation stepping, hit dispatch or direct damage calls.
        IEnumerable<KeyboardState> Shoot(Transform target, Vector3 origin, Vector3 direction)
        {
            Expect(target, origin, direction, .8f);
            game.Range.Simulation.Fire(UnityAxes.ToCore(origin), UnityAxes.ToCore(direction * 330f),
                9.8, .12, 25, "rifle");
            int frame = Time.frameCount;
            while (!landed)
            {
                Require(Time.frameCount - frame < 60, $"no impact on {expected}");
                yield return default;
            }
        }

        IEnumerable<KeyboardState> DamageCar(NivaPilotCar car, int previous)
        {
            var t = car.transform;
            Step(car == niva ? "niva" : "patrol");
            Require(car.EngineLoss == 0 && car.FlatMask == 0 && car.ShotCount == previous, "initial mechanics");
            // Front left, then rear right. Both the Niva and the longer patrol map these points to the hubs.
            foreach (int side in new[] { -1, 1 })
            {
                var origin = t.TransformPoint(new Vector3(1.3f * side, .44f, -1.15f * side));
                foreach (var tick in Shoot(t, origin, -side * t.right)) yield return tick;
                Require(car.FlatMask == (side < 0 ? 1 : 9) && car.Pull < 0 && car.EngineLoss == 0 &&
                    car.ShotCount == ++previous, $"tyre mask={car.FlatMask} pull={car.Pull} shots={car.ShotCount}");
                Debug.Log($"KV-VEHICLE TYRE {stage} mask={car.FlatMask} pull={car.Pull:F2}");
            }
            for (int i = 1; i <= 4; i++)
            {
                var origin = t.TransformPoint(new Vector3(0, .78f, 2.42f));
                foreach (var tick in Shoot(t, origin, -t.forward)) yield return tick;
                Require(car.EngineLoss == i * .25 && car.FlatMask == 9 && car.ShotCount == ++previous,
                    $"engine={car.EngineLoss} shots={car.ShotCount} round={i}");
                Debug.Log($"KV-VEHICLE ENGINE {stage} loss={car.EngineLoss:F2} shots={car.ShotCount}");
            }
        }

        static bool Blocked(Vector3 point, Vector3 direction) =>
            Physics.Raycast(point - direction * .35f, direction, .7f, NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore);

        void OnProp(CourtyardBreakable target, DamageInfo hit)
        {
            if (!crate || target != crate) return;
            if (hit.Kind == DamageKind.Fire && hit.Amount > 0) fireTicks++;
            if (hit.Kind == DamageKind.Bullet && ++crateShots == 1) firstHealth = target.Health;
        }

        IEnumerable<KeyboardState> School()
        {
            var site = game.Destruction;
            Step("wall");
            var wall = site.Walls[1];
            var floor = wall.transform.position;
            var upper = floor + Vector3.up * 1.59f;
            var lower = floor + Vector3.up * .55f;
            var dir = -wall.transform.right;
            Require(wall.Health == 125 && Blocked(upper, dir) && Blocked(lower, dir), "missing intact wall");
            for (int i = 1; i <= 5; i++)
            {
                var point = i <= 3 ? upper : lower;
                foreach (var tick in Shoot(wall.transform, point - dir * .35f, dir)) yield return tick;
                bool high = Blocked(upper, dir), low = Blocked(lower, dir);
                Debug.Log($"KV-VEHICLE WALL round={i} hp={wall.Health} high={high} low={low}");
                Require(wall.Health == 125 - 25 * i && high == (i < 3) && low == (i < 5) &&
                    wall.IsAlive == (i < 5), "wrong wall opening");
            }
            Require(Blocked(floor, Vector3.down) && Blocked(floor + Vector3.up * 2.6f, dir) &&
                site.Walls[0].Health == 125, "breach damaged nearby structure");

            Step("glass");
            var pane = site.Windows[1];
            dir = pane.transform.forward;
            var center = pane.Center;
            Require(!pane.Broken && Blocked(center, dir), "missing intact glass");
            foreach (var tick in Shoot(pane.transform, center - dir * .35f, dir)) yield return tick;
            Require(pane.Broken && pane.ActiveShards > 0 && !Blocked(center, dir) &&
                Blocked(center + pane.transform.right * .25f, dir) && !site.Windows[0].Broken,
                "glass, shards or guard mismatch");
            Debug.Log($"KV-VEHICLE GLASS shards={pane.ActiveShards} open=True guard=True");

            Step("fire");
            crate = site.Props[1];
            Require(crate.Health == 75 && game.Fire.BurningCount == 0, "crate already damaged or burning");
            for (int i = 1; i <= 3; i++)
            {
                var origin = crate.transform.position + Vector3.up * .5f;
                foreach (var tick in Shoot(crate.transform, origin, Vector3.down)) yield return tick;
                Require(crateShots == i && firstHealth == 50, "wrong crate bullet event or initial loss");
                if (i != 1) continue;
                while (fireTicks == 0 || game.Fire.BurningCount == 0 || game.Fire.ParticleCount == 0)
                    yield return default;
                Require(game.Fire.BurningCount <= 3 && game.Fire.ParticleCount <= 114 &&
                    crate.IsAlive && crate.Health < firstHealth, "no bounded fire damage on shot crate");
                Debug.Log($"KV-VEHICLE FIRE cells={game.Fire.BurningCount} particles={game.Fire.ParticleCount} hp={crate.Health:F2}");
            }
            Require(!crate.IsAlive && crate.Health == 0 && !crate.gameObject.activeInHierarchy &&
                !Blocked(crate.transform.position, Vector3.forward), "destroyed crate still present");
            Debug.Log($"KV-VEHICLE CRATE hp={crate.Health} shots={crateShots} fireTicks={fireTicks}");
        }
    }
}
