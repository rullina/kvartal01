using System;
using System.Collections.Generic;
using Kvartal.Game.PredatorArt;
using Kvartal.Game.PredatorDamage;
using Kvartal.Game.Predators;
using UnityEngine;
using static Kvartal.Game.Checks.WildlifeEvidence;

namespace Kvartal.Game.Checks
{
    public sealed partial class WildlifeProof
    {
        bool approach, death;
        Transform nock;
        Vector3 earlyNock;

        // Move only the observer. The real dog must notice the player, approach, warn and bite.
        IEnumerator<InputStep> ShepherdRun()
        {
            while (!range.Pilot.CanUseWeapon || !Application.isFocused || !Dog.Active ||
                   !Dog.isActiveAndEnabled || stains.HideFeedback)
                yield return InputStep.Rest;
            playing = true;
            Require(photos == 0 && range.Health.Hp == 100 && Player.HitCount == 0 && Dog.Hp == 65,
                "fresh Shepherd encounter required");
            CheckCoat();
            Vector3 start = Dog.transform.position;
            var spot = ClearApproach(start);
            float lane = Vector3.Distance(start, spot);
            Place(spot);
            Record("Approach");
            while (animals.DogPhase != PredatorPhase.Chase)
            {
                Aim(Dog.Torso.position);
                yield return InputStep.Rest;
            }
            Record("Chase");
            while (animals.DogPhase == PredatorPhase.Chase)
            {
                Aim(Dog.Torso.position);
                yield return InputStep.Rest;
            }
            float distance = Vector3.Distance(start, Dog.transform.position);
            // The fallback spawn has 3.5 m to the flower bed. End pursuit at the 2.2 m warning radius.
            Require(animals.DogPhase == PredatorPhase.Warn && distance >= lane - 2.21f &&
                distance > 1.1f && Player.HitCount == 0,
                $"lost pursuit or premature contact at {distance:F2} m");
            Record("Warn");
            while (animals.DogPhase == PredatorPhase.Warn)
            {
                Aim(Dog.Torso.position);
                yield return InputStep.Rest;
            }
            Require(animals.DogPhase == PredatorPhase.Lunge && range.Health.Hp == 100, "expected a warning");
            Record("Lunge");
            while (animals.DogPhase == PredatorPhase.Lunge && Player.HitCount == 0)
            {
                Aim(Dog.Torso.position);
                yield return InputStep.Rest;
            }
            Require(range.Health.Hp == 84 && Player.LastLoss == 16 && Player.HitCount == 1 && Player.IsBleeding,
                "expected one unobstructed bite");
            float total = Vector3.Distance(start, Dog.transform.position);
            Require(total > 1.5f && total > distance + .6f, "insufficient travel through the attack");
            // Let the attack clip finish before the first bleed tick.
            for (int i = 0; i < 22; ++i) yield return InputStep.Rest;
            Require(Player.HitCount == 1 && range.Health.Hp == 84 && Dog.Hp == 65 && Session.Shots == 0 &&
                animals.DogPhase == PredatorPhase.Recover && photos == 3, "extra hit or incomplete approach");
            Debug.Log(FormattableString.Invariant(
                $"KV-SHEPHERD APPROACH sha={game.Revision} lane={lane:F3} chase={distance:F3} distance={total:F3} bites=1 loss=16 photos={photos}"));
        }

        // Start with an empty crossbow. Only player input can trigger damage and the authored death.
        IEnumerator<InputStep> ShepherdFall()
        {
            while (!range.Pilot.CanUseWeapon || !Application.isFocused || !Dog.Active ||
                   !Dog.isActiveAndEnabled || stains.HideFeedback)
                yield return InputStep.Rest;
            playing = true;
            CheckCoat();
            Require(photos == 0 && Dog.Hp == 65 && Session.Shots == 0, "fresh Shepherd required");
            yield return InputStep.Crossbow;
            yield return InputStep.Load;
            Require(Session.IsReloading, "load did not start");
            while (Session.IsReloading) yield return InputStep.Rest;
            Require(Session.Magazine == 1 && Session.Reserve == 7, "missing bolt");

            var skin = Dog.GetComponentInChildren<SkinnedMeshRenderer>();
            var actor = Dog.GetComponentInChildren<Animator>();
            var boxes = Dog.GetComponentsInChildren<PredatorHitbox>();
            Require(boxes.Length == 2, "expected head and torso hitboxes");
            var origin = Dog.transform.position;
            Place(origin - Dog.transform.right * 2.65f - Dog.transform.forward * .6f);
            // Skin visibility refers to the last rendered view. Wait for the new camera direction to render.
            int visible = 0;
            for (int frame = 0; frame < 60 && visible < 3; ++frame)
            {
                yield return InputStep.Rest;
                var screenPoint = range.View.WorldToViewportPoint(Dog.Torso.position);
                visible = Aim(Dog.Torso.position) && skin.isVisible && screenPoint.z > 0 &&
                    Mathf.Abs(screenPoint.x - .5f) < .04f && Mathf.Abs(screenPoint.y - .5f) < .04f
                    ? visible + 1 : 0;
            }
            Require(Dog.Hp == 65 && visible == 3,
                $"missing live target hp={Dog.Hp} skin={skin.isVisible} eye={range.View.transform.position:F2} dog={origin:F2}");
            Record("Side");
            yield return InputStep.Rest;
            yield return InputStep.Trigger;
            Require(Session.Shots == 1 && Session.Magazine == 0, "expected one bolt");
            while (contacts == 0) yield return InputStep.Rest;
            Require(contacts == 1 && hitSource == "bolt" && impacts == 1 && impact.Killed &&
                impact.Damage.Source == "bolt" && impact.Damage.Amount == 65 && Dog.Hp == 0 && Dog.IsDead,
                "expected one lethal Shepherd impact");

            var point = origin + Vector3.up * .32f;
            int state = Animator.StringToHash("Base Layer.Death");
            float elapsed = 0;
            AnimatorStateInfo info;
            do
            {
                Aim(point);
                yield return InputStep.Rest;
                elapsed += Time.deltaTime;
                info = actor.GetCurrentAnimatorStateInfo(0);
            } while (info.fullPathHash != state || info.normalizedTime < .33f);
            Require(!info.loop && info.normalizedTime < .7f && skin.isVisible, "missing visible fall");
            Record("Falling");
            do
            {
                Aim(point);
                yield return InputStep.Rest;
                elapsed += Time.deltaTime;
                info = actor.GetCurrentAnimatorStateInfo(0);
                Require(info.fullPathHash == state && !info.loop, "death state was interrupted");
            } while (info.normalizedTime < 1 || elapsed < 1.55f);
            Vector3[] rest = Vertices(skin);
            for (int frame = 0; frame < 18; frame++) yield return InputStep.Rest;
            Vector3[] held = Vertices(skin);
            float drift = 0;
            for (int i = 0; i < held.Length; i++)
                drift = Mathf.Max(drift, Vector3.Distance(held[i], rest[i]));
            var screen = range.View.WorldToViewportPoint(point);
            Require(skin.isVisible && screen.z > 0 && Mathf.Abs(screen.x - .5f) < .15f &&
                Mathf.Abs(screen.y - .5f) < .15f && drift < .005f && Dog.IsDead &&
                Vector3.Distance(origin, Dog.transform.position) < .01f &&
                actor.GetCurrentAnimatorStateInfo(0).fullPathHash == state &&
                animals.DogPhase == PredatorPhase.Idle && Player.HitCount == 0 && Session.Shots == 1 &&
                contacts == 1 && impacts == 1 && photos == 2, "unstable death or additional hit");
            foreach (var box in boxes) Require(!box.GetComponent<Collider>().enabled, "active corpse hitbox");
            Record("Resting");
            yield return InputStep.Rest;
            Require(photos == 3, "missing final pose");
            Debug.Log(FormattableString.Invariant(
                $"KV-SHEPHERD DEATH sha={game.Revision} source=bolt hits=1 loss=65 hp=0 boxes=0 elapsed={elapsed:F3} holdFrames=18 drift={drift:F5} photos=3"));
        }

        static Vector3[] Vertices(SkinnedMeshRenderer skin)
        {
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh);
                var points = mesh.vertices;
                Require(points.Length > 500, "empty death pose");
                for (int i = 0; i < points.Length; i++)
                    points[i] = skin.transform.TransformPoint(points[i]);
                return points;
            }
            finally { Destroy(mesh); }
        }

        // A valid spawn can shift around the courtyard wall. Reject lanes crossing the flower bed.
        Vector3 ClearApproach(Vector3 origin)
        {
            var motor = new PredatorMotor(Dog.transform, range.Feet, false);
            foreach (float length in new[] { 5.2f, 4.7f, 4.25f, 4f, 3.85f, 3.4f, 3.35f })
            foreach (float yaw in new[] { 0f, 18f, 27f, 36f, -18f, -27f, -36f, 50f, -50f })
            {
                Vector3 axis = Quaternion.AngleAxis(yaw, Vector3.up) * -range.Yard.forward;
                Vector3 end = origin + axis * length;
                var local = range.Yard.InverseTransformPoint(end);
                if (!PredatorTerritory.Contains(false, local.x, local.z, false) ||
                    !PredatorTerritory.InView(axis.x, axis.z, Dog.transform.forward.x, Dog.transform.forward.z,
                        15, .17f) || !motor.TryGround(end, out var feet)) continue;
                bool clear = true;
                for (float d = .1f; d < length; d += .1f)
                    if (!motor.TryGround(origin + axis * d, out _)) { clear = false; break; }
                if (!clear || !motor.Clear(origin + Vector3.up * .61f, feet + Vector3.up * 1.1f)) continue;
                Debug.Log($"KV-SHEPHERD LANE dog={origin:F2} player={feet:F2} distance={length:F2}");
                return feet;
            }
            throw new InvalidOperationException($"no clear approach from {origin:F2}");
        }

        void ApproachPhoto()
        {
            Require(!photoPending, "missed approach frame");
            int frames = Time.frameCount - stageFrame;
            string name = photos switch
            {
                0 when stage == "Side" => "12-shepherd-side",
                1 when stage == "Falling" => "13-shepherd-fall",
                2 when stage == "Resting" => "14-shepherd-rest",
                0 when stage == "Chase" && frames >= 9 => "09-shepherd-run",
                1 when stage == "Warn" && frames >= 21 => "10-shepherd-warning",
                2 when stage == "Lunge" && frames >= 10 => "11-shepherd-bite",
                _ => null
            };
            if (name == null) return;
            photoPending = true;
            StartCoroutine(CapturePhoto(name, Time.frameCount));
        }

        void CheckCoat()
        {
            var dog = Dog.GetComponentInChildren<PredatorVisual>();
            var wolf = Wolf.GetComponentInChildren<PredatorVisual>();
            Require(dog && dog.UsesShepherd && wolf && !wolf.UsesShepherd, "wrong dog or wolf art");
            var skin = dog.GetComponentInChildren<SkinnedMeshRenderer>();
            var animator = dog.GetComponentInChildren<Animator>();
            Require(skin && skin.enabled && skin.sharedMesh && skin.sharedMesh.vertexCount > 500 &&
                Mapped(skin) && skin.sharedMaterial.IsKeywordEnabled("_ALPHATEST_ON") &&
                animator && animator.isActiveAndEnabled && animator.avatar && animator.avatar.isValid &&
                !animator.applyRootMotion && animator.runtimeAnimatorController, "invalid Shepherd skin or motion");
            Debug.Log($"KV-PHOTO SHEPHERD mesh={skin.sharedMesh.name} cutout=true wolf=original");
        }

        static bool Mapped(Renderer r)
        {
            var m = r.sharedMaterial;
            return m && m.shader && m.shader.isSupported && m.HasProperty("_BaseMap") &&
                m.HasProperty("_BumpMap") && m.GetTexture("_BaseMap") && m.GetTexture("_BumpMap");
        }

        void CheckBow(bool full)
        {
            var mount = range.View.transform.Find("Archery/Survival bow");
            Require(mount && mount.gameObject.activeInHierarchy, "missing staged Survival bow");
            int mask = 0;
            Transform held = null;
            foreach (var r in mount.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "ArrowProxy")
                {
                    Require(!r.enabled, "duplicate proxy");
                    continue;
                }
                if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                int part = r.name switch
                {
                    "WoodenBow" => 1,
                    "LeftArm" => 2,
                    "RightArm" => 4,
                    "Held wooden arrow" => 8,
                    _ => 0
                };
                Require(part != 0 && (mask & part) == 0 && Mapped(r), "unexpected bow renderer " + r.name);
                mask |= part;
                if (part == 8) held = r.transform;
            }
            Require(mask == 15 && held && held.parent.name == "Arrow", "missing bow, hands or held arrow");
            if (!full)
            {
                nock = held;
                earlyNock = mount.InverseTransformPoint(held.position);
                return;
            }
            float travel = Vector3.Distance(earlyNock, mount.InverseTransformPoint(held.position));
            Require(nock == held && travel > .025f, $"insufficient draw travel {travel:F4}");
            Debug.Log(FormattableString.Invariant($"KV-PHOTO BOW arms=2 arrow=1 proxy=0 travel={travel:F4}"));
        }

        void CheckFlight()
        {
            var arrow = GameObject.Find("Bow arrow/WoodenArrow_LOD0");
            Require(arrow && arrow.TryGetComponent(out MeshRenderer skin) && skin.enabled && Mapped(skin) &&
                arrow.GetComponent<MeshFilter>().sharedMesh && nock && !nock.GetComponent<Renderer>().enabled,
                "one staged arrow must leave the bow");
            Debug.Log("KV-PHOTO RELEASE woodenArrow=1 held=0");
        }
    }
}
