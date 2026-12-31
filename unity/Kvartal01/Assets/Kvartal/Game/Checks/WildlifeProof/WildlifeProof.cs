using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Contracts;
using Kvartal.DemoPistol;
using Kvartal.DemoRange;
using Kvartal.Game.FirstAid;
using Kvartal.Game.Injuries;
using Kvartal.Game.PredatorArt;
using Kvartal.Game.PredatorDamage;
using Kvartal.Game.Predators;
using Kvartal.Game.WoundVisuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static Kvartal.Game.Checks.WildlifeEvidence;

namespace Kvartal.Game.Checks
{
    // Observe after encounter, first aid and stain updates. Commands apply on the next frame.
    [DefaultExecutionOrder(12000)]
    public sealed partial class WildlifeProof : MonoBehaviour
    {
        enum InputStep { Rest, Bow, Crossbow, Load, Trigger, Treat }

        KvartalGame game;
        CourtyardRange range;
        PredatorEncounter animals;
        WoundStains stains;
        PlayerFirstAid aid;
        WoundTarget wolfWound;
        Keyboard keys;
        Mouse mouse;
        BoxCollider cover;
        IEnumerator<InputStep> route;
        int clock, deadline, pulses, clots, contacts, impacts, wounds, wolfPulses;
        double end;
        bool playing, finished;
        string stage = "startup", hitSource;
        PredatorImpact impact;
        D1Session Session => range.Session;
        WoundTarget Player => game.Wounds.Player;
        PredatorHealth Dog => animals.Dog;
        PredatorHealth Wolf => animals.Wolf;

        public static void Install(KvartalGame root, PredatorEncounter encounter, WoundStains effects,
            PlayerFirstAid treatment)
        {
            if (Application.isEditor) return;
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Flag) < 0) return;
            try
            {
                Require(Exclusive(args) && Application.platform == RuntimePlatform.WindowsPlayer &&
                    root.gameObject.scene.name == "CourtyardNiva" && !root.GetComponent<WildlifeProof>(),
                    "run one wildlife check in the foreground Win64 game");
#if ENABLE_INPUT_SYSTEM
                var run = root.gameObject.AddComponent<WildlifeProof>();
                run.clock = Time.captureFramerate;
                run.ConfigurePhotos(args);
                run.Begin(root, encounter, effects, treatment);
#else
                throw new InvalidOperationException("Unity Input System required");
#endif
            }
            catch (Exception error)
            {
                Debug.LogError($"KV-WILDLIFE FAIL stage=install {error}");
                Application.Quit(2);
            }
        }

        void Begin(KvartalGame root, PredatorEncounter encounter, WoundStains effects, PlayerFirstAid treatment)
        {
            game = root;
            range = root.Range;
            animals = encounter;
            stains = effects;
            aid = treatment;
            Require(range.Ready && animals && stains && aid && game.Wounds != null, "missing production binding");
            keys = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.onAfterUpdate += SelectDevices;
            game.Wounds.Changed += Change;
            Session.HitLanded += Contact;
            if (death) Dog.Hit += Damage;
            else Wolf.Hit += Damage;
            Time.captureFramerate = 60;
            deadline = Time.frameCount + 600;
            end = Time.realtimeSinceStartupAsDouble + 120;
            route = death ? ShepherdFall() : approach ? ShepherdRun() : Run();
            Debug.Log($"KV-WILDLIFE START sha={game.Revision}");
        }

        void SelectDevices()
        {
            keys.MakeCurrent();
            mouse.MakeCurrent();
        }

        void Change(WoundTarget target, WoundChange change)
        {
            if (target == Player)
            {
                if (change == WoundChange.Bleed) ++pulses;
                if (change == WoundChange.Clot) ++clots;
            }
            else if (change is WoundChange.Hit or WoundChange.Bleed && target.Root == Wolf.transform)
            {
                wolfWound = target;
                if (change == WoundChange.Hit) ++wounds;
                if (change == WoundChange.Bleed) ++wolfPulses;
            }
        }

        void Contact(BulletHitInfo hit)
        {
            if (hit.Source != "arrow" && hit.Source != "bolt") return;
            ++contacts;
            hitSource = hit.IsTarget && ReferenceEquals(hit.Collider?.Target, death ? Dog : Wolf) ? hit.Source : "miss";
        }

        void Damage(PredatorImpact hit)
        {
            ++impacts;
            impact = hit;
        }

        void LateUpdate()
        {
            if (finished || route == null) return;
            try
            {
                Require(Time.frameCount <= deadline && Time.realtimeSinceStartupAsDouble < end, "timeout");
                if (playing)
                    Require(Application.isFocused && range.Pilot.CanUseWeapon && range.Ready &&
                        !range.RestartPending && !range.Health.IsDowned && !range.Health.Invulnerable &&
                        animals.isActiveAndEnabled && aid.isActiveAndEnabled && stains.isActiveAndEnabled &&
                        !stains.HideFeedback && stains.Intensity > 0, "lost gameplay, focus or stain feedback");
                if (!route.MoveNext())
                {
                    if (photoDir != null)
                        Require(!photoPending && photos == PhotoCount, "incomplete photo sequence");
                    if (requireArt && !approach)
                    {
                        Debug.Log($"KV-PHOTO ARCHERY audioMask={archeryAudio}");
                        Require(archeryAudio == 15, "missing bow or crossbow draw or release event");
                    }
                    finished = true;
                    Debug.Log($"KV-WILDLIFE PASS sha={game.Revision}");
                    Application.Quit(0);
                    return;
                }
                var command = route.Current;
                KeyboardState keyboard = command switch
                {
                    InputStep.Treat => new KeyboardState(Key.J),
                    InputStep.Bow => new KeyboardState(Key.Digit4),
                    InputStep.Crossbow => new KeyboardState(Key.Digit5),
                    InputStep.Load => new KeyboardState(Key.R),
                    _ => default
                };
                MouseState pointer = default;
                if (command == InputStep.Trigger) pointer = pointer.WithButton(MouseButton.Left);
                InputSystem.QueueStateEvent(keys, keyboard);
                InputSystem.QueueStateEvent(mouse, pointer);
                if (approach) ApproachPhoto();
                else
                {
                    CheckArcheryClips();
                    if (photoDir != null) ObservePhoto();
                }
            }
            catch (Exception error)
            {
                finished = true;
                Debug.LogError($"KV-WILDLIFE FAIL after={stage} frame={Time.frameCount} {error}");
                Application.Quit(2);
            }
        }

        void Record(string observed)
        {
            stage = observed;
            if (photoDir != null) stageFrame = Time.frameCount;
            deadline = Time.frameCount + 360;
            Debug.Log(FormattableString.Invariant(
                $"KV-WILDLIFE STEP {observed} frame={Time.frameCount} dog={animals.DogPhase} hp={range.Health.Hp:F2} hits={Player.HitCount} bleed={pulses} clot={clots} stain={stains.PlayerStain:F3} wolf={animals.WolfPhase} wolfHp={Wolf.Hp:F2} wolfBleed={wolfPulses} slot={Session.Selected} mag={Session.Magazine} shots={Session.Shots} contacts={contacts} source={hitSource ?? "none"} impacts={impacts} wounds={wounds} patches={stains.PatchCount}"));
        }

        // Match mission placement. Never move an animal or set health, phase, ammo or wound state.
        void Place(Vector3 feet)
        {
            var walker = range.Pilot.WalkingController;
            walker.enabled = false;
            walker.transform.position = feet + Vector3.up * .035f;
            walker.enabled = true;
            Physics.SyncTransforms();
        }

        bool Aim(Vector3 point)
        {
            var view = range.View.transform;
            var desired = Quaternion.LookRotation(point - view.position).eulerAngles;
            var actual = view.eulerAngles;
            var correction = new Vector2(Mathf.DeltaAngle(actual.y, desired.y), Mathf.DeltaAngle(desired.x, actual.x));
            range.Pilot.AddLookOffset(correction);
            return correction.magnitude < 1f;
        }

        IEnumerator<InputStep> Run()
        {
            while (!range.Pilot.CanUseWeapon || !Application.isFocused || !Dog.Active || !Wolf.Active ||
                !Dog.isActiveAndEnabled || !Wolf.isActiveAndEnabled || stains.HideFeedback)
                yield return InputStep.Rest;
            playing = true;
            Require(stains.Intensity > 0 && stains.PlayerStain == 0 && range.Health.Hp == 100 &&
                Player.HitCount == 0 && Wolf.Hp == 90 && Dog.Hp == 65 && Session.Shots == 0,
                "expected fresh game with stains enabled");
            if (requireArt) CheckCoat();
            Record("Ready");
            var spawn = range.Feet.position;
            Place(Dog.transform.position + Dog.transform.forward * 1.02f);
            while (animals.DogPhase != PredatorPhase.Warn)
            {
                Aim(Dog.Torso.position);
                yield return InputStep.Rest;
            }
            Record("DogWarning");
            while (animals.DogPhase == PredatorPhase.Warn) yield return InputStep.Rest;
            Require(animals.DogPhase == PredatorPhase.Lunge && range.Health.Hp == 100, "missing first lunge");

            // A low, thin obstacle cuts the torso-to-jaw segment below the dog's sight line.
            // The real brain must stay in Lunge through its contact window, then recover.
            Vector3 offset = range.Feet.position - Dog.transform.position;
            offset.y = 0;
            Require(offset.magnitude <= .96f, "outside bite range");
            cover = new GameObject("Wildlife proof low cover").AddComponent<BoxCollider>();
            cover.size = new Vector3(.65f, .64f, .04f);
            cover.transform.SetPositionAndRotation(Dog.transform.position + offset * .5f + Vector3.up * .34f,
                Quaternion.LookRotation(offset));
            Physics.SyncTransforms();
            var jaw = Dog.GetComponentInChildren<PredatorVisual>().Jaw;
            var walker = range.Pilot.WalkingController;
            int blocked = 0;
            while (animals.DogPhase == PredatorPhase.Lunge)
            {
                Vector3 axis = range.Feet.position;
                axis.y = jaw.position.y;
                Require(Vector3.Distance(axis, jaw.position) <= walker.radius + .17f &&
                    Physics.Linecast(Dog.Torso.position, jaw.position, out var wall, 1, QueryTriggerInteraction.Ignore) &&
                    wall.collider == cover && range.Health.Hp == 100 && Player.HitCount == 0,
                    "jaw out of reach, cover absent or bite leaked");
                ++blocked;
                yield return InputStep.Rest;
            }
            Require(blocked >= 7 && animals.DogPhase == PredatorPhase.Recover &&
                range.Health.Hp == 100 && Player.HitCount == 0, "no covered contact window");
            Record("Blocked");
            cover.enabled = false;
            Destroy(cover.gameObject);
            Physics.SyncTransforms();
            while (animals.DogPhase != PredatorPhase.Warn) yield return InputStep.Rest;
            Require(range.Health.Hp == 100, "damage before second warning");
            Record("RetryWarning");
            while (animals.DogPhase == PredatorPhase.Warn) yield return InputStep.Rest;
            while (animals.DogPhase == PredatorPhase.Lunge && Player.HitCount == 0) yield return InputStep.Rest;
            double bitten = range.Health.Hp;
            float firstStain = stains.PlayerStain;
            Require(animals.DogPhase == PredatorPhase.Lunge && bitten == 84 && Player.LastLoss == 16 &&
                Player.HitCount == 1 && Player.IsBleeding && firstStain > 0 &&
                Vector3.Dot(UnityAxes.ToUnity(range.Health.HitDirection),
                    (Dog.Torso.position - UnityAxes.ToUnity(range.Health.Position)).normalized) > .999f,
                "missing live dog bite or wrong damage origin");
            Record("Bite");
            Place(spawn);
            while (pulses == 0) yield return InputStep.Rest;
            double bleedingHp = range.Health.Hp;
            Bleed(bitten, bleedingHp, Player.HitCount, pulses, firstStain, stains.PlayerStain);
            Record("Bleed");
            double remaining = Player.SecondsLeft;
            yield return InputStep.Treat;
            double held = 0;
            while (Player.IsBleeding && held < 2.2)
            {
                yield return InputStep.Treat;
                held += Time.deltaTime;
            }
            double treated = range.Health.Hp;
            Treatment(held, remaining, clots, pulses, bleedingHp, treated, Player.IsBleeding);
            Record("FirstAid");
            yield return InputStep.Rest;

            // Fire from behind the wolf's sight cone so the first shot reaches its torso.
            var wolf = Wolf.transform;
            float side = range.Yard.InverseTransformPoint(wolf.position).x > 0 ? -1 : 1;
            Place(wolf.position + wolf.right * (side * 2.1f) - wolf.forward * .85f);
            yield return InputStep.Bow;
            Require(Session.Selected == WeaponSlot.Bow && Session.Magazine == 12, "slot 4");
            while (!Aim(Wolf.Torso.position)) yield return InputStep.Rest;
            while (Session.Draw01 < 1)
            {
                Require(Session.Shots == 0 && Session.Magazine == 12, "premature bow shot");
                Aim(Wolf.Torso.position);
                yield return InputStep.Trigger;
            }
            Require(Session.Shots == 0 && Session.Magazine == 12 && Wolf.Hp == 90, "full draw");
            Record("Draw");
            yield return InputStep.Rest;
            Require(Session.Shots == 1 && Session.Magazine == 11 && Session.ActiveShafts == 1,
                "bow release did not launch one shaft");
            if (requireArt) CheckFlight();
            while (contacts == 0) yield return InputStep.Rest;
            CheckHit(1, 90);
            Require(wolfWound.IsBleeding && impact.Damage.Zone == "torso", "wolf torso wound");
            Record("Arrow");
            yield return InputStep.Crossbow;
            Require(Session.Selected == WeaponSlot.Crossbow && Session.Magazine == 0 && Session.Reserve == 8,
                "slot 5");
            yield return InputStep.Load;
            Require(Session.IsReloading && Session.Reload01 > 0, "crossbow load did not start");
            yield return InputStep.Rest;
            float initial = VisibleStains(1);
            while (Session.IsReloading) yield return InputStep.Rest;
            float grown = VisibleStains(1);
            Require(Session.Magazine == 1 && Session.Reserve == 7 && Session.Shots == 1 &&
                wolfPulses == 1 && Wolf.Hp == 38.75 && grown > initial, "load or wolf stain growth");
            Record("Loaded");

            Place(wolf.position + wolf.forward * 1.95f);
            do { yield return InputStep.Rest; }
            while (!Aim(Wolf.Torso.position) || animals.WolfPhase != PredatorPhase.Warn);
            Record("WolfWarning");
            double before = Wolf.Hp;
            int shafts = Session.ActiveShafts;
            yield return InputStep.Trigger;
            Require(Session.Shots == 2 && Session.Magazine == 0 && Session.Reserve == 7 &&
                Session.ActiveShafts == shafts + 1, "crossbow did not launch one bolt");
            while (contacts == 1) yield return InputStep.Rest;
            CheckHit(2, before);
            Record("Bolt");
            for (int i = 0; i < 30; ++i) yield return InputStep.Rest;
            CheckHit(2, before);
            Require(VisibleStains(2) > grown && !wolfWound.IsBleeding && !Player.IsBleeding &&
                pulses == 3 && clots == 1 && Player.HitCount == 1 && range.Health.Hp == treated &&
                stains.PlayerStain > firstStain, "stale, duplicate or missing feedback after treatment and kill");
            Record("Stable");
        }

        void CheckHit(int count, double before)
        {
            Require(impact.Damage.Source == hitSource && wolfWound != null && wolfWound.HitCount == count &&
                stains.MissedHits == 0 && stains.PatchCount >= count, "wrong victim, source or missing wound");
            Impact(count, hitSource, impact.Damage.Amount, before, Wolf.Hp, Session.Shots, contacts,
                impacts, wounds, Wolf.IsDead);
        }

        float VisibleStains(int expected)
        {
            int count = 0;
            float strongest = 0;
            var block = new MaterialPropertyBlock();
            foreach (var mark in Wolf.GetComponentsInChildren<Renderer>())
            {
                if (mark.name != "Wound stain" || !mark.enabled || !mark.isVisible || mark.forceRenderingOff ||
                    !mark.sharedMaterial || !mark.sharedMaterial.shader.isSupported) continue;
                mark.GetPropertyBlock(block);
                Vector4 dye = block.GetVector("_Stain");
                if (!(dye.x > 0 && dye.y > 0)) continue;
                strongest = Mathf.Max(strongest, dye.x);
                ++count;
            }
            Require(count == expected, $"visible wolf stains {count}, expected {expected}");
            return strongest;
        }

        int PhotoCount => approach ? 3 : 8;
        int photos, stageFrame, expectedWidth, expectedHeight;
        bool photoPending, requireArt;
        string photoDir;

        void ConfigurePhotos(string[] args)
        {
            const string flag = "-kvWildlifePhotos";
            const string chaseFlag = "-kvShepherdApproach", deathFlag = "-kvShepherdDeath";
            death = Array.IndexOf(args, deathFlag) >= 0;
            bool chase = Array.IndexOf(args, chaseFlag) >= 0;
            Require(!death || !chase, "use one Shepherd route");
            string dogFlag = death ? deathFlag : chaseFlag;
            approach = death || chase;
            if (approach)
                Require(Array.IndexOf(args, dogFlag) == Array.LastIndexOf(args, dogFlag) &&
                    Array.IndexOf(args, flag) >= 0 && Array.IndexOf(args, "-kvWildlifeRequireArt") >= 0,
                    "the Shepherd check needs an isolated local art photo run");
            int index = Array.IndexOf(args, flag);
            if (index < 0) return;
            string profile = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            Require(index == Array.LastIndexOf(args, flag) && !Array.Exists(args, a =>
                a == "-kvTavda" || a == "-kvTavdaReplay" || a == "-kvVehicleProof") &&
                !string.IsNullOrEmpty(profile) && Path.IsPathFullyQualified(profile) &&
                Directory.Exists(profile) && Guid.TryParseExact(Path.GetFileName(profile), "N", out _) &&
                (File.GetAttributes(profile) & FileAttributes.ReparsePoint) == 0 &&
                !File.Exists(Path.Combine(profile, "courtyard.mission")) &&
                !File.Exists(Path.Combine(profile, "courtyard.mission.bak")),
                "photos require one wildlife run with a fresh GUID settings directory");
            expectedWidth = Dimension("-screen-width", Screen.width);
            expectedHeight = Dimension("-screen-height", Screen.height);
            requireArt = Array.IndexOf(args, "-kvWildlifeRequireArt") >= 0;
            photoDir = Path.Combine(profile, "wildlife-photos");
            Require(!Directory.Exists(photoDir), "photo directory already exists");
            Directory.CreateDirectory(photoDir);
            Debug.Log($"KV-PHOTO START expected={expectedWidth}x{expectedHeight} actual={Screen.width}x{Screen.height} strict={requireArt} count={PhotoCount}");

            int Dimension(string key, int fallback)
            {
                int i = Array.IndexOf(args, key);
                if (i < 0) return fallback;
                if (i + 1 < args.Length && int.TryParse(args[i + 1], out int n) && n > 0) return n;
                throw new InvalidOperationException("invalid " + key);
            }
        }

        // Observe only after both input events are queued. No new route steps or input waits.
        int archeryAudio;
        AudioSource[] sources;

        void CheckArcheryClips()
        {
            if (!requireArt || archeryAudio == 15) return;
            sources ??= UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            foreach (var source in sources)
            {
                if (!source || !source.clip) continue;
                switch (source.clip.name)
                {
                    case "STP_WoodenBow_StringPull": archeryAudio |= 1; break;
                    case "STP_WoodenBow_Shoot1": archeryAudio |= 2; break;
                    case "Crossbow_StringPull 01": archeryAudio |= 4; break;
                    case "Crossbow_LaunchArrow 01": archeryAudio |= 8; break;
                }
            }
        }

        void ObservePhoto()
        {
            Require(!photoPending, "missed end-of-frame capture");
            int age = Time.frameCount - stageFrame;
            string name = photos switch
            {
                0 when stage == "DogWarning" && age >= 15 && animals.DogPhase == PredatorPhase.Warn => "01-dog-warning",
                1 when stage == "FirstAid" && Session.Selected == WeaponSlot.Bow &&
                    Session.Draw01 >= .15f && Session.Draw01 < .5f => "02-wolf",
                2 when stage == "Draw" && Session.Draw01 == 1 => "03-bow-full",
                3 when stage == "Arrow" && Session.IsReloading && Session.Reload01 >= .55f => "04-crossbow-reload",
                4 when stage == "Loaded" && Session.Magazine == 1 => "05-crossbow-loaded",
                5 when stage == "WolfWarning" && animals.WolfPhase == PredatorPhase.Warn &&
                    Session.Magazine == 1 => "06-wolf-warning",
                6 when stage == "WolfWarning" && Session.Shots == 2 && Session.Magazine == 0 => "07-bolt-release",
                7 when stage == "Bolt" && age >= 26 && Wolf.IsDead => "08-aftermath",
                _ => null
            };
            if (name == null) return;
            photoPending = true;
            StartCoroutine(CapturePhoto(name, Time.frameCount));
        }

        System.Collections.IEnumerator CapturePhoto(string name, int frame)
        {
            yield return new WaitForEndOfFrame();
            Texture2D image = null;
            try
            {
                Require(!finished && frame == Time.frameCount && Screen.width > 0 && Screen.height > 0 &&
                    (long)Screen.width * Screen.height <= 4096 * 2160, "invalid photo frame or dimensions");
                image = ScreenCapture.CaptureScreenshotAsTexture();
                Require(image && image.width == Screen.width && image.height == Screen.height,
                    "framebuffer and screen differ");
                var png = image.EncodeToPNG();
                Require(png != null && png.Length > 32 && png.Length <= 40 * 1024 * 1024, "invalid PNG size");
                string path = Path.Combine(photoDir, name + ".png");
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    output.Write(png, 0, png.Length);
                Debug.Log(FormattableString.Invariant(
                    $"KV-PHOTO PNG name={name} frame={frame} expected={expectedWidth}x{expectedHeight} actual={image.width}x{image.height} match={expectedWidth == image.width && expectedHeight == image.height} bytes={png.Length} slot={Session.Selected} draw={Session.Draw01:F3} reload={Session.Reload01:F3} mag={Session.Magazine} shots={Session.Shots} dog={animals.DogPhase} wolf={animals.WolfPhase}"));
                if (!approach && requireArt && (photos == 1 || photos == 2)) CheckBow(photos == 2);
                if (!approach && photos >= 3) InspectArt(name);
                ++photos;
                photoPending = false;
            }
            catch (Exception error)
            {
                finished = true;
                Debug.LogError($"KV-WILDLIFE FAIL photo={name} frame={frame} {error}");
                Application.Quit(2);
            }
            finally { if (image) Destroy(image); }
        }

        // ArcheryView creates this camera child only after LocalCrossbowArt.Valid checks
        // the six paired arm/weapon clips and both models. Inspect the live bindings too.
        readonly Dictionary<Transform, Vector3> reloadBones = new();
        float armTravel, weaponTravel;

        void InspectArt(string name)
        {
            var mount = range.View.transform.Find("Local crossbow/Art pivot");
            bool local = mount && mount.gameObject.activeInHierarchy;
            int weapon = 0, arms = 0, bolts = 0, mapped = 0;
            bool shown = false;
            if (local)
            {
                foreach (var r in mount.GetComponentsInChildren<Renderer>(true))
                {
                    var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (!mesh || mesh.vertexCount == 0 || !r.gameObject.activeInHierarchy || r.forceRenderingOff) continue;
                    Material m = r.sharedMaterial;
                    if (m && m.shader && m.shader.isSupported && m.HasProperty("_BaseMap") &&
                        m.HasProperty("_BumpMap") && m.GetTexture("_BaseMap") && m.GetTexture("_BumpMap")) ++mapped;
                    if (r is SkinnedMeshRenderer rigSkin && r.enabled && r.name != "Crossbow_Arrow")
                    {
                        // Measure the authored pose, excluding camera, aiming and FOV motion.
                        foreach (var bone in rigSkin.bones)
                        {
                            if (!bone) continue;
                            Vector3 p = mount.InverseTransformPoint(bone.position);
                            if (photos == 3) reloadBones[bone] = p;
                            else if (reloadBones.TryGetValue(bone, out var start))
                            {
                                float moved = Vector3.Distance(start, p);
                                if (r.name == "Crossbow") weaponTravel = Mathf.Max(weaponTravel, moved);
                                else armTravel = Mathf.Max(armTravel, moved);
                            }
                        }
                    }
                    if (r.name == "Crossbow_Arrow") { ++bolts; shown = r.enabled; }
                    else if (r.enabled && r.name == "Crossbow") ++weapon;
                    else if (r.enabled && r.name.StartsWith("Arm_Standard", StringComparison.Ordinal)) ++arms;
                }
            }
            bool rig = local && weapon == 1 && arms == 2 && bolts == 1 && mapped == 4;
            bool boltState = Session.IsReloading || shown == (Session.Magazine == 1);
            Debug.Log($"KV-PHOTO RIG name={name} local={local} weapon={weapon} arms={arms} bolts={bolts} mapped={mapped} boltEnabled={shown} stateOK={boltState} full={rig}");
            if (photos == 3)
            {
                int recorded = 0;
                foreach (string key in LocalRecordings.Keys)
                {
                    bool valid = LocalRecordings.Valid(key, Resources.Load<AudioClip>(key));
                    if (valid) ++recorded;
                    Debug.Log($"KV-PHOTO AUDIO key={key} present={valid}");
                }
                Debug.Log($"KV-PHOTO ASSETS rig={rig} recorded={recorded}/{LocalRecordings.Keys.Count} full={rig && recorded == LocalRecordings.Keys.Count}");
                Require(!requireArt || recorded == LocalRecordings.Keys.Count, "incomplete recorded audio");
            }
            Require(!requireArt || (rig && boltState), "missing HQ arms, crossbow, bolt, maps or wrong bolt state");
            if (photos == PhotoCount - 1 && requireArt)
            {
                Debug.Log(FormattableString.Invariant(
                    $"KV-PHOTO MOTION arms={armTravel:F5} weapon={weaponTravel:F5}"));
                Require(armTravel > .001f && weaponTravel > .001f, "stalled crossbow or arm animation");
            }
        }

        void OnDestroy()
        {
            if (!finished && route != null)
            {
                Debug.LogError($"KV-WILDLIFE FAIL after={stage} unexpected teardown");
                Application.Quit(2);
            }
            if (game && game.Wounds != null) game.Wounds.Changed -= Change;
            if (range && Session) Session.HitLanded -= Contact;
            if (animals && Wolf) Wolf.Hit -= Damage;
            if (death && animals && Dog) Dog.Hit -= Damage;
            InputSystem.onAfterUpdate -= SelectDevices;
            if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (cover) Destroy(cover.gameObject);
            route?.Dispose();
            Time.captureFramerate = clock;
        }
    }
}
