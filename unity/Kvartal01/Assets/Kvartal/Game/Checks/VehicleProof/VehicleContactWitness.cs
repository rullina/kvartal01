using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Contracts;
using Kvartal.DemoReactions;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace Kvartal.Game.Checks
{
    // Observe the same PhysX collision as VehiclePersonContacts, without forwarding it.
    public sealed class VehicleContactWitness : MonoBehaviour
    {
        internal SwatActor Officer;
        internal double ContactAt = -1, WoundAt = -1, Loss;
        internal int Wounds, Falls;
        internal readonly HashSet<double> OfficerContacts = new();

        void OnCollisionEnter(Collision collision)
        {
            if (collision.contactCount == 0 || !collision.collider ||
                !collision.collider.TryGetComponent<SwatSegment>(out var part) ||
                part.GetComponentInParent<SwatActor>() != Officer) return;

            // A glancing touch may precede the damaging contact on another limb.
            double tick = Time.fixedTimeAsDouble;
            OfficerContacts.Add(tick);
            if (ContactAt < 0) ContactAt = tick;
        }

        internal void OnWound(double loss, Vector3 at, string zone)
        {
            Wounds++;
            WoundAt = Time.fixedTimeAsDouble;
            if (zone == null) Loss += loss;
        }
    }

    public sealed partial class VehicleProof
    {
        const string ContactFlag = "-kvVehicleContactProof";
        bool checkContact;

        static bool ContactRequested(string[] args)
        {
            int index = Array.IndexOf(args, ContactFlag);
            if (index < 0) return false;
            string profile = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            Require(index == Array.LastIndexOf(args, ContactFlag) && Application.platform == RuntimePlatform.WindowsPlayer &&
                !Array.Exists(args, a => a == "-kvTavda" || a == "-batchmode" || a == "-nographics" ||
                    (a != Flag && a != ContactFlag && a.StartsWith("-kv", StringComparison.Ordinal) &&
                        a.EndsWith("Proof", StringComparison.Ordinal))) &&
                Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") != "1" &&
                Directory.Exists(profile) && Path.IsPathRooted(profile) &&
                Guid.TryParseExact(Path.GetFileName(profile), "N", out _) &&
                !File.Exists(Path.Combine(profile, "courtyard.mission")), "use one isolated patrol contact run");
            return true;
        }

        IEnumerable<KeyboardState> PatrolContact()
        {
            Step("contact");
            var squad = game.Range.Encounter.Officers;
            Require(squad.Count == 4, "expected a full courtyard squad");
            var officer = squad[3];
            var body = patrol.GetComponent<Rigidbody>();
            var view = game.Range.View;
            var car = patrol.transform;
            // Stand clear of the driver's side and look across the front bumper.
            // Walk around the brick divider on the driver's left. The nearer point is behind the divider.
            var shoulder = car.position - car.right * 2.4f;
            foreach (var keys in Walk(shoulder)) yield return keys;
            foreach (var keys in Walk(shoulder + car.forward * 5.5f)) yield return keys;
            Step("contact sight");
            var chest = officer.Rig.Bone("Bip01 Spine2");
            var angles = Quaternion.LookRotation(chest.position - view.transform.position).eulerAngles;
            var eye = view.transform.eulerAngles;
            Pilot.AddLookOffset(new Vector2(Mathf.DeltaAngle(eye.y, angles.y), Mathf.DeltaAngle(angles.x, eye.x)));
            yield return default;
            yield return default;

            bool InView()
            {
                var p = view.WorldToViewportPoint(chest.position);
                return p.z > view.nearClipPlane && p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1 &&
                    officer.Rig.Skins[0].isVisible && !Physics.Linecast(view.transform.position, chest.position,
                        1 | CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle), QueryTriggerInteraction.Ignore);
            }

            var from = view.transform.position;
            var screen = view.WorldToViewportPoint(chest.position);
            bool blocked = Physics.Linecast(from, chest.position, out var obstruction,
                1 | CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle), QueryTriggerInteraction.Ignore);
            string obstacle = blocked ? $"{obstruction.collider.name}/{obstruction.collider.gameObject.layer}" : "none";
            Debug.Log(FormattableString.Invariant(
                $"KV-VEHICLE SIGHT observer={from:F3} target={chest.position:F3} viewport={screen:F3} skin={officer.Rig.Skins[0].isVisible} blocker={obstacle}"));
            var start = body.position;
            var at = car.InverseTransformPoint(officer.transform.position);
            Require(Pilot.CanUseWeapon && !Pilot.IsDriving && patrol.EngineFailed && patrol.Speed < .2f &&
                !body.isKinematic && patrol.GetComponent<VehiclePersonContacts>().isActiveAndEnabled &&
                officer.isActiveAndEnabled && officer.Kind == "swat" && officer.IsAlive && InView() &&
                officer.Body.DynamicCount == 0 && officer.Body.HitCount == 0 && !officer.Body.ExternalMotion &&
                at.z > 2.8f && at.z < 4.8f && at.x > -.2f && at.x < 1.7f &&
                car.InverseTransformPoint(Pilot.PlayerPosition).x < -1.5f, $"unsafe contact setup officer={at:F2} eye={car.InverseTransformPoint(Pilot.PlayerPosition):F2} visible={InView()} hp={officer.Hp:F1} hits={officer.Body.HitCount}");

            var witness = patrol.gameObject.AddComponent<VehicleContactWitness>();
            witness.Officer = officer;
            double hp = officer.Hp;
            double begin = Time.fixedTimeAsDouble;
            var upright = chest.position;
            officer.Wounded += witness.OnWound;
            using var sub = GameEvents.Subscribe<ActorKnockedDown>(e =>
            {
                if (ReferenceEquals(e.Actor, officer)) witness.Falls++;
            });
            try
            {
                // One initial condition on the stalled car. PhysX owns every intervening step.
                var push = officer.transform.position - start - car.forward * 2.05f;
                body.linearVelocity = Vector3.ProjectOnPlane(push, Vector3.up).normalized * 7.5f;
                bool visible = false;
                while (Time.fixedTimeAsDouble - begin < .65)
                {
                    yield return default;
                    visible |= officer.Body.Down && InView() && Vector3.Distance(chest.position, upright) > .12f;
                }
                float travel = Vector3.Distance(start, body.position);
                Require(witness.ContactAt >= begin + .04 && travel > .5f && witness.OfficerContacts.Contains(witness.WoundAt) &&
                    witness.Wounds == 1 && witness.Loss > 0 && Math.Abs(hp - officer.Hp - witness.Loss) < .001 &&
                    witness.Falls == 1 && officer.isActiveAndEnabled && officer.IsAlive && officer.Body.Down &&
                    officer.Body.DynamicCount == 14 && officer.Body.HitCount == 0 && hits == 22 && visible,
                    $"contact={witness.ContactAt:F3} wound={witness.WoundAt:F3} ticks={witness.OfficerContacts.Count} wounds={witness.Wounds} hp={officer.Hp:F2} falls={witness.Falls} visible={visible} travel={travel:F2}");
                Debug.Log(FormattableString.Invariant(
                    $"KV-VEHICLE CONTACT PASS sha={game.Revision} car=patrol officer=4 travel={travel:F3} contactSeconds={witness.ContactAt-begin:F3} woundSeconds={witness.WoundAt-begin:F3} ticks={witness.OfficerContacts.Count} hpBefore={hp:F2} loss={witness.Loss:F2} hpAfter={officer.Hp:F2} wounds=1 falls=1 dynamic=14 visible=true hits={hits}"));
            }
            finally
            {
                officer.Wounded -= witness.OnWound;
                Destroy(witness);
            }
        }
    }
}
