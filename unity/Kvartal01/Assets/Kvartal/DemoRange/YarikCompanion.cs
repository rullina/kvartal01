using System.Collections.Generic;
using System.Linq;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Story;
using Kvartal.Story.Yarik;
using Kvartal.Story.Yarik.UnityAdapters;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using Rect = UnityEngine.Rect;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    /// <summary>
    /// Yarik in the courtyard. G: he leads from the car into room 203 and back, waiting and calling when the player
    /// falls behind. T: he follows the player. H: he covers the player with the Makarov once the officer is alerted; off by default so the
    /// officer stays a reaction test. Lines are the owner's, subtitles only: no synthetic voice.
    /// </summary>
    public sealed partial class YarikCompanion : MonoBehaviour
    {
        /// <summary>Yard-local: beside the car, the gap in the west border, the school entrance, room 203.</summary>
        public static readonly Vector3[] Route =
        {
            new Vector3(-3.6f, 0f, -7.4f), new Vector3(-6.2f, 0f, -5.3f), new Vector3(-8.8f, 0f, -5f),
            new Vector3(-11f, 0f, -5f), new Vector3(-13.4f, 0f, -5f), new Vector3(-14.6f, 0f, -4.6f),
        };

        NivaPilot pilot;
        Transform feet, player;
        SwatActor officer;
        BulletSimulator simulation;
        YarikBird bird;
        UnityYarikBody body;
        SpeechService speech;
        YarikLeader leader;
        YarikFollow follow;
        readonly UnityYarikWorld world = new UnityYarikWorld();
        YarikGunLogic gun;
        SystemYarikRandom random;
        Transform yard;
        Vector3[] streetPath;
        public System.Func<bool> StandOpen;
        bool toSchool = true, following, covering;
        string line;
        float lineLeft;
        GUIStyle subtitle, hint;

        public YarikLeader Leader => leader;
        public YarikBird Bird => bird;
        public Vector3 StreetPosition => bird.transform.position;
        public bool Covering => covering;
        public bool Following => following;
        public int Shots { get; private set; }

        /// <summary>Whether he is running a route or waiting on it for the player.</summary>
        public bool Leading => leader.State == LeaderState.Run || leader.State == LeaderState.Wait;

        public static YarikCompanion Install(Transform yard, Material material, GameObject viewArt,
            Transform feet, NivaPilot pilot, SwatActor officer, BulletSimulator simulation, Vector3[] path = null)
        {
            var companion = new GameObject("Yarik (companion)").AddComponent<YarikCompanion>();
            companion.transform.SetParent(yard, false);
            companion.yard = yard;
            companion.pilot = pilot;
            companion.feet = companion.player = feet;
            companion.officer = officer;
            companion.simulation = simulation;
            companion.streetPath = path;
            companion.Build(material, viewArt);
            return companion;
        }

        void Build(Material material, GameObject viewArt)
        {
            bird = YarikBird.Create(transform, material);
            if (viewArt && viewArt.TryGetComponent(out D1View art) && art.pistol)
                bird.Arm(art.pistol, viewArt.transform);
            bird.transform.position = streetPath != null ? streetPath[0] : yard.TransformPoint(Route[0]);
            speech = new SpeechService(null);
            speech.Spoken += Show;
            body = new UnityYarikBody(bird.transform, speech, bird);
            random = new SystemYarikRandom(203);
            gun = new YarikGunLogic(random);
            NewLeader();
            FacePlayer();
            bird.transform.rotation = Quaternion.Euler(0f, YarikAxes.YawToUnityDegrees(body.TargetYaw), 0f);
            Debug.Log($"KV-YARIK INSTALL pistol={(bird.HasPistol ? 1 : 0)}");
            if (streetPath == null) StartCheck();
        }

        void NewLeader()
        {
            leader = new YarikLeader(body, new UnityPlayerRef(player), world, random);
            follow = new YarikFollow(body, new UnityPlayerRef(player), world);
            following = false;
        }

        /// <summary>T: walk behind the player, or stay here.</summary>
        public void ToggleFollow()
        {
            following = !following;
            if (following) leader.Halt();
            follow.Reset();
        }

        /// <summary>G: stop, go on, or lead back the other way.</summary>
        public void ToggleLead()
        {
            if (following) ToggleFollow();
            if (Leading)
            {
                leader.Halt();
                return;
            }
            Vector3 here = bird.transform.position;
            List<Vector3> points = streetPath != null ? new List<Vector3>(streetPath) : Route.Select(point => yard.TransformPoint(point)).ToList();
            Vector3 end = points[toSchool ? points.Count - 1 : 0];
            if (leader.State == LeaderState.Done || Vector3.ProjectOnPlane(here - end, Vector3.up).magnitude < 1f)
                toSchool = !toSchool;
            if (!toSchool) points.Reverse();
            // From wherever he stands, join the route at the furthest point he can walk to directly.
            Vec3 at = YarikAxes.ToStory(here);
            int first = points.FindLastIndex(point => YarikFollow.Clear(world, at, YarikAxes.ToStory(point)));
            if (first < 0)
                first = points.IndexOf(points.OrderBy(point => (point - here).sqrMagnitude).First());
            var path = new List<Vec3> { at };
            path.AddRange(points.Skip(first).Select(YarikAxes.ToStory));
            leader.SetPath(path);
            leader.Go();
            body.Say("", YarikLeader.Calls[1], 1.4f);
        }

        /// <summary>H: cover the player or hold fire.</summary>
        public void ToggleCover() => covering = !covering;

        void Show(string speaker, string text, float seconds)
        {
            line = speaker + ": " + text;
            lineLeft = Mathf.Max(seconds, 1.4f);
            Debug.Log($"KV-YARIK SAY {text}");
        }

        bool Driving => pilot && pilot.IsDriving;
        bool InDistrict => streetPath != null && ((pilot.PlayerPosition-bird.transform.position).sqrMagnitude > 50*50 ||
            (StandOpen?.Invoke() ?? false));

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            // He waits by the car while the player drives.
            if (Leading && !Driving && !InDistrict) leader.Tick(dt);
            else if (following && !Driving && !InDistrict) follow.Tick(dt);
            else
            {
                if (following) follow.Reset();
                body.ExtSpeed = 0f;
                body.Crouch = Mathf.MoveTowards(body.Crouch, 0f, dt * 5f);
            }
            Aim(dt);
        }

        void Update()
        {
            speech.Tick(Time.deltaTime);
            if (lineLeft > 0f) lineLeft -= Time.deltaTime;
            bird.ArmAim = gun.ArmAim;
            bird.ArmElevation = gun.ArmElevation;
            bird.ArmYaw = gun.ArmYaw;
            body.ApplyYawRotation(Time.deltaTime);
            if (InDistrict || !ReplayWindow.Focused || (pilot && CourtyardMenuActions.HideHud(pilot))) return;
#if ENABLE_INPUT_SYSTEM
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.gKey.wasPressedThisFrame && !Driving) ToggleLead();
            if (keys.tKey.wasPressedThisFrame && !Driving) ToggleFollow();
            if (keys.hKey.wasPressedThisFrame) ToggleCover();
#else
            if (Input.GetKeyDown(KeyCode.G) && !Driving) ToggleLead();
            if (Input.GetKeyDown(KeyCode.T) && !Driving) ToggleFollow();
            if (Input.GetKeyDown(KeyCode.H)) ToggleCover();
#endif
        }

        void FacePlayer()
        {
            Vector3 to = player.position - bird.transform.position;
            Vec3 d = YarikAxes.ToStory(to);
            body.TargetYaw = Mathf.Atan2(d.X, d.Z);
        }

        // yarik_gun.gd: target choice, line of sight and the shot. The trigger rules are in YarikGunLogic.
        void Aim(float dt)
        {
            Vector3 muzzle = bird.Muzzle, chest = default, to = default;
            bool target = covering && officer && officer.isActiveAndEnabled && officer.IsAlive && officer.Alert &&
                !officer.Body.Down;
            if (target)
            {
                chest = officer.transform.position + Vector3.up * 1.1f;
                to = chest - muzzle;
                target = to.magnitude < YarikGunLogic.Range && !Physics.Linecast(muzzle, chest,
                    CollisionLayers.ToUnityMask(LayerMasks.WorldOnly), QueryTriggerInteraction.Ignore);
            }
            bool walking = Leading || (following && follow.Moving);
            bool turns = !walking || Driving;
            float elevation = 0f, error = 0f;
            if (target)
            {
                Vec3 d = YarikAxes.ToStory(chest - bird.transform.position);
                float wanted = Mathf.Atan2(d.X, d.Z);
                float facing = YarikAxes.YawToStoryRadians(bird.transform.eulerAngles.y);
                error = Mathf.DeltaAngle(facing * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                elevation = Mathf.Atan2(to.y, Mathf.Max(new Vector2(to.x, to.z).magnitude, .3f));
                if (turns) body.TargetYaw = wanted;
            }
            else if (!walking) FacePlayer();
            if (gun.Tick(dt, target, elevation, error, turns)) Fire(muzzle, chest);
        }

        void Fire(Vector3 muzzle, Vector3 chest)
        {
            if (simulation == null) return;
            float distance = Vector3.Distance(muzzle, chest), sigma = gun.Sigma(distance);
            Vector3 aim = (chest + Vector3.up * YarikGunLogic.Drop(distance) - muzzle).normalized;
            Vector3 side = Vector3.Cross(aim, Vector3.up).normalized, up = Vector3.Cross(side, aim);
            aim = (aim + side * gun.Gauss() * sigma + up * gun.Gauss() * sigma).normalized;
            // Source "yarik": the shared simulation never hits the player with it.
            simulation.Fire(UnityAxes.ToCore(muzzle), UnityAxes.ToCore(aim) * YarikGunLogic.BulletSpeed,
                YarikGunLogic.BulletGravity, YarikGunLogic.BulletDrag, YarikGunLogic.Damage, "yarik", true);
            Services.Sfx.Shot(UnityAxes.ToCore(muzzle), "pistol");
            bird.Kick();
            Shots++;
        }

        void OnGUI()
        {
            if (InDistrict || Event.current.type != EventType.Repaint || (pilot && CourtyardMenuActions.HideHud(pilot))) return;
            if (subtitle == null)
            {
                Font font = Resources.Load<Font>("KvartalPauseFont");
                hint = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16, alignment = TextAnchor.UpperRight, wordWrap = true,
                    padding = new RectOffset(10, 10, 5, 5)
                };
                hint.normal.textColor = Color.white;
                subtitle = new GUIStyle(GUI.skin.box)
                    { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                if (font) hint.font = subtitle.font = font;
                subtitle.normal.textColor = Color.white;
            }
            bool district = pilot && pilot.District;
            var caption = CourtyardHudLayout.CompanionSubtitlePixels(Screen.width, Screen.height, district);
            if ((!pilot || pilot.ShowControlHints) && (streetPath==null || !Driving))
            {
                string lead = Leading ? "G · Yarik, stop" : "G · Yarik, lead";
                string walk = following ? "T · Yarik, wait here" : "T · Yarik, follow me";
                string cover = "H · " + (covering ? "Yarik, hold fire" : "Yarik, cover me");
                if (district)
                {
                    lead=Leading ? "G   Ярик, стой" : "G   Ярик, веди";
                    walk=following ? "T   Жди здесь" : "T   Иди за мной";
                    cover=covering ? "H   Отбой" : "H   Прикрой меня";
                }
                bool canCover = streetPath == null || (officer && officer.isActiveAndEnabled);
                var commands = new GUIContent(Driving ? cover : lead + "\n" + walk + (canCover ? "\n" + cover : ""));
                hint.CalcMinMaxWidth(commands, out _, out float preferredWidth);
                float hintWidth = Mathf.Min(Mathf.Ceil(preferredWidth), Screen.width - 24f);
                float hintHeight = Mathf.Ceil(hint.CalcHeight(commands, hintWidth));
                float top = district
                    ? CourtyardHudLayout.DistrictHintTop(Screen.height, hintHeight, caption.yMin) : 12f;
                var bounds = new Rect(Screen.width - hintWidth - 12f, top, hintWidth, hintHeight);
                Color previous = GUI.color;
                GUI.color = new Color(.055f, .073f, .078f, .88f);
                GUI.DrawTexture(bounds, Texture2D.whiteTexture);
                GUI.color = previous;
                GUI.Label(bounds, commands, hint);
            }
            if (lineLeft <= 0f || line == null) return;
            GUI.Box(caption, line, subtitle);
        }

        void OnDestroy()
        {
            if (speech != null) speech.Spoken -= Show;
        }
    }
}
