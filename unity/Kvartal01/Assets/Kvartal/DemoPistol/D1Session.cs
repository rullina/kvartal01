using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.DemoPistol
{
    [DisallowMultipleComponent]
    public sealed class D1Session : MonoBehaviour, IWeaponUser, IBulletWorld
    {
        public bool DiagnosticTrace;
        // Opt in only for hosts using both Unity input backends.
        public bool IncludeLegacyMouse { get; set; }
        public event Action<Vector2> CameraKick; // additive local Euler X,Y degrees; retained by the camera owner
        public event Action<BulletHitInfo> HitLanded;
        public int SegmentCount { get; private set; }
        public int HitLandedCount { get; private set; }
        public int Magazine => loop?.Gun?.Ammo.Mag ?? 0;
        public int Reserve => loop?.Gun?.Ammo.Reserve ?? 0;
        public int ActiveBullets => loop?.Simulation.Shots.Count ?? 0;
        public int Shots => loop?.Shots ?? 0;
        public bool IsReloading => loop?.Gun?.Ammo.Reloading == true;
        public bool IsAiming => loop != null && loop.Aiming;
        readonly UnityBulletWorld world = new UnityBulletWorld();
        readonly Collider[] overlaps = new Collider[16];
        D1Loop loop;
        IWeaponRig rig;
        public WeaponSlot Selected => loop.Selected;
        PlayerHealth playerHealth;
        Camera view;
        D1View art;
        D1Impact surfaceEffects;
        float baseFov, lastAppliedFov;
        int lastTick = -1;
        double pitch, yaw;
        float zoom;
        bool ownsFov;
        Mouse fixtureMouse;
        Keyboard fixtureKeyboard;
        // Only the acceptance fixture selects specific virtual devices. The game reads the active physical devices.
        internal void SelectFixtureDevices(Mouse mouse, Keyboard keyboard)
        {
            fixtureMouse = mouse;
            fixtureKeyboard = keyboard;
        }

        // Standalone range. Never dispatch to arbitrary components in the loaded scenes.
        public void Bind(Camera camera, Transform playerRoot, LayerMask mask) =>
            BindCore(camera, playerRoot, mask, null);

        // Give the encounter this simulator and the same health as the player's receiver.
        // It listens to Discharged directly. A BallisticsService bridge would notify it twice.
        public BulletSimulator BindGameplay(Camera camera, Transform playerRoot, LayerMask mask, PlayerHealth health,
            IWeaponRig loadout = null, Collider ignoredCollider = null)
        {
            if (loop != null && rig != loadout) throw new InvalidOperationException("Cannot replace a bound weapon rig.");
            rig = loadout;
            if (health == null) throw new ArgumentNullException(nameof(health));
            BindCore(camera, playerRoot, mask, health);
            world.ignoredCollider = ignoredCollider;
            return loop.Simulation;
        }

        void BindCore(Camera camera, Transform playerRoot, LayerMask mask, PlayerHealth health)
        {
            if (camera == null || playerRoot == null) throw new ArgumentNullException("Bind requires a camera and the observer collision root");
            // Keep in-flight bullets and existing listeners bound to their original world.
            if (loop != null && playerHealth != health)
                throw new InvalidOperationException("Choose range or gameplay and one PlayerHealth for the session lifetime.");
            playerHealth = health;
            if (camera != view) { RestoreView(); view = camera; baseFov = view.fieldOfView; }
            world.playerRoot = playerRoot; world.mask = mask;
            if (loop == null)
            {
                art = GetComponent<D1View>() ?? gameObject.AddComponent<D1View>();
                surfaceEffects = GetComponent<D1Impact>() ?? gameObject.AddComponent<D1Impact>();
                loop = new D1Loop(this, new SystemRandomSource(BenchSeed), rig);
                loop.Shot += OnShot;
                if (rig == null) loop.Reload += () => Services.Sfx.Play("metal", -18f);
                loop.Simulation.SurfaceImpact += surfaceEffects.Show;
                loop.Simulation.HitLanded += OnHit;
            }
            if (rig == null) art.Bind(camera);
        }

        internal void QueueFixtureVisualToken()
        {
            if (playerHealth != null || fixtureMouse == null || !fixtureMouse.added || loop == null || !loop.Enabled)
                throw new InvalidOperationException("A visual token requires the active D1 acceptance fixture.");
            loop.QueueFixtureVisualToken();
        }

        // Reuse the shared world query/metadata. Only the neutral D1 plate and durable
        // targets such as the car receive a callback; other objects get surface effects.
        internal sealed class RangeCollider : IBulletCollider
        {
            public UnityBulletCollider Contact { get; }
            public RangeCollider(UnityBulletCollider contact) { Contact = contact; }
            public IBulletTarget Target => (IBulletTarget)Contact.Collider.GetComponentInParent<D1Target>()
                ?? Contact.Collider.GetComponentInParent<IDurableTarget>();
            public string SurfaceMeta => Contact.SurfaceMeta;
            public bool IsVehicle => Contact.IsVehicle;
        }

        void OnShot(string kind)
        {
            if (rig == null)
            {
                art.Flash();
                Services.Sfx.Shot(UnityAxes.ToCore(view.transform.position), kind);
            }
            CameraKick?.Invoke(new Vector2(-(float)pitch * Mathf.Rad2Deg, -(float)yaw * Mathf.Rad2Deg));
            pitch = yaw = 0;
        }

        void OnHit(BulletHitInfo info)
        {
            HitLandedCount++;
            HitLanded?.Invoke(info); // diagnostics/listeners only: no marker drawn in normal play
        }

        // Call once, from the end of the camera owner's frame after it installs the view.
        public void TickAfterView(bool canUseWeapon) => TickAfterView(canUseWeapon, null);

        public void TickAfterView(bool canUseWeapon, float? verticalBaseFov)
        {
            if (!isActiveAndEnabled || loop == null || view == null || lastTick == Time.frameCount) return;
            lastTick = Time.frameCount;
            if (playerHealth?.IsDowned == true) canUseWeapon = false;
            var m = fixtureMouse ?? Mouse.current;
            var key = (fixtureKeyboard ?? Keyboard.current)?.rKey;
            bool left = m != null && m.leftButton.isPressed;
            bool right = m != null && m.rightButton.isPressed;
            bool fire = m != null && m.leftButton.wasPressedThisFrame;
            bool reload = key != null && key.wasPressedThisFrame;
            bool reloadHeld = key != null && key.isPressed;
#if ENABLE_INPUT_SYSTEM && ENABLE_LEGACY_INPUT_MANAGER
            // Wine can report motion to Mouse.current but buttons only to the Input Manager.
            // Combine the states before the single Frame call. Never mix in a physical fixture click.
            if (IncludeLegacyMouse && fixtureMouse == null)
            {
                left |= Input.GetMouseButton(0);
                right |= Input.GetMouseButton(1);
                fire |= Input.GetMouseButtonDown(0);
            }
#elif !ENABLE_INPUT_SYSTEM
            // The clean GameCI project can use Legacy input. Fixture devices still take precedence.
            if (fixtureMouse == null)
            {
                left = Input.GetMouseButton(0);
                right = Input.GetMouseButton(1);
                fire = Input.GetMouseButtonDown(0);
            }
            if (fixtureKeyboard == null)
            {
                reload = Input.GetKeyDown(KeyCode.R);
                reloadHeld = Input.GetKey(KeyCode.R);
            }
#endif
            if (verticalBaseFov.HasValue) baseFov = verticalBaseFov.Value;
            else if (canUseWeapon && (!loop.Enabled || !OwnsCurrentFov())) baseFov = view.fieldOfView;
            var slot = rig != null && canUseWeapon ? ReadSlot() : null;
            bool attacking = fire || (left && Selected == WeaponSlot.AKX200);
            loop.Frame(canUseWeapon, left, right, reloadHeld, fire, reload,
                       !canUseWeapon || !attacking || OriginClear(), Time.deltaTime, slot);
            if (!canUseWeapon) { RestoreView(); return; }
            rig?.SetBaseFieldOfView(baseFov);
            zoom = Mathf.MoveTowards(zoom, IsAiming && !IsReloading ? 1f : 0f, Time.deltaTime * 7f);
            float reload01 = IsReloading ? (float)(loop.Gun.Ammo.T / loop.Gun.Ammo.Length) : -1f;
            if (zoom == 0f) RestoreFov();
            else
            {
                view.fieldOfView = Mathf.Max(1f, baseFov - 10f * zoom);
                lastAppliedFov = view.fieldOfView;
                ownsFov = true;
            }
            if (rig == null) art.Present(true, IsAiming, reload01, Time.deltaTime);
        }

        static WeaponSlot? ReadSlot()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard?.digit1Key.wasPressedThisFrame == true) return WeaponSlot.M1911;
            if (keyboard?.digit2Key.wasPressedThisFrame == true) return WeaponSlot.AKX200;
            if (keyboard?.digit3Key.wasPressedThisFrame == true) return WeaponSlot.Knife;
#else
            if (Input.GetKeyDown(KeyCode.Alpha1)) return WeaponSlot.M1911;
            if (Input.GetKeyDown(KeyCode.Alpha2)) return WeaponSlot.AKX200;
            if (Input.GetKeyDown(KeyCode.Alpha3)) return WeaponSlot.Knife;
#endif
            return null;
        }

        bool OriginClear()
        {
            // Rays cannot see a collider they start inside. Veto only an overlapping origin;
            // subsequent travel and the nearest contact belong exclusively to the fixed step.
            int n = Physics.OverlapSphereNonAlloc(view.transform.position, .015f, overlaps,
                                                   world.mask, QueryTriggerInteraction.Collide);
            if (n == overlaps.Length) return false;
            for (int i = 0; i < n; i++)
                if (!overlaps[i].transform.IsChildOf(world.playerRoot)) return false;
            return true;
        }

        // Opt-in clock for deterministic paired runs. The courtyard keeps its own input and clock.
        public int? BenchSeed { get; set; }
        public bool BenchDrawn => loop != null && loop.Weapon.Drawn;
        public string BenchStep(bool pressed, bool aim, bool reload, float dt)
        {
            if (!BenchSeed.HasValue) throw new InvalidOperationException("Set seed before BindGameplay");
            bool clear = !pressed || OriginClear();
            int previous = Shots;
            string reason = !pressed ? "idle" : !BenchDrawn ? "drawing" : !clear ? "obstructed" :
                IsReloading ? "reloading" : Magazine == 0 ? "empty" : loop.Weapon.Delay > 0 ? "cooldown" : "blocked";
            loop.Frame(true, pressed, aim, reload, pressed, reload, clear, dt);
            loop.Step(dt, this);
            zoom = Mathf.MoveTowards(zoom, IsAiming && !IsReloading ? 1f : 0f, dt * 7);
            view.fieldOfView = baseFov - zoom * 10;
            art.Present(true, IsAiming, IsReloading ? (float)(loop.Gun.Ammo.T / loop.Gun.Ammo.Length) : -1, dt);
            return Shots != previous ? "fired" : pressed && IsReloading ? "reloading" : reason;
        }

        void FixedUpdate()
        {
            if (!BenchSeed.HasValue && loop != null) loop.Step(Time.fixedDeltaTime, this);
        }

        public void ResetSession()
        {
            RestoreView();
            loop?.Reset();
            pitch = yaw = 0;
            SegmentCount = HitLandedCount = 0;
            surfaceEffects?.ClearMarks();
        }

        bool OwnsCurrentFov() => view != null && ownsFov && Mathf.Approximately(view.fieldOfView, lastAppliedFov);

        void RestoreFov()
        {
            if (OwnsCurrentFov()) view.fieldOfView = baseFov;
            ownsFov = false;
        }

        void RestoreView()
        {
            RestoreFov();
            zoom = 0;
            if (art != null) art.Present(false, false, -1, 0);
        }

        void OnDisable()
        {
            loop?.Frame(false, false, false, false, false, false, true, 0);
            RestoreView();
        }

        void OnDestroy()
        {
            if (loop == null) return;
            loop.Simulation.HitLanded -= OnHit;
            loop.Simulation.SurfaceImpact -= surfaceEffects.Show;
            loop.Simulation.Clear();
        }

        bool IBulletWorld.TryGetPlayerPosition(out Vec3 position) => world.TryGetPlayerPosition(out position);
        bool IBulletWorld.Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit)
        {
            bool landed = world.Raycast(from, to, excludePlayer, out hit);
            // Gameplay preserves UnityBulletCollider (including the actual child hitbox).
            // BulletSimulator.Impact alone dispatches BulletHit before raising HitLanded.
            if (playerHealth == null && landed && hit.Collider is UnityBulletCollider collider)
                hit = new RayHit(hit.Position, hit.Normal, new RangeCollider(collider), hit.ShapeIndex);
            SegmentCount++;
            if (DiagnosticTrace)
                Debug.Log($"KV-D1 segment={SegmentCount} from={from} to={(landed ? hit.Position : to)} hit={landed}");
            return landed;
        }
        double IWeaponUser.Crouch => 0;
        double IWeaponUser.Zoom => zoom;
        bool IWeaponUser.Held => loop?.Held == true;
        double IWeaponUser.Pitch { get => pitch; set => pitch = value; }
        double IWeaponUser.Yaw { get => yaw; set => yaw = value; }
        Vec3 IWeaponUser.CamPosition => UnityAxes.ToCore(view.transform.position);
        Vec3 IWeaponUser.CamForward => UnityAxes.ToCore(view.transform.forward);
        Vec3 IWeaponUser.CamRight => UnityAxes.ToCore(view.transform.right);
        Vec3 IWeaponUser.CamUp => UnityAxes.ToCore(view.transform.up);
    }
}
