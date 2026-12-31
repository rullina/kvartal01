using System;
using System.Collections;
using System.IO;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoReactions;
using UnityEngine;

namespace Kvartal.Game.Checks
{
    [DefaultExecutionOrder(12000)]
    public sealed class ReactionProof : MonoBehaviour
    {
        const string Flag = "-kvReactionProof";
        KvartalGame game;
        SwatActor officer;
        BulletSimulator simulation;
        BulletHitInfo impact;
        IDisposable fallen, risen;
        IEnumerator route;
        int clock, deadline, falls, rises;
        long shot;
        double end;
        string stage = "install";
        bool finished;

        public static void Install(KvartalGame game)
        {
            if (Application.isEditor) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, Flag);
            if (index < 0) return;
            var run = game.gameObject.AddComponent<ReactionProof>();
            run.clock = Time.captureFramerate;
            try
            {
                string profile = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
                Require(Application.platform == RuntimePlatform.WindowsPlayer &&
                    game.gameObject.scene.name == "CourtyardNiva" && game.Range.Ready && !game.Range.Pilot.InTavda &&
                    Array.LastIndexOf(args, Flag) == index &&
                    !Array.Exists(args, a => a == "-kvGameReplay" || a == "-kvBench" || a == "-kvTavda" ||
                        a == "-nivaCheck" || a == "-kvYarikCheck" || a == "-batchmode" || a == "-nographics" ||
                        (a != Flag && a.StartsWith("-kv", StringComparison.Ordinal) && a.EndsWith("Proof", StringComparison.Ordinal))) &&
                    Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") != "1" &&
                    Directory.Exists(profile) && Path.IsPathRooted(profile) &&
                    Guid.TryParseExact(Path.GetFileName(profile), "N", out _) &&
                    !File.Exists(Path.Combine(profile, "courtyard.mission")), "use a fresh isolated Win64 courtyard");
                run.game = game;
                run.simulation = game.Range.Simulation;
                run.simulation.ProjectileHit += run.OnImpact;
                Time.captureFramerate = 60;
                run.deadline = Time.frameCount + 900;
                run.end = Time.realtimeSinceStartupAsDouble + 90;
                run.route = run.Run();
                Debug.Log($"KV-REACTION START sha={game.Revision}");
            }
            catch (Exception error) { run.Fail(error); }
        }

        static void Require(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }

        void LateUpdate()
        {
            if (finished) return;
            try
            {
                Require(Time.frameCount < deadline && Time.realtimeSinceStartupAsDouble < end, "timeout");
                Require(game.Range.Ready && !game.Range.RestartPending && !game.Range.Health.IsDowned, "session interrupted");
                if (officer)
                    Require(Application.isFocused && Time.timeScale > 0 && game.Range.Pilot.CanUseWeapon &&
                        officer.isActiveAndEnabled && officer.IsAlive, "interrupted or dead");
                if (route.MoveNext()) return;
                finished = true;
                Debug.Log($"KV-REACTION PASS sha={game.Revision} hits={officer.Body.HitCount} falls={falls} rises={rises}");
                Application.Quit(0);
            }
            catch (Exception error) { Fail(error); }
        }

        IEnumerator Run()
        {
            stage = "deploy";
            var range = game.Range;
            while (!Application.isFocused || !range.Pilot.CanUseWeapon) yield return null;
            var squad = range.Encounter;
            Require(squad && squad.Officers.Count == 4, "missing courtyard squad");
            squad.AfterExit();
            // The second post faces into open pavement, away from the raised sidewalk.
            while (!squad.Officers[1].isActiveAndEnabled) yield return null;
            officer = squad.Officers[1];
            var body = officer.Body;
            var pelvis = officer.transform.Find("D2 Bip01 Pelvis").GetComponent<Rigidbody>();
            Require(body.Armored && !body.ExternalMotion && body.HitCount == 0 && body.AimFactor == 1 &&
                body.DynamicCount == 0 && body.SegmentCount == 14, "unexpected initial officer");
            fallen = GameEvents.Subscribe<ActorKnockedDown>(e => { if (ReferenceEquals(e.Actor, officer)) falls++; });
            risen = GameEvents.Subscribe<ActorGotUp>(e => { if (ReferenceEquals(e.Actor, officer)) rises++; });

            stage = "light";
            double hp = officer.Hp;
            Fire(25);
            while (impact == null) yield return null;
            CheckHit(1, hp, 25);
            Require(body.Reacting && !body.Staggered && !body.Down && !body.Rising &&
                body.DynamicCount == 0 && Mathf.Abs(body.AimFactor - .76f) < .001f && falls == 0,
                "light hit missed aim penalty or stopped fight");
            Debug.Log($"KV-REACTION LIGHT hp={officer.Hp:F2} aim={body.AimFactor:F2}");

            stage = "heavy";
            hp = officer.Hp;
            float upright = pelvis.position.y;
            Fire(50);
            while (impact == null) yield return null;
            CheckHit(2, hp, 50);
            Require(body.Down && !body.Rising && body.DynamicCount == 14 && body.AimFactor == 0,
                "heavy hit failed to release rig");
            stage = "fall";
            float low = pelvis.position.y;
            while (body.Down)
            {
                low = Mathf.Min(low, pelvis.position.y);
                yield return null;
            }
            Require(body.Rising && falls == 1 && rises == 0 && upright - low >= .4f,
                $"missing physical fall or blend, drop={upright - low:F3}");
            Debug.Log($"KV-REACTION FALL hp={officer.Hp:F2} drop={upright - low:F3}");

            stage = "rise";
            while (body.Rising)
            {
                Require(body.DynamicCount == 0 && body.AimFactor == 0, "rig or aim active during blend");
                CheckLanding();
                yield return null;
            }
            CheckLanding();
            Require(!body.Down && body.DynamicCount == 0 && pelvis.position.y > low + .35f &&
                Mathf.Abs(body.AimFactor - .55f) < .001f, "incomplete rise");
            Debug.Log($"KV-REACTION RISE feet={officer.transform.position:F3} support=5 clear=true");
            stage = "recover";
            while (body.AimFactor < 1f)
            {
                Require(!body.Down && !body.Rising, "second collapse");
                yield return null;
            }
            Require(falls == 1 && rises == 1 && body.HitCount == 2 && body.DynamicCount == 0 &&
                officer.Decision != SwatDecision.Down && body.AimFactor == 1, "recovery event or aim mismatch");
        }

        void Fire(double damage)
        {
            Physics.SyncTransforms();
            var center = officer.transform.Find("D2 Bip01 Spine2").GetComponent<Collider>().bounds.center;
            var direction = officer.transform.forward;
            impact = null;
            simulation.Fire(UnityAxes.ToCore(center - direction * .5f), UnityAxes.ToCore(direction * 330),
                9.8, .12, damage, "rifle");
            shot = simulation.FiredCount;
        }

        void OnImpact(long sequence, BulletHitInfo info)
        {
            if (sequence == shot) impact = info;
        }

        void CheckHit(int count, double before, double damage)
        {
            Require(impact.Collider is UnityBulletCollider hit && hit.Collider.transform.IsChildOf(officer.transform) &&
                impact.Zone == "torso" && impact.Source == "rifle" && impact.Damage == damage && impact.IsTarget &&
                !impact.Killed && officer.IsAlive && officer.Body.HitCount == count &&
                Math.Abs(before - officer.Hp - damage * .75) < .001,
                $"unexpected contact zone={impact.Zone} hp={officer.Hp:F2}");
        }

        void CheckLanding()
        {
            var root = officer.transform;
            int ground = 1 | CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
            int solid = 1 | CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle);
            for (int i = 0; i < 5; i++)
            {
                var offset = i == 0 ? Vector3.zero :
                    new Vector3(i % 2 == 0 ? -.15f : .15f, 0, i <= 2 ? -.15f : .18f);
                var at = root.position + root.rotation * offset;
                Require(Physics.Raycast(at + Vector3.up * .1f, Vector3.down, out var floor,
                    .16f, ground, QueryTriggerInteraction.Ignore) && !floor.rigidbody && floor.normal.y >= .98f &&
                    Mathf.Abs(floor.point.y - at.y) <= .035f, $"unsupported foot sample {i} at {at:F3}");
            }
            Require(!Physics.CheckBox(root.position + Vector3.up, new Vector3(.4f, .96f, .46f),
                root.rotation, solid, QueryTriggerInteraction.Ignore), $"blocked landing at {root.position:F3}");
        }

        void Fail(Exception error)
        {
            finished = true;
            Debug.LogError($"KV-REACTION FAIL stage={stage} frame={Time.frameCount} falls={falls} rises={rises} {error}");
            Application.Quit(2);
        }

        void OnDestroy()
        {
            if (simulation != null) simulation.ProjectileHit -= OnImpact;
            fallen?.Dispose();
            risen?.Dispose();
            Time.captureFramerate = clock;
        }
    }
}
