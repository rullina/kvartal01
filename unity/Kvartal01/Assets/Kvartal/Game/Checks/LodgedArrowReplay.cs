using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;
using Kvartal.DemoPistol;
using Kvartal.DemoRange;
using Kvartal.DemoReactions;
using Kvartal.Game.WoundVisuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Kvartal.Game.Checks
{
    // -kvGameReplay play -kvLodgedArrow [-kvBolt] [-kvFloor | -kvWall | -kvArrowStagger | -kvPinTorso | -kvPinLimb | -kvPinSide | -kvPinFar | -kvPinRelease | -kvPinReset]
    public sealed partial class GameReplay
    {
        IEnumerator arrowRun;
        int arrowFrames, arrowFrameLimit = 600;

        IEnumerator CheckArrow()
        {
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException($"shaft frame={arrowFrames} {message}");
            }
            void Input(Key key = Key.None, bool draw = false)
            {
                InputSystem.QueueStateEvent(keyboard, key == Key.None ? default : new KeyboardState(key));
                InputSystem.QueueStateEvent(mouse, draw ? new MouseState().WithButton(MouseButton.Left) : default);
            }
            void Place(Vector3 feet)
            {
                var walker = pilot.WalkingController;
                walker.enabled = false;
                walker.transform.position = feet + Vector3.up * .035f;
                walker.enabled = true;
                Physics.SyncTransforms();
            }

            var args = Environment.GetCommandLineArgs();
#if KVARTAL_ONE_MAP
            args=caseArgs??args;
#endif
            bool Has(string flag) => Array.IndexOf(args, flag) >= 0;
            bool bolt = Has("-kvBolt"), floor = Has("-kvFloor"), wall = Has("-kvWall");
            bool stagger = Has("-kvArrowStagger"), loaded = floor || wall;
            bool torso = Has("-kvPinTorso"), limb = Has("-kvPinLimb"),
                side = Has("-kvPinSide"), far = Has("-kvPinFar"),
                release = Has("-kvPinRelease"), reset = Has("-kvPinReset");
            bool deathClear = Has("-kvDeathClear"), deathWall = Has("-kvDeathWall");
            bool deathGap = Has("-kvDeathGap");
            bool deathProbe = deathClear || deathWall || deathGap;
            bool expectPin = torso || limb || release || reset || deathWall;
            bool pinCheck = expectPin || side || far;
            Check(!(wall && floor || stagger && (bolt || loaded) || pinCheck && (loaded || stagger)), "incompatible flags");
            float length = bolt ? .49f : .77f, tail = length - .035f;
            string mode = deathGap ? "death-gap" : deathClear ? "death-clear" : deathWall ? "death-wall" : torso ? "pin-torso" : limb ? "pin-limb" : side ? "pin-side" : far ? "pin-far" :
                release ? "pin-release" : reset ? "pin-reset" : wall ? "wall" : floor ? "floor" : stagger ? "stagger" : "clear";
            Debug.Log($"KV-ARROW START projectile={(bolt ? "bolt" : "arrow")} mode={mode}");
            while (!pilot.CanUseWeapon) yield return null;
#if KVARTAL_SCHOOL
            int index=Array.IndexOf(args,"-kvShots");
            Check(index>=0 && index+1<args.Length && index==Array.LastIndexOf(args,"-kvShots") &&
                args[index+1] is "arsa" or "open" && !Has("-kvCycleLane") && !deathProbe && pinCheck,
                "select a native engine and a pin scenario");
            string engine=args[index+1];
#if KVARTAL_ONE_MAP
            var campus=FindFirstObjectByType<KvartalGame>();
            var stand=campus.Lanes[engine=="arsa" ? 1 : 2];
            campus.AimLane(stand);
            Check(stand.VisitLane(),"school arrival");
#else
            var stand=FindFirstObjectByType<SchoolFixtures>();
#endif
            stand.SetPanel(expectPin);
            stand.SelectLane(engine=="arsa" ? 1 : 2);
            spawn=stand.Lane+new Vector3(-2,.05f,4);
            Debug.Log($"KV-LANE selected={engine} distance=2.6");
#else
            var range=FindFirstObjectByType<CourtyardRange>();
            const bool external=false, training=false;
#endif
            Input(bolt ? Key.Digit5 : Key.Digit4);
            yield return null;
            if (bolt)
            {
                Check(session.Magazine == 0 && session.Reserve == 8, "crossbow selection");
                Input(Key.R);
                yield return null;
                while (session.IsReloading) { Input(); yield return null; }
                Check(session.Magazine == 1 && session.Reserve == 7, "loading");
            }
            else
            {
                Check(session.Magazine == 12, "bow selection");
                while (session.Draw01 < (stagger ? .57f : 1f)) { Input(draw: true); yield return null; }
            }
#if KVARTAL_SCHOOL
            int intended=stand.AimPart(limb,torso || release || reset);
            Vector3 center()=>stand.Part(intended).position;
            var feet=stand.Lane;
            Place(feet+Vector3.forward*2.6f);
#else
            if (!training && range.Encounter) range.Encounter.AfterExit();
            var actor=squad[1];
            while(!actor.isActiveAndEnabled) yield return null;
            string zone=(stagger || limb) ? "D2 Bip01 L Calf" : (torso || release || reset) ? "D2 Bip01 Spine2" : "D2 Bip01 Head";
            var target=actor.transform.Find(zone).GetComponent<Collider>();
            Func<Vector3> center=()=>target.bounds.center;
            if (deathProbe && !external)
                actor.TakeDamage(new DamageInfo(actor.Hp - 90, source: "death-proof"));
            var feet = actor.transform.position;
            Place(feet + actor.transform.forward * 2.6f);
#endif
            for (int i = 0; i < 5; ++i)
            {
                Input(draw: !bolt);
                yield return null;
                var aim = Quaternion.LookRotation(center() - view.transform.position).eulerAngles;
                var current = view.transform.eulerAngles;
                pilot.AddLookOffset(new Vector2(Mathf.DeltaAngle(current.y, aim.y), Mathf.DeltaAngle(aim.x, current.x)));
            }
            GameObject pinWall = null;
            if (pinCheck)
            {
                Vector3 travel = (center() - view.transform.position).normalized;
                Vector3 forward = Vector3.ProjectOnPlane(travel, Vector3.up).normalized;
                var point = center() + travel * (far ? 1.15f : (limb || side) ? .23f : .18f);
                if (side) point += Vector3.Cross(Vector3.up, forward) * .53f;
#if KVARTAL_SCHOOL
                if(expectPin) pinWall=stand.Panel;
                else
#endif
                {
                    pinWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pinWall.name = "Replay pin wall";
                    pinWall.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
                    pinWall.transform.SetPositionAndRotation(new Vector3(point.x, feet.y + 1.25f, point.z) +
                        forward * .07f, Quaternion.LookRotation(forward));
                    pinWall.transform.localScale = new Vector3(side ? .35f : 2.10f, 2.50f, .14f);
                    pinWall.GetComponent<Renderer>().sharedMaterial =
#if KVARTAL_SCHOOL
                        stand.Panel.GetComponent<Renderer>().sharedMaterial;
#else
                        (training ? GameObject.Find("Stand pad") : GameObject.Find("Concrete barrier")).GetComponent<Renderer>().sharedMaterial;
#endif
                    pinWall.AddComponent<BulletSurface>().surface = SurfaceKinds.Concrete;
                }
                Physics.SyncTransforms();
            }
#if !KVARTAL_SCHOOL
            using var transition = deathProbe && !external ? new OfficerDeathTrace(actor, session, deathGap) : null;
#endif
            Debug.Log(FormattableString.Invariant($"KV-AIM frame={Time.frameCount} origin={view.transform.position:F5} target={center():F5} base={feet:F5} step={Time.fixedDeltaTime:F5}"));
            Input(draw: bolt);
            yield return null;
            Input();
            Check(session.Shots == 1 && session.Magazine == (bolt ? 0 : 11), "release");
#if KVARTAL_SCHOOL
            var run = ObserveSchoolShot(stand, intended, bolt, mode, expectPin, pinWall, feet, Place);
            while (run.MoveNext()) yield return null;
        }
#else
            for (int i = 0; i < 20 && actor.Body.HitCount == 0; ++i) yield return null;
            Check(actor.Body.HitCount == 1 && (stagger ? actor.Body.Staggered && !actor.Body.Down :
                actor.Body.Down && actor.Body.DynamicCount == 14), "wrong reaction");
            var visual = GameObject.Find(bolt ? "Crossbow bolt/Crossbow_Arrow" : "Bow arrow/WoodenArrow_LOD0");
            Check(visual && visual.GetComponent<MeshRenderer>().enabled, "missing staged projectile");
            var arrow = visual.transform.parent;
            if (deathProbe)
            {
                Check(!actor.IsAlive && actor.Body.Down && actor.Body.DynamicCount == 14,
                    "fatal shot did not hand off to physics");
                Check(actor.Body.ActiveWallPins == (deathWall ? 1 : 0), "fatal wall anchoring mismatch");
                Check(transition.Before != null && transition.After != null, "unobserved fatal contact");
                Place(spawn);
                for (int i = 0; i < 155; i++)
                {
                    yield return null;
                    transition.Frame();
                    Check(!actor.IsAlive && !actor.Body.Rising && actor.Body.DynamicCount == 14,
                        "corpse returned to a living or kinematic pose");
                    if (i is 0 or 11 or 75 or 150)
                        ShaftPhoto(target.bounds.center, arrow.position - arrow.forward * length, i);
                }
                transition.VerifyAndReport(mode);
                if (pinWall) pinWall.SetActive(false);
                yield break;
            }
            if (pinCheck)
            {
                Check(actor.Body.ActiveWallPins == (expectPin ? 1 : 0),
                    $"wall pin count={actor.Body.ActiveWallPins} expected={expectPin} zone={zone} player={pilot.PlayerPosition} target={target.bounds.center}");
                Place(spawn);
                if (expectPin)
                {
                    // The normal rig joints connect to other segments. This joint alone connects to the world.
                    var joint = Array.Find(target.GetComponents<ConfigurableJoint>(), j =>
                        !j.connectedBody && j.xMotion == ConfigurableJointMotion.Locked);
                    Check(joint, "wrong pinned body segment");
                    var wallFace = pinWall.transform.position - pinWall.transform.forward * .07f;
                    var freePart = actor.transform.Find(limb ? "D2 Bip01 Spine2" : "D2 Bip01 R Calf");
                    Vector3 freeStart = freePart.position;
                    float maxJointError = 0, maxWallError = 0, freeMotion = 0;
                    int duration=Has("-kvLongHold") ? 900 : 172;
                    if (duration>172) arrowFrameLimit=1950;
                    for (int i = 0; i < duration; i++)
                    {
                        yield return null;
                        Check(joint && actor.Body.ActiveWallPins == 1 && actor.Body.Down && !actor.Body.Rising &&
                            session.ActiveShafts == 1, $"pin failed before release joint={(bool)joint} pins={actor.Body.ActiveWallPins} down={actor.Body.Down} shafts={session.ActiveShafts}");
                        var held = joint.transform.TransformPoint(joint.anchor);
                        maxJointError = Mathf.Max(maxJointError, Vector3.Distance(held, joint.connectedAnchor));
                        var tip = arrow.position - arrow.forward * .022f;
                        maxWallError = Mathf.Max(maxWallError, Mathf.Abs(Vector3.Dot(tip - wallFace, pinWall.transform.forward)));
                        freeMotion = Mathf.Max(freeMotion, Vector3.Distance(freeStart, freePart.position));
                        if (i == 25 || i == 165) ShaftPhoto(held, tip, i);
                    }
                    Check(maxJointError < .07f && maxWallError < .015f && freeMotion > .08f,
                        $"pin drift={maxJointError:F4}, wall={maxWallError:F4}, free={freeMotion:F3}");
                    Debug.Log($"KV-PIN HOLD mode={mode} zone={zone} drift={maxJointError:F4} wall={maxWallError:F4} free={freeMotion:F3}");
                    if (reset)
                    {
                        actor.ResetActor();
                        for (int i = 0; i < 4; i++) yield return null;
                        Check(!joint && actor.Body.ActiveWallPins == 0 && session.ActiveShafts == 0 &&
                            (bolt ? session.Reserve : session.Magazine) == (bolt ? 7 : 11), "reset leaked a pin or ammo");
                        pinWall.SetActive(false);
                        Debug.Log("KV-PIN RESET removed=1 recovered=0");
                        yield break;
                    }
                    if (release)
                    {
                        pinWall.SetActive(false);
                        for (int i = 0; i < 18; i++) yield return null;
                        Check(!joint && actor.Body.ActiveWallPins == 0 && session.ActiveShafts == 1,
                            "destroyed wall left a pin or erased the projectile");
                        Debug.Log("KV-PIN RELEASE removed=1 recoverable=1");
                    }
                    // The body can cover the exposed tail from one approach. Move around it
                    // using the regular pickup ray. If every approach is covered, wait for release.
                    IEnumerator ReachShaft()
                    {
                        foreach (float angle in new[] { 0f, -42f, 42f, -76f, 76f })
                        {
                            if (!arrow || session.ActiveShafts == 0) yield break;
                            Vector3 rear = Vector3.ProjectOnPlane(-arrow.forward, Vector3.up).normalized;
                            if (rear.sqrMagnitude < .01f) rear = Vector3.left;
                            Vector3 hand = arrow.position - arrow.forward * length +
                                Quaternion.AngleAxis(angle, Vector3.up) * rear * .72f;
                            hand.y = feet.y;
                            Place(hand);
                            for (int i = 0; i < 9 && session.ActiveShafts != 0; i++) yield return null;
                        }
                    }
                    var approachScan = ReachShaft();
                    while (approachScan.MoveNext()) yield return null;
                    if (arrow && joint)
                    {
                        Place(spawn);
                        int remaining = 760;
                        while (joint && --remaining > 0) yield return null;
                        Check(!joint && actor.Body.ActiveWallPins == 0 && session.ActiveShafts == 1,
                            "covered shaft did not release at its lifetime");
                        Debug.Log("KV-PIN TIMEOUT removed=1 recoverable=1");
                        for (int i = 0; i < 17; i++) yield return null;
                        approachScan = ReachShaft();
                        while (approachScan.MoveNext()) yield return null;
                    }
                    yield return null;
                    Check(!arrow && !joint && actor.Body.ActiveWallPins == 0 &&
                        (bolt ? session.Reserve : session.Magazine) == (bolt ? 8 : 12),
                        $"pickup did not release pin and restore ammo: active={session.ActiveShafts} pins={actor.Body.ActiveWallPins} bolts={session.Reserve} arrows={session.Magazine}");
                    Debug.Log("KV-PIN RECOVER pinned=0 shaft=0 ammo=" + (bolt ? 8 : 12));
                    pinWall.SetActive(false);
                    yield break;
                }
                pinWall.SetActive(false);
                Debug.Log("KV-PIN REJECT mode=" + mode);
            }
            var stain = Array.Find(actor.GetComponentsInChildren<SkinnedMeshRenderer>(), s => s.name == "Wound stain");
            if (!training) Check(stain, "missing skinned wound");
            var dummySkin = actor.Rig.Skins[0];
            if (!stain) Check(dummySkin, "missing fixture skin");
            var mesh = new Mesh();
            var vertices = new List<Vector3>();
            var face = stain ? new List<int> { 0, 1, 2 } : new List<int>(dummySkin.sharedMesh.triangles);
            var entry = arrow.position - arrow.forward * .035f;
            var rest = target.transform.InverseTransformDirection(-arrow.forward);
            Vector3 normal = wall ? Vector3.left : Vector3.up;
            Vector3 plane = feet;
            GameObject panel = null;
            Place(spawn);
            if (loaded)
            {
                // Reproducible compression fixture. Set one initial pose and velocity after the
                // actual hit. From release onwards PhysX alone drives all fourteen segments.
                var direction = (wall ? new Vector3(.82f, .57f, 0) : new Vector3(.82f, -.57f, 0)).normalized;
                var pose = Quaternion.LookRotation(direction, Vector3.forward) *
                    Quaternion.Inverse(Quaternion.LookRotation(-arrow.forward, actor.transform.up));
                var start = feet + new Vector3(.15f, wall ? 1.35f : .57f * tail + .21f, 0);
                if (wall)
                {
                    plane = start - normal * (.82f * tail + .19f);
                    panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    panel.name = "Replay pressure wall";
                    panel.transform.localScale = new Vector3(.16f, 3.6f, 3.6f);
                    panel.transform.position = plane - normal * .08f;
                    panel.GetComponent<Renderer>().sharedMaterial =
                        (training ? GameObject.Find("Stand pad") : GameObject.Find("Concrete barrier")).GetComponent<Renderer>().sharedMaterial;
                }
                foreach (var part in actor.GetComponentsInChildren<Rigidbody>())
                {
                    if (part.isKinematic) continue;
                    part.position = start + pose * (part.position - entry);
                    part.rotation = pose * part.rotation;
                    part.linearVelocity = -normal * (wall ? 1.8f : 1.1f);
                    part.angularVelocity = Vector3.zero;
                }
                Physics.SyncTransforms();
            }

            int impulses = 0, contactFrames = 0;
            float impulseSum = 0, maxError = 0, motion = 0, fall = 0, peak = 0;
            void Resist(Rigidbody segment, Vector3 impulse)
            {
                if (!segment.transform.IsChildOf(actor.transform)) return;
                impulses++;
                impulseSum += Vector3.Dot(impulse, normal);
                Debug.Log($"KV-ARROW RESIST frame={Time.frameCount} segment={segment.name} Ns={impulse:F4}");
            }
            session.ShaftResistance += Resist;
            int samples = stagger ? 25 : loaded ? 29 : 94;
            for (int i = 0; i < samples; ++i)
            {
                yield return null;
                Check(arrow && session.ActiveShafts == 1 && actor.Body.HitCount == 1, "lost or duplicate shaft");
                var at = arrow.position - arrow.forward * .035f;
                var sample = stain ? stain : dummySkin;
                sample.BakeMesh(mesh);
                mesh.GetVertices(vertices);
                for (int j = 0; j < vertices.Count; ++j) vertices[j] = sample.transform.TransformPoint(vertices[j]);
                var hit = StainProjection.Find(vertices, face, at);
                maxError = Mathf.Max(maxError, Mathf.Sqrt(hit.Distance2));
                fall = Mathf.Max(fall, entry.y - at.y);
                motion = Mathf.Max(motion, Vector3.Distance(entry, at));
                var end = at - arrow.forward * tail;
                var free = at + target.transform.TransformDirection(rest) * tail;
                float gap = Vector3.Dot(end - plane, normal);
                float predicted = Vector3.Dot(free - plane, normal);
                float pivot = Vector3.Angle(free - at, end - at);
                peak = Mathf.Max(peak, pivot);
                if (loaded)
                {
                    Debug.Log($"KV-ARROW SAMPLE i={i} rigid={predicted:F4} gap={gap:F4} angle={pivot:F2} drift={Mathf.Sqrt(hit.Distance2):F6}");
                    if (predicted < 0 && gap > 0 && pivot > 1) contactFrames++;
                    if (i == 2 || i == 9 || i == 14 || i == 20 || i == 27)
                        ShaftPhoto(at, end, i);
                    Check(gap >= (bolt ? .009f : .027f), $"surface penetration {gap:F4}");
                }
                else if (i == 3 || i == 20 || i == 60) ShaftPhoto(at, end, i);
                Check(maxError < .003f, $"wound drift {maxError:F5} at sample {i}");
            }
            session.ShaftResistance -= Resist;
            Destroy(mesh);
            Debug.Log($"KV-ARROW MOTION mode={mode} samples={samples} motion={motion:F3} drop={fall:F3} maxDrift={maxError:F6} compressed={contactFrames} pivot={peak:F2} reactionNs={impulseSum:F4}");
            Check(loaded ? contactFrames >= 3 && impulses > 0 && impulseSum > 0 :
                (stagger ? motion > .04f : fall > .5f) && impulses == 0, "unexpected compression response");

            if (panel) Destroy(panel);
            var approach = Vector3.ProjectOnPlane(-arrow.forward, Vector3.up).normalized;
            var pickup = arrow.position + approach * .95f;
            pickup.y = feet.y;
            Place(pickup);
            for (int i = 0; i < 36 && session.ActiveShafts != 0; ++i) yield return null;
            yield return null;
            int ammo = bolt ? session.Reserve : session.Magazine;
            Check(!arrow && session.ActiveShafts == 0 && ammo == (bolt ? 8 : 12) && session.Shots == 1 &&
                actor.Body.HitCount == 1, $"pickup ammo={ammo} active={session.ActiveShafts}");
            Debug.Log($"KV-ARROW RECOVER shots=1 hits=1 ammo={ammo} active=0");
        }

        sealed class OfficerDeathTrace : IDisposable
        {
            readonly SwatActor actor;
            readonly D1Session weapons;
            readonly IDisposable dying;
            readonly Rigidbody[] parts;
            readonly Transform[] skin;
            Vector3[] prior;
            Vector3 firstPelvis;
            Vector3 rootAtFirst;
            float maxBoneStep, pelvisTravel, rootTravel;
            public Vector3[] Before { get; private set; }
            public Vector3[] After { get; private set; }
            Vector3[] atHandoff;
            float maxContactPose;
            int frames;

            internal OfficerDeathTrace(SwatActor actor, D1Session weapons, bool latePose)
            {
                this.actor = actor;
                this.weapons = weapons;
                parts = actor.GetComponentsInChildren<Rigidbody>();
                skin = Array.ConvertAll(parts, b => actor.Rig.Bone(b.name.Substring(3)));
                dying = GameEvents.Subscribe<ActorDied>(e =>
                {
                    if (!ReferenceEquals(e.Actor, actor)) return;
                    if (latePose)
                    {
                        // A newer visual pose can arrive before the next sample is sent to physics.
                        // This test-only offset makes the timing differential repeatable.
                        actor.Rig.Bone("Bip01 Pelvis").position += Vector3.right * .18f + Vector3.up * .04f;
                    }
                    Before = BonePositions();
                    rootAtFirst = actor.transform.position;
                });
                weapons.HitLanded += Contact;
            }

            Vector3[] BonePositions() => Array.ConvertAll(skin, b => b.position);

            void Contact(BulletHitInfo info)
            {
                if (!info.Killed || Before == null || After != null) return;
                After = BonePositions();
                atHandoff = Array.ConvertAll(parts, p => p.position);
                firstPelvis = skin[0].position;
                maxContactPose = MaxDifference(Before, After);
                prior = After;
            }

            internal void Frame()
            {
                if (prior == null) return;
                var current = BonePositions();
                maxBoneStep = Mathf.Max(maxBoneStep, MaxDifference(prior,current));
                pelvisTravel = Mathf.Max(pelvisTravel, Vector3.Distance(firstPelvis, skin[0].position));
                rootTravel = Mathf.Max(rootTravel, Vector3.Distance(rootAtFirst, actor.transform.position));
                prior = current;
                frames++;
            }

            static float MaxDifference(Vector3[] a, Vector3[] b)
            {
                float d = 0;
                for (int i = 0; i < a.Length; ++i) d = Mathf.Max(d, Vector3.Distance(a[i],b[i]));
                return d;
            }

            internal void VerifyAndReport(string mode)
            {
                float handoffError = MaxDifference(Before, atHandoff);
                Debug.Log(FormattableString.Invariant(
                    $"KV-DEATH POSE mode={mode} parts={skin.Length} frames={frames} root={rootTravel:F4} beforeVsBones={maxContactPose:F4} beforeVsPhysics={handoffError:F4} maxBoneStep={maxBoneStep:F4} pelvisTravel={pelvisTravel:F4} pins={actor.Body.ActiveWallPins}"));
                if (maxContactPose > .002f || handoffError > .002f || rootTravel > .002f ||
                    maxBoneStep > .16f || pelvisTravel < .10f)
                    throw new InvalidOperationException("non-continuous or frozen officer death pose");
            }

            public void Dispose()
            {
                dying.Dispose();
                weapons.HitLanded -= Contact;
            }
        }

#endif
        void ShaftPhoto(Vector3 wound, Vector3 end, int index)
        {
#if KVARTAL_ONE_MAP
            if(caseName!=null && !screenshots) return;
#endif
            var observer = new GameObject("Shaft observer").AddComponent<Camera>();
            observer.enabled = false;
            var texture = RenderTexture.GetTemporary(1280, 800, 24);
            var image = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                var center = Vector3.Lerp(wound, end, .43f);
                observer.CopyFrom(view);
                observer.enabled = false;
                observer.targetTexture = texture;
                observer.nearClipPlane = .035f;
                observer.fieldOfView = 39;
                observer.aspect = 1.6f;
                observer.transform.position = center + new Vector3(-.12f, .32f, 1.18f);
                observer.transform.LookAt(center);
                observer.Render();
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
                image.Apply();
                string dir = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
#if KVARTAL_ONE_MAP
                dir=caseDir??dir;
#endif
                File.WriteAllBytes(Path.Combine(dir, $"contact-{index:D2}.png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                observer.targetTexture = null;
                RenderTexture.ReleaseTemporary(texture);
                Destroy(image);
                Destroy(observer.gameObject);
            }
        }
    }
}
