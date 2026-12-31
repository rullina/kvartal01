using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    public enum SwatCue { Alert, Step, SprintStep, Cover, Peek, Hit, Fall, Rise, Reply }

    /// <summary>05 listens via GameEvents. Position uses Contracts axes.</summary>
    public readonly struct SwatSound
    {
        public readonly SwatCue Cue;
        public readonly Vec3 Position;
        public readonly string Surface;
        public SwatSound(SwatCue cue, Vec3 point, string surface = null)
        {
            Cue = cue;
            Position = point;
            Surface = surface;
        }
    }

    [DisallowMultipleComponent]
    public sealed class SwatActor : MonoBehaviour, IActor
    {
        [SerializeField] TextAsset jointMap;
        [SerializeField] SwatProfile profile;
        [SerializeField] LayerMask scenery = (1 << 8) | (1 << 10) | 1;
        [SerializeField, Min(0)] float sight = 18, hearing = 28;
        [SerializeField, Range(0, 180)] float halfAngle = 65;
        [SerializeField, Min(.1f)] float runSpeed = 3.3f;

        public event Action<double, Vector3, string> Wounded;
        public event Action WoundsReset;

        public SwatRig Rig { get; private set; }
        public SwatBody Body { get; private set; }
        public bool Alert => tactics.Alert;
#if KVARTAL_SCHOOL
        public bool StationaryFixture { get; set; }
#endif
        // A missing school binding must never enable the legacy demo senses.
        Func<bool> attackAllowed;
        public Func<bool> AttackAllowed
        {
            get => attackAllowed;
            set
            {
                if (attackAllowed == value) return;
                ClearAttackState();
                attackAllowed = value;
                tactics.RetaliationOnly = RequiresHit;
            }
        }
#if KVARTAL_SCHOOL || KVARTAL_ONE_MAP
        bool RequiresHit => true;
#else
        bool RequiresHit => attackAllowed != null;
#endif
        bool ActiveTarget => observer && observer.gameObject.activeInHierarchy && player?.IsDowned != true;
        bool MayRespond => isActiveAndEnabled && ActiveTarget && attackAllowed?.Invoke() == true;
        public bool AlertOnSight { get; set; } = true;
        public bool Peeking => tactics.Peeking;
        public bool GoingToCover => Decision == SwatDecision.Cover && tactics.HasGoal;
        public SwatDecision Decision => tactics.Decision;
        public bool HasLastKnown => tactics.LastKnown.HasValue;
        public Vec3 LastKnown => tactics.LastKnown.GetValueOrDefault();
        public Func<Vector3, Vector3, bool> CanFire { get; set; }
        public Func<Vector3, Vector3, bool> CanMove { get; set; }
        public float Crouch { get; private set; }
        public float Aim { get; private set; }
        public float Speed { get; private set; }
        public double Hp => tactics.Hp;
        public string Kind => tactics.Kind;
        public bool IsAlive => tactics.Alive;
        public Vec3 Position => UnityAxes.ToCore(transform.position);
        public int Replies { get; private set; }

        SwatTactics tactics = new SwatTactics(default, default, default, null);
        Transform observer, cover, start;
        Pose initial;
        BulletSimulator shared;
        // Shared simulation scopes spacing to this encounter. Never copy a peer's clue or permission.
        static readonly ConditionalWeakTable<BulletSimulator, List<SwatActor>> squads = new();
        List<SwatActor> peers;
        PlayerHealth player;
        IDisposable hearingSubscription;
        float stepDistance, pitch, kick;
        bool fallen, inCover, peeking;

        void Awake() => Initialize();

        public void Initialize()
        {
            if (Body != null) return;
            if (jointMap == null) throw new InvalidOperationException("D2Officer needs a joint map.");
            initial = new Pose(transform.position, transform.rotation);
            Rig = profile != null ? SwatRig.Create(transform, profile) : SwatRig.Create(transform);
            Body = new SwatBody(transform, Rig, jointMap, Contact, scenery);
        }

        // A null simulator means the accepted contact-only D1. Never step or clear another owner's bullets.
        public void Bind(Transform swatStart, Transform coverPoint, Transform playerEye,
            BulletSimulator sharedSimulation = null, PlayerHealth playerHealth = null)
        {
            if (!swatStart || !coverPoint || !playerEye) throw new ArgumentException("Expected SwatStart, Cover, player eye.");
            Initialize();
            Unlisten();
            start = swatStart;
            cover = coverPoint;
            observer = playerEye;
            shared = sharedSimulation;
            player = playerHealth;
            ResetActor();
        }

        void OnEnable() => Listen();
        void OnDisable()
        {
            Unlisten();
            if (RequiresHit) ClearAttackState();
        }

        // The menu calls this on both edges while physics is paused.
        public void ClearAttackState()
        {
            if (!Alert) return;
            tactics.Disengage();
            Aim = Speed = pitch = kick = stepDistance = 0;
            peeking = false;
        }

        void Listen()
        {
            if (!enabled || !gameObject.activeInHierarchy || !observer || hearingSubscription != null) return;
            hearingSubscription = GameEvents.Subscribe<ShotFired>(shot => HearShot(shot.Origin, shot.Source));
            if (shared != null)
            {
                peers = squads.GetOrCreateValue(shared);
                peers.Add(this);
                shared.Discharged += HearShot;
                shared.SurfaceImpact += NearImpact;
            }
        }

        void Unlisten()
        {
            if (hearingSubscription == null) return;
            hearingSubscription.Dispose();
            hearingSubscription = null;
            if (shared != null)
            {
                peers.Remove(this);
                peers = null;
                shared.Discharged -= HearShot;
                shared.SurfaceImpact -= NearImpact;
            }
        }

        public void ResetActor()
        {
            Initialize();
            Unlisten();
            transform.SetPositionAndRotation(start ? start.position : initial.position, start ? start.rotation : initial.rotation);
            tactics = new SwatTactics(Position, UnityAxes.ToCore(transform.forward),
                cover ? UnityAxes.ToCore(cover.position) : Position, ClearRoute, ClearLane)
                { RetaliationOnly = RequiresHit };
            if (observer)
            {
                tactics.Changed += LogDecision;
                Debug.Log($"KV-SWAT id={GetInstanceID()} state=Patrol reason=reset", this);
            }
            Aim = Speed = Crouch = pitch = stepDistance = kick = 0;
            fallen = inCover = peeking = false;
            Replies = 0;
            Rig.ResetPose();
#if KVARTAL_SCHOOL
            // Hold a repeatable low-ready pose clear of the panel until the first contact.
            // The idle clip otherwise swings an upper arm through the support before impact.
            if (StationaryFixture) Rig.Pose(.9f, 0, 0, 0, 0, 0);
#endif
            Body.Reset();
            WoundsReset?.Invoke();
            Listen();
        }

        internal void StandBy()
        {
            if (!gameObject.activeSelf) return;
            ResetActor();
            Unlisten();
            gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            Unlisten();
            Body?.Dispose();
        }

        void Signal(SwatCue cue) => GameEvents.Publish(new SwatSound(cue, Position));

        void LogDecision(SwatDecision from, SwatDecision to, string reason)
        {
            Debug.Log($"KV-SWAT id={GetInstanceID()} from={from} state={to} reason={reason} clue={tactics.LastKnown}", this);
            if (from == SwatDecision.Patrol && to == SwatDecision.Cover) Signal(SwatCue.Alert);
        }

        void NearImpact(BulletHitInfo info, string surface)
        {
            if (!RequiresHit) tactics.Impact(Position, info.Position, info.Source);
        }

        public void HearShot(Vec3 origin, string source)
        {
            if (!enabled || !gameObject.activeInHierarchy || !observer || player?.IsDowned == true) return;
            if (RequiresHit) return;
            tactics.Hear(Position, origin, source, hearing);
        }

        bool Contact(BulletHitInfo info)
        {
            info.IsTarget = IsAlive;
            double before = Hp;
            info.Killed = tactics.ApplyContact(info, RequiresHit && MayRespond);
            if (Hp < before) Wounded?.Invoke(before - Hp, UnityAxes.ToUnity(info.Position), info.Zone);
            if (!RequiresHit && IsAlive && !Alert && Hp < before)
                HearShot(info.Position - info.Velocity.Normalized() * 3, info.Source);
            GameEvents.Publish(new ActorHit(this, info));
            GameEvents.Publish(new SwatSound(SwatCue.Hit, info.Position, Body.LastSurface));
            if (info.Killed) GameEvents.Publish(new ActorDied(this));
            return info.Killed;
        }

        public void TakeDamage(in DamageInfo damage)
        {
            double before = Hp;
            bool killed = tactics.Damage(damage.Amount, damage.Zone);
            if (Hp < before && damage.Source != "bleeding")
                Wounded?.Invoke(before - Hp, Rig.Bone("Bip01 Spine2").position, damage.Zone);
            if (!killed)
            {
                if (damage.Source != "bleeding" && !Alert && damage.Amount > 0 && double.IsFinite(damage.Amount))
                    HearShot(Position, damage.Source);
                return;
            }
            Body.Collapse();
            GameEvents.Publish(new ActorDied(this));
        }

        void FixedUpdate() => Tick(Time.fixedDeltaTime);

        bool Clear(Vector3 a, Vector3 b) =>
            !Physics.Linecast(a, b, scenery, QueryTriggerInteraction.Ignore);

        float Turn(float dt, Vector3 direction)
        {
            var heading = Quaternion.LookRotation(direction);
            float old = transform.eulerAngles.y;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, dt * 290);
            return Mathf.DeltaAngle(old, transform.eulerAngles.y) / dt;
        }

        bool ClearLane(Vec3 from, Vec3 to) => Clear(UnityAxes.ToUnity(from), UnityAxes.ToUnity(to));

        // SquadFormation protects occupied ground and authored posts. Also keep two
        // officers from selecting the same unoccupied fallback while both are moving.
        bool Reserved(Vec3 point)
        {
            if (!RequiresHit || peers == null) return false;
            foreach (var peer in peers)
            {
                if (!peer || peer == this || !peer.isActiveAndEnabled || !peer.IsAlive ||
                    !peer.Alert || !peer.tactics.HasGoal || peer.Body.Down || peer.Body.Rising) continue;
                if (peer.Decision is not (SwatDecision.Cover or SwatDecision.Flank or SwatDecision.Retreat)) continue;
                if ((peer.tactics.Goal.WithY(point.Y) - point).LengthSquared < .82f * .82f) return true;
            }
            return false;
        }

        static readonly int groundMask = 1 | CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
        static bool Supported(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * .15f, Vector3.down, out var floor, .25f,
                groundMask, QueryTriggerInteraction.Ignore) && floor.normal.y >= .95f;

        bool NeedsSupport => RequiresHit && player != null && CanMove != null;

        bool ClearRoute(Vec3 from, Vec3 to)
        {
            if (!from.IsFinite || !to.IsFinite || !float.IsFinite((to - from).LengthSquared)) return false;
            var at = UnityAxes.ToUnity(from);
            var low = at + Vector3.up * .32f;
            var high = at + Vector3.up * 1.52f;
            var delta = UnityAxes.ToUnity(to - from);
            // Permit separation when displaced into a teammate. Test every nonzero leg.
            if (CanMove != null && (from != to || from != Position) &&
                !CanMove(at, UnityAxes.ToUnity(to))) return false;
            if (from == to)
            {
                if (from != Position && Reserved(to)) return false;
                // Live squad posts need level ground. Legacy rigs can run in floorless fixtures.
                if (player != null && CanMove != null && !Supported(at)) return false;
                return !Physics.CheckCapsule(low, high, .24f, scenery, QueryTriggerInteraction.Ignore);
            }
            if (Physics.CapsuleCast(low, high, .24f, delta.normalized, delta.magnitude + .025f,
                scenery, QueryTriggerInteraction.Ignore)) return false;
            if (NeedsSupport)
            {
                // CoverRoute can shorten several grid edges into a diagonal across a corner.
                // Check both sides of that shortcut. A vehicle cannot serve as floor.
                float distance = delta.magnitude;
                if (distance > 32) return false;
                int steps = (int)Math.Ceiling(distance / .4f);
                var side = new Vector3(-delta.z, 0, delta.x).normalized * .16f;
                for (int i = 1; i <= steps; i++)
                {
                    var point = at + delta * ((float)i / steps);
                    if (!Supported(point) || !Supported(point + side) || !Supported(point - side)) return false;
                }
            }
            return true;
        }

        float Move(float dt)
        {
            // Only the actual goal completes a move. Stationary actors need no route or physics probes.
            var at = Position;
            if (at.DistanceTo(tactics.Goal.WithY(at.Y)) <= CoverRoute.Arrival && ClearRoute(at, at))
            {
                tactics.Arrive();
                Speed = 0;
                return 0;
            }
            if (!tactics.TryWaypoint(at, dt, out var waypoint))
            {
                Speed = 0;
                return tactics.Scanning ? Scan(dt) : 0;
            }
            var delta = UnityAxes.ToUnity(waypoint) - transform.position;
            float distance = delta.magnitude;
            float turn = Turn(dt, delta);
            float limit = runSpeed;
            if (Decision == SwatDecision.Patrol) limit = Mathf.Min(limit, 1.25f);
            else if (tactics.Scanning && at.DistanceTo(tactics.Goal) <= 6)
                limit = Mathf.Min(limit, 1.5f);
            float desired = Mathf.Min(limit * tactics.MovementScale, Mathf.Sqrt(2 * 6 * distance));
            if (Vector3.Dot(transform.forward, delta.normalized) < .92f) desired = 0;
            float requestedSpeed = Mathf.MoveTowards(Speed, desired, dt * 8);
            float travel = Mathf.Min(distance, requestedSpeed * dt);
            // A sudden detour can leave less than one tick of travel before a corner.
            Speed = travel / dt;
            if (travel <= 0) return turn;
            // ClearRoute swept the complete waypoint leg, including the squad corridor.
            var landing = transform.position + delta.normalized * travel;
            if (NeedsSupport && !Supported(landing))
            {
                Speed = 0;
                return turn;
            }
            transform.position = landing;
            stepDistance += travel;
            float stride = Speed > 2.2f ? .99f : .68f;
            if (stepDistance >= stride)
            {
                stepDistance -= stride;
                Signal(Speed > 2.2f ? SwatCue.SprintStep : SwatCue.Step);
            }
            return turn;
        }

        Vector3 Eye => transform.position + Vector3.up * (1.62f - .51f * Crouch);

        float Scan(float dt)
        {
            const float degreesPerSecond = 65;
            transform.Rotate(0, degreesPerSecond * dt, 0);
            return degreesPerSecond;
        }

        // Production uses FixedUpdate. The Unity fixture can also advance this same logic alongside Physics.Simulate.
        public void Tick(float dt)
        {
            if (!(dt > 0) || !float.IsFinite(dt) || !enabled || !gameObject.activeInHierarchy || Body == null) return;
            bool suspended = !IsAlive || Body.Down || Body.Rising || Body.Staggered || player?.IsDowned == true;
            if (RequiresHit && Alert && !MayRespond) ClearAttackState();
            bool canLook = Alert || (!RequiresHit && AlertOnSight);
            Vec3? seen = null;
            // School participants use the same body without Bind. Leave navigation to their owner.
            if (canLook && observer && !suspended && observer.gameObject.activeInHierarchy)
            {
                seen = tactics.Look(UnityAxes.ToCore(Eye), UnityAxes.ToCore(transform.forward),
                    UnityAxes.ToCore(observer.position), sight, halfAngle);
            }
            if (observer && player?.IsDowned != true) tactics.Advance(dt, Position, seen, Body.Down, Body.Rising);
            // Body owns involuntary steps. A stagger also interrupts any pending burst.
            var lastKnown = HasLastKnown ? UnityAxes.ToUnity(LastKnown) : Eye;
            float turn = 0;
            if (observer && !suspended && tactics.HasGoal) turn = Move(dt);
            else
            {
                Speed = 0;
                var aimDirection = Vector3.ProjectOnPlane(lastKnown - transform.position, Vector3.up);
                if (!suspended && tactics.Aiming && aimDirection.sqrMagnitude > .24f * .24f)
                    turn = Turn(dt, aimDirection);
                else if (!suspended && tactics.Scanning) turn = Scan(dt);
            }
            if (Body.Down && !fallen)
            {
                Signal(SwatCue.Fall);
                if (IsAlive) GameEvents.Publish(new ActorKnockedDown(this));
                fallen = true;
            }
            if (!Body.Down && !Body.Rising && fallen)
            {
                Signal(SwatCue.Rise);
                GameEvents.Publish(new ActorGotUp(this));
                fallen = false;
            }
            if (tactics.CrouchWanted && !inCover) Signal(SwatCue.Cover);
            if (Peeking && !peeking && !suspended) Signal(SwatCue.Peek);
            inCover = tactics.CrouchWanted;
            peeking = Peeking && !suspended;
            Crouch = Body.Rising ? Body.RiseCrouch : Mathf.MoveTowards(Crouch, inCover ? 1 : 0, dt * 3.8f);
            Aim = Mathf.MoveTowards(Aim, !suspended && tactics.Aiming ? 1 : 0, dt * 5);
            var offset = lastKnown - Eye;
            float elevation = Mathf.Atan2(offset.y, new Vector2(offset.x, offset.z).magnitude) * Mathf.Rad2Deg;
            pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(elevation, -32, 32) * Aim, dt * 95);
            kick = Mathf.MoveTowards(kick, 0, dt * 22);
            float poseStep = dt;
#if KVARTAL_SCHOOL
            if (StationaryFixture && !Body.Staggered && !Body.Rising) poseStep = 0;
#endif
            if (Body.NeedsPose)
                Rig.Pose(poseStep, Body.Staggered ? Body.StepSpeed : Speed, turn, Crouch, Aim, pitch + kick + Body.SwayPitch);
            Body.Tick(dt);

            if (suspended || Body.Down || Body.Rising || Body.Staggered || shared == null || !seen.HasValue ||
                !tactics.RoundDue || Aim < .95f || Crouch > .1f) return;
            Vector3 muzzle = Rig.Muzzle.position;
            Vector3 goal = lastKnown - Vector3.up * .22f;
            // D04's light-hit reaction perturbs the actual shot. Keep this deterministic across resets.
            float error = 1 - Mathf.Clamp01(Body.AimFactor);
            float sign = (Replies & 1) == 0 ? 1 : -1;
            goal += (transform.right * sign + Vector3.up * .35f) * (error * .12f * (goal - muzzle).magnitude);
            bool aligned = Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(goal - muzzle, Vector3.up)) < 12;
            // Check the final lane after posing, including the receiver side of a protruding weapon.
            if (!aligned) return;
            bool clear = tactics.ClearShot(UnityAxes.ToCore(Eye), UnityAxes.ToCore(muzzle), UnityAxes.ToCore(goal)) &&
                !Physics.CheckSphere(muzzle, .02f, scenery, QueryTriggerInteraction.Ignore) &&
                (CanFire == null || CanFire(muzzle, goal));
            // A host callback can reset the station or withdraw permission on this very tick.
            if (RequiresHit && !MayRespond) { ClearAttackState(); return; }
            if (!isActiveAndEnabled || !ActiveTarget || Body.Down || Body.Rising || Body.Staggered ||
                !tactics.TryRound(true, clear)) return;
            shared.Fire(UnityAxes.ToCore(muzzle), UnityAxes.ToCore((goal - muzzle).normalized * 84), 1, 0, 12, "police", true);
            Replies++;
            kick = 2.2f;
            GameEvents.Publish(new SwatSound(SwatCue.Reply, UnityAxes.ToCore(muzzle)));
        }
    }
}
