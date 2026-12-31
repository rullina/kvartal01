using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Game.PredatorArt;
using Kvartal.Game.PredatorDamage;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game.Predators
{
    // Run after pilot movement, camera and discharge events. One pair per game scene.
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    public sealed class PredatorEncounter : MonoBehaviour
    {
        NivaPilot pilot;
        Transform feet;
        PlayerHealth health;
        BulletSimulator simulation;
        Func<bool> inYard, suspended;
        Animal dog, wolf;
        readonly PredatorReadiness readiness = new PredatorReadiness();
        float footfall;

        public Func<bool> AttackAllowed { get; set; }
        public PredatorResponse DogBody => dog.Response;
        public PredatorResponse WolfBody => wolf.Response;

        // Optional override before a run. Never switch solvers automatically on failure.
        public void ConfigureBodies(QuadrupedBackend dogEngine, QuadrupedBackend wolfEngine)
        {
            ClearAttackState();
            dog.Select(dogEngine);
            wolf.Select(wolfEngine);
        }

        bool MayPursue(Animal animal)
        {
#if KVARTAL_ONE_MAP
            return AttackAllowed != null && animal.Response.Provoked;
#else
            return AttackAllowed == null || animal.Response.Provoked;
#endif
        }

        public void ClearAttackState()
        {
            dog?.Disengage();
            wolf?.Disengage();
        }

        bool Receiving => isActiveAndEnabled && pilot && pilot.isActiveAndEnabled && inYard() &&
            !health.IsDowned && !pilot.MenuPaused &&
            !pilot.ComparisonOpen && suspended?.Invoke() != true && ReplayWindow.Focused && Time.timeScale > 0;

        void WeaponHit(BulletHitInfo info)
        {
            if (info == null || !info.IsTarget || !(info.Collider is UnityBulletCollider contact) ||
                !contact.Collider || AttackAllowed == null || !Receiving) return;
            var target = info.Collider?.Target;
            var animal = ReferenceEquals(target, Dog) ? dog : ReferenceEquals(target, Wolf) ? wolf : null;
            if (animal != null && PredatorStrike.Weapon(info, animal.Health, out var strike))
                animal.Impact(strike, feet.position, AttackAllowed?.Invoke()==true);
        }

        void Contact(Animal animal, PredatorImpact impact)
        {
            if (impact.Killed) animal.DisableLegs();
            if (impact.Damage.Kind == DamageKind.Collision && AttackAllowed != null && Receiving &&
                PredatorStrike.Vehicle(impact.Damage, impact.Point, impact.Direction, impact.Killed, out var strike))
                animal.Impact(strike, feet.position, AttackAllowed?.Invoke()==true);
        }

        bool CanHunt => readiness.CanHunt && AttackAllowed?.Invoke() != false;

        public PredatorHealth Dog => dog.Health;
        public PredatorHealth Wolf => wolf.Health;
        public PredatorPhase DogPhase => dog.Brain.Phase;
        public PredatorPhase WolfPhase => wolf.Brain.Phase;

        public static PredatorEncounter Install(Transform yard, NivaPilot pilot, Transform feet,
            PlayerHealth health, BulletSimulator simulation, Func<bool> inYard, Func<bool> suspended = null)
        {
            if (!yard || !pilot || !feet || health == null || simulation == null || inYard == null)
                throw new ArgumentException("Predators require a complete live courtyard binding.");
            if (yard.GetComponent<PredatorEncounter>())
                throw new InvalidOperationException("Reset the existing courtyard predators.");

            var encounter = yard.gameObject.AddComponent<PredatorEncounter>();
            encounter.pilot = pilot;
            encounter.feet = feet;
            encounter.health = health;
            encounter.simulation = simulation;
            encounter.inYard = inYard;
            encounter.suspended = suspended;
            encounter.dog = new Animal(yard, feet, health, false);
            encounter.wolf = new Animal(yard, feet, health, true);
            encounter.Dog.Hit += impact => encounter.Contact(encounter.dog, impact);
            encounter.Wolf.Hit += impact => encounter.Contact(encounter.wolf, impact);
            encounter.ResetEncounter();
            if (encounter.isActiveAndEnabled) encounter.Listen();
            return encounter;
        }

        void OnEnable()
        {
            if (simulation != null) Listen();
        }

        void Listen()
        {
            simulation.HitLanded += WeaponHit;
            simulation.Discharged += Gunshot;
            health.Downed += Halt;
        }

        void OnDisable()
        {
            if (simulation == null) return;
            ClearAttackState();
            dog?.StopBody();
            wolf?.StopBody();
            simulation.HitLanded -= WeaponHit;
            simulation.Discharged -= Gunshot;
            health.Downed -= Halt;
            Halt();
            dog?.Hide();
            wolf?.Hide();
        }

        void Halt()
        {
            dog?.Suspend();
            wolf?.Suspend();
            readiness.Suspend();
            footfall = 0;
        }

        public void ResetEncounter()
        {
            Physics.SyncTransforms();
            ClearAttackState();
            readiness.Reset();
            footfall = 0;
            bool available = inYard();
            dog.Restart(available, pilot.PlayerPosition);
            wolf.Restart(available, pilot.PlayerPosition);
            Physics.SyncTransforms();
        }

        void Gunshot(Vec3 point, string source)
        {
            if (!CanHunt || !point.IsFinite || !pilot.CanUseWeapon || !inYard() ||
                health.IsDowned || suspended?.Invoke() == true) return;
            Vector3 origin = UnityAxes.ToUnity(point);
            if (MayPursue(dog)) dog.Hear(origin, float.PositiveInfinity);
            if (MayPursue(wolf)) wolf.Hear(origin, float.PositiveInfinity);
        }

        void LateUpdate()
        {
            bool available = pilot && inYard();
            if (!available || !pilot.isActiveAndEnabled || health.IsDowned ||
                !ReplayWindow.Focused || pilot.MenuPaused || pilot.ComparisonOpen || Time.deltaTime <= 0 ||
                suspended?.Invoke() == true || (!pilot.IsDriving && !pilot.CanUseWeapon))
            {
                Halt();
                if (!available)
                {
                    dog.Hide();
                    wolf.Hide();
                }
                return;
            }

            float dt = Mathf.Min(.1f, Time.deltaTime);
            bool driving = pilot.IsDriving;
            readiness.Tick(dt, driving);
            // Keep stepping both animals so hitboxes, wounds and hit poses remain live.
            bool hunt = CanHunt;
            Vector3 player = driving ? pilot.PlayerPosition : feet.position;
            if (hunt)
            {
                var move = pilot.GroundDisplacement;
                float distance = new Vector2(move.x, move.z).magnitude;
                footfall += distance;
                if (footfall >= 1.15f)
                {
                    footfall = 0;
                    float radius = distance / Time.deltaTime > 4f ? 12f : 6f;
                    if (health.Prone > .5 || health.Crouch > .5) radius = 2f;
                    if (MayPursue(dog)) dog.Hear(player, radius);
                    if (MayPursue(wolf)) wolf.Hear(player, radius);
                }
            }
            else footfall = 0;

            dog.Step(dt, player, hunt && MayPursue(dog));
            if (!health.IsDowned) wolf.Step(dt, player, hunt && MayPursue(wolf));
        }

        sealed class Animal
        {
            readonly bool wolf;
            readonly Transform yard, root;
            readonly PredatorMotor motor;
            readonly PredatorVisual art;
            readonly PredatorBodyView bodyView;
            readonly Func<Vector3, bool> moveAndCheck;
            public readonly PredatorResponse Response;
            readonly PredatorCall call;
            readonly Vector3 spawn;
            readonly PlayerHealth playerHealth;
            public readonly PredatorHealth Health;
            public readonly PredatorBrain Brain;
            Vector3 home, noise;
            bool heard, placed, pursuing;
            float retry, ready, hint;

            public Animal(Transform yard, Transform feet, PlayerHealth playerHealth, bool wolf)
            {
                this.wolf = wolf;
                this.yard = yard;
                this.playerHealth = playerHealth;
                spawn = wolf ? new Vector3(1.45f, 0, -31) : new Vector3(-5, 0, 9);
                root = new GameObject(wolf ? "Wolf" : "Dog").transform;
                root.SetParent(yard, false);
                root.localPosition = spawn;
                Brain = new PredatorBrain(wolf);
                motor = new PredatorMotor(root, feet, wolf);
                art = PredatorVisual.Create(root, wolf);
                Health = PredatorHealth.Install(root, wolf, art.Body, art.Head, feet, playerHealth);
                call = PredatorCall.Create(root, wolf);
                bodyView = new PredatorBodyView(art, wolf);
                Response = new PredatorResponse(wolf, wolf ? QuadrupedBackend.OpenDelirium : QuadrupedBackend.Arsa,
                    Health.Hp, motor.SeedObstacles, bodyView.StruckLeg);
                moveAndCheck = motor.AdvanceImpact;
            }

            public void Impact(in PredatorStrike strike, Vector3 player, bool allowResponse)
            {
                if (!placed || !Health.Active || Health.IsDead != strike.Killed) return;
                string before = Response.Failure;
                if (Response.Impact(true, strike, root.position, root.rotation, allowResponse))
                {
                    call.Stop();
                    Release();
                    Debug.Log(FormattableString.Invariant(
                        $"KV-ANIMAL name={root.name} backend={Response.Backend} car={strike.Car} phase={Response.Phase} parts={Response.Body.Count} injury={Response.Injury:F3}"));
                }
                if (before == null && Response.Failure != null) Fault();
                if (Response.Provoked && !strike.Car) Hear(player, float.PositiveInfinity);
            }

            void Fault()
            {
                bodyView.Release();
                Debug.LogError($"KV-ANIMAL {root.name} {Response.Backend} unavailable: {Response.Failure}");
            }

            public void Restart(bool available, Vector3 player)
            {
                Suspend();
                Response.Reset();
                bodyView.Release();
                placed = false;
                retry = hint = ready = 0;
                Health.ResetLife();
                art.ResetPose();
                root.gameObject.SetActive(false);
                if (available) Place(player);
            }

            void Place(Vector3 player)
            {
                retry = 1f;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 candidate = spawn;
                    if (i == 1) candidate.x = wolf ? -1.45f : -3.6f;
                    if (i == 2) candidate = wolf ? new Vector3(-3.8f, 0, -32) : new Vector3(-5, 0, 6.9f);
                    var at=yard.TransformPoint(candidate);
#if KVARTAL_ONE_MAP
                    // Both homes need their own elevation across the sports field.
                    if (!Physics.Raycast(at+Vector3.up*4,Vector3.down,out var ground,8,
                        Kvartal.Vehicles.Pilot.NivaPilotCar.RoadMask,QueryTriggerInteraction.Ignore)) continue;
                    at.y=ground.point.y;
#endif
                    if (!motor.TryGround(at, out Vector3 point) ||
                        (player - point).sqrMagnitude < 16f) continue;
                    home = point;
                    root.SetPositionAndRotation(home, yard.rotation * Quaternion.Euler(0, wolf ? -25 : 165, 0));
                    placed = true;
                    ready = 2f;
                    root.gameObject.SetActive(true);
                    return;
                }
                if (hint <= 0)
                {
                    Debug.LogWarning($"KV-PREDATOR {root.name} spawn deferred until clear.");
                    hint = 30f;
                }
            }

            public void Suspend()
            {
                if (!Health) return;
                bodyView.UpdateContacts(false);
                Health.Active = false;
                if (art) art.Suspend();
                if (call) call.Stop();
                Release();
            }

            public void Disengage()
            {
                Response.Disengage();
                if(call) call.Stop();
                Release();
            }

            public void Select(QuadrupedBackend backend)
            {
                bodyView.Release();
                Response.Select(backend);
            }

            public void StopBody()
            {
                Response.StopBody();
                bodyView.Release();
                DisableLegs();
            }

            public void DisableLegs() => bodyView.UpdateContacts(false);

            void Release()
            {
                pursuing = heard = false;
                Brain.Reset();
                motor.Reset();
            }

            public void Hide()
            {
                if (root && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            }

            bool Inside(Vector3 world)
            {
                Vector3 p = yard.InverseTransformPoint(world);
                return Mathf.Abs(p.y) < 2.5f && PredatorTerritory.Contains(wolf, p.x, p.z, pursuing);
            }

            public void Hear(Vector3 origin, float radius)
            {
                if (!placed || !Health.Active || Health.IsDead || ready > 0 || !Inside(origin)) return;
                float range = Mathf.Min(Brain.HearingRange, radius);
                if ((origin - root.position).sqrMagnitude > range * range) return;
                noise = origin;
                heard = true;
            }

            public void Step(float dt, Vector3 player, bool hunt)
            {
                hint -= dt;
                if (!placed)
                {
                    retry -= dt;
                    if (retry <= 0) Place(player);
                    if (!placed) return;
                }
                if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
                Health.Active = true;
                bool physical = Response.HasBody;
                Response.Tick(dt, Health.IsDead, moveAndCheck);
                if (Response.HasBody)
                {
                    bodyView.Apply(Response, dt);
                    bodyView.UpdateContacts(!Health.IsDead);
                    return; // Never let the pursuit motor or a bite overwrite a physics step.
                }
                if (physical)
                {
                    if (Response.Failure != null) Fault();
                    else bodyView.Release();
                    if (hunt && Response.Provoked && Inside(player)) { noise = player; heard = true; }
                }
                if (Health.IsDead)
                {
                    DisableLegs();
                    call.Stop();
                    if (Brain.Phase != PredatorPhase.Idle) Release();
                    art.Pose(0, false, false, 0, true, dt);
                    return;
                }
                ready -= dt;
                Vector3 pos = root.position;
                Vector3 offset = player - pos;
                bool eligible = hunt && ready <= 0 && Inside(player);
                if (!eligible && pursuing)
                {
                    call.Stop();
                    Release();
                }
                Vector3 forward = root.forward;
                bool sees = eligible && PredatorTerritory.InView(offset.x, offset.z,
                    forward.x, forward.z, Brain.SightRange, Brain.SightCos) &&
                    motor.Clear(pos + Vector3.up * (wolf ? .74f : .61f),
                        player + Vector3.up * Mathf.Min(1.1f, (float)(playerHealth.HeadY - playerHealth.Position.Y) * .8f));
                if (eligible && (sees || heard)) pursuing = true;
                PredatorPhase before = Brain.Phase;
                Brain.Tick(dt, pos.x, pos.z, home.x, home.z, sees, player.x, player.z,
                    eligible && heard, noise.x, noise.z);
                heard = false;
                PredatorPhase phase = Brain.Phase;
                if (phase == PredatorPhase.Idle || phase == PredatorPhase.Return) pursuing = false;
                if (phase == PredatorPhase.Warn && before != phase)
                    call.Play(true);
                else if (hunt && hint <= 0 && (!wolf || offset.sqrMagnitude >= 64) &&
                    offset.sqrMagnitude < (wolf ? 400 : 169) &&
                    (phase == PredatorPhase.Idle || phase == PredatorPhase.Chase || phase == PredatorPhase.Investigate))
                {
                    call.Play(false);
                    art.Bark();
                    hint = wolf ? 14 : 10;
                }

                bool lunge = phase == PredatorPhase.Lunge;
                if (Brain.Speed > 0 || phase == PredatorPhase.Warn)
                    motor.Move(new Vector3(Brain.GoalX, pos.y, Brain.GoalZ), Brain.Speed * Response.SpeedFactor, dt, lunge);
                float speed = (root.position - pos).magnitude / dt;
                art.Pose(speed, phase == PredatorPhase.Warn, lunge, Health.Hit01, false, dt);
                bodyView.UpdateContacts(true);
                if (Brain.TryBite && sees && lunge && Vector3.Dot(root.forward, offset) > 0)
                {
                    double beforeHp = playerHealth.Hp;
                    bool landed = Health.TryBite(art.Jaw.position, true);
                    if (art.UsesShepherd && System.Environment.GetEnvironmentVariable("KV_SHEPHERD_TRACE") == "1")
                        Debug.Log($"KV-SHEPHERD CONTACT landed={landed} loss={beforeHp - playerHealth.Hp:F1}");
                }
            }
        }
    }
}
