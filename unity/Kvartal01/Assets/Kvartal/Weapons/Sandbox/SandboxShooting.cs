#if UNITY_5_3_OR_NEWER
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Core.Player.Adapter;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Weapons.Sandbox
{
    // Attach once to an FPS rig (or drop the prefab under its camera).
    // No global Services changes, no second raycast, no dependency on a concrete target.
    public sealed class SandboxShooting : MonoBehaviour, IWeaponUser
    {
        public Camera aimCamera;
        public Transform playerRoot;
        public PlayerAdapter player;
        public bool controlsEnabled = true;
        public bool showHud = true;
        public SandboxPistolSession Session { get; private set; }

        UnityBulletWorld world;
        float hitUntil, flashUntil;
        Vector3 lastHit;
        bool held;
        System.Func<double, double> previousAngle;
        System.Func<System.Numerics.Vector2> previousKick;
        bool bound;

        void OnEnable()
        {
            if (player == null) player = GetComponentInParent<PlayerAdapter>();
            if (aimCamera == null && player != null) aimCamera = player.cam;
            if (aimCamera == null) aimCamera = GetComponentInParent<Camera>();
            if (aimCamera == null)
            {
                Debug.LogError("SandboxShooting: assign aimCamera.", this);
                enabled = false;
                return;
            }
            if (playerRoot == null) playerRoot = player != null ? player.transform : aimCamera.transform.root;
            world = new UnityBulletWorld
            {
                playerRoot = playerRoot,
                mask = CollisionLayers.ToUnityMask(LayerMasks.Bullet)
            };
            Session = new SandboxPistolSession(this, new SystemRandomSource());
            Session.Simulator.HitLanded += OnHit;
            Session.Weapon.Flashed += OnFlash;
            Session.Weapon.ShotSound += OnShot;
            Session.Weapon.SfxPlayed += OnSfx;
            if (player != null)
            {
                previousAngle = player.View.WeaponViewAngle;
                previousKick = player.WeaponKick;
                player.View.WeaponViewAngle = Session.Weapon.ViewAngle;
                player.WeaponKick = () => new System.Numerics.Vector2(
                    (float)Session.Weapon.ViewPitchKick, (float)Session.Weapon.ViewRollKick);
                bound = true;
            }
        }

        void OnDisable()
        {
            if (Session != null)
            {
                Session.Simulator.HitLanded -= OnHit;
                Session.Weapon.Flashed -= OnFlash;
                Session.Weapon.ShotSound -= OnShot;
                Session.Weapon.SfxPlayed -= OnSfx;
                Session.Simulator.Clear();
            }
            if (bound && player != null)
            {
                player.View.WeaponViewAngle = previousAngle;
                player.WeaponKick = previousKick;
            }
            bound = false;
            held = false;
            hitUntil = flashUntil = 0;
        }

        void Update()
        {
            if (Session == null) return;
            bool allowed = controlsEnabled && (player == null || player.controlsEnabled)
                && Cursor.lockState == CursorLockMode.Locked && Application.isFocused && Time.timeScale > 0;
            bool down = false, reload = false;
            held = false;
            if (allowed)
            {
#if ENABLE_INPUT_SYSTEM
                var mouse = Mouse.current;
                held = mouse != null && mouse.leftButton.isPressed;
                down = mouse != null && mouse.leftButton.wasPressedThisFrame;
                reload = Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                held = Input.GetMouseButton(0);
                down = Input.GetMouseButtonDown(0);
                reload = Input.GetKeyDown(KeyCode.R);
#endif
            }
            Session.Frame(down, reload, Time.deltaTime);
        }

        void FixedUpdate()
        {
            if (Session != null) Session.Physics(Time.fixedDeltaTime, world);
        }

        void OnHit(BulletHitInfo info)
        {
            lastHit = UnityAxes.ToUnity(info.Position);
            hitUntil = Time.time + 0.35f;
        }
        void OnFlash() => flashUntil = Time.time + 0.08f;
        void OnShot(string kind) => Services.Sfx.Shot(CamPosition, kind);
        void OnSfx(string name, double db) => Services.Sfx.Play(name, (float)db);

        void OnGUI()
        {
            if (!showHud || Session == null || aimCamera == null) return;
            var oldColor = GUI.color;
            var rect = aimCamera.pixelRect;
            float x = rect.center.x, y = Screen.height - rect.center.y;
            float s = Mathf.Max(1f, Screen.height / 720f);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x - 9*s, y - 2*s, 18*s, 4*s), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 2*s, y - 9*s, 4*s, 18*s), Texture2D.whiteTexture);
            GUI.color = Time.time < flashUntil ? Color.yellow : Color.white;
            GUI.DrawTexture(new Rect(x - 8*s, y - s, 16*s, 2*s), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - s, y - 8*s, 2*s, 16*s), Texture2D.whiteTexture);
            if (Time.time < hitUntil)
            {
                Vector3 p = aimCamera.WorldToScreenPoint(lastHit);
                if (p.z > 0)
                {
                    GUI.color = Color.yellow;
                    GUI.DrawTexture(new Rect(p.x - 5*s, Screen.height - p.y - 5*s, 10*s, 10*s), Texture2D.whiteTexture);
                }
            }
            var ammo = Session.Weapon.Ammo;
            GUI.color = Color.white;
            var style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(22*s), alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(rect.xMax - 230*s, Screen.height - rect.yMin - 72*s, 210*s, 52*s),
                "ПМ  " + ammo.Text, style);
            GUI.color = oldColor;
        }

        public double Crouch => player != null ? player.Locomotion.Crouch : 0;
        public double Zoom => player != null ? player.View.Zoom : 0;
        public bool Held => held;
        public double Pitch
        {
            get => player != null ? player.View.Pitch : -Mathf.DeltaAngle(0f, aimCamera.transform.localEulerAngles.x) * Mathf.Deg2Rad;
            set
            {
                if (player != null) player.View.Pitch = value;
                else
                {
                    Vector3 angles = aimCamera.transform.localEulerAngles;
                    angles.x = -(float)value * Mathf.Rad2Deg;
                    aimCamera.transform.localEulerAngles = angles;
                }
            }
        }
        public double Yaw
        {
            get => player != null ? player.View.Yaw : UnityAxes.YawToCore(aimCamera.transform.localEulerAngles.y);
            set
            {
                if (player != null) player.View.Yaw = value;
                else
                {
                    Vector3 angles = aimCamera.transform.localEulerAngles;
                    angles.y = -(float)value * Mathf.Rad2Deg;
                    aimCamera.transform.localEulerAngles = angles;
                }
            }
        }
        public Vec3 CamPosition => UnityAxes.ToCore(aimCamera.transform.position);
        public Vec3 CamForward => UnityAxes.ToCore(aimCamera.transform.forward);
        public Vec3 CamRight => UnityAxes.ToCore(aimCamera.transform.right);
        public Vec3 CamUp => UnityAxes.ToCore(aimCamera.transform.up);
    }
}
#endif
