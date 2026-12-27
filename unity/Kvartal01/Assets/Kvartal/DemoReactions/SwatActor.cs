using System;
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

        public SwatRig Rig { get; private set; }
        public SwatBody Body { get; private set; }
        public bool Alert => tactics.Alert;
        public bool AlertOnSight { get; set; } = true;
        public bool Peeking => tactics.Peeking;
        public bool GoingToCover => tactics.HasGoal;
        public float Crouch { get; private set; }
        public float Aim { get; private set; }
        public float Speed { get; private set; }
        public double Hp => tactics.Hp;
        public string Kind => tactics.Kind;
        public bool IsAlive => tactics.Alive;
        public Vec3 Position => UnityAxes.ToCore(transform.position);
        public int Replies { get; private set; }

        SwatTactics tactics = new SwatTactics();
        CoverRoute route;
        Transform observer, cover, start;
        Pose initial;
        BulletSimulator shared;
        PlayerHealth player;
        IDisposable hearingSubscription;
        Vector3 lastKnown;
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
            lastKnown = transform.position + transform.forward * 3;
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
        void OnDisable() => Unlisten();

        void Listen()
        {
            if (!enabled || !gameObject.activeInHierarchy || !observer || hearingSubscription != null) return;
            hearingSubscription = GameEvents.Subscribe<ShotFired>(shot => HearShot(shot.Origin, shot.Source));
            if (shared != null) shared.Discharged += HearShot;
        }

        void Unlisten()
        {
            if (hearingSubscription == null) return;
            hearingSubscription.Dispose();
            hearingSubscription = null;
            if (shared != null) shared.Discharged -= HearShot;
        }

        public void ResetActor()
        {
            Initialize();
            Unlisten();
            tactics = new SwatTactics();
            route?.Reset();
            transform.SetPositionAndRotation(start ? start.position : initial.position, start ? start.rotation : initial.rotation);
            lastKnown = transform.position + transform.forward * 3;
            Aim = Speed = Crouch = pitch = stepDistance = kick = 0;
            fallen = inCover = peeking = false;
            Replies = 0;
            Rig.ResetPose();
            Body.Reset();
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

        public void HearShot(Vec3 origin, string source)
        {
            if (!enabled || !gameObject.activeInHierarchy || !observer || !IsAlive || !origin.IsFinite ||
                source == "police" || source == "swat" || Position.DistanceTo(origin) > hearing) return;
            Notice(UnityAxes.ToUnity(origin));
        }

        void Notice(Vector3 point)
        {
            if (!IsAlive) return;
            lastKnown = point;
            if (Alert || !cover) return;
            tactics.AlertAt(UnityAxes.ToCore(cover.position));
            Signal(SwatCue.Alert);
        }

        bool Contact(BulletHitInfo info)
        {
            info.IsTarget = IsAlive;
            info.Killed = tactics.Damage(info.Damage, info.Zone);
            tactics.Interrupt();
            if (IsAlive) Notice(UnityAxes.ToUnity(info.Position - info.Velocity.Normalized() * 3));
            GameEvents.Publish(new ActorHit(this, info));
            GameEvents.Publish(new SwatSound(SwatCue.Hit, info.Position, Body.LastSurface));
            if (info.Killed) GameEvents.Publish(new ActorDied(this));
            return info.Killed;
        }

        public void TakeDamage(in DamageInfo damage)
        {
            if (!tactics.Damage(damage.Amount, damage.Zone))
            {
                if (damage.Amount > 0 && damage.HasOrigin) Notice(UnityAxes.ToUnity(damage.Origin));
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

        bool ClearRoute(Vec3 from, Vec3 to)
        {
            var at = UnityAxes.ToUnity(from);
            var low = at + Vector3.up * .32f;
            var high = at + Vector3.up * 1.52f;
            var delta = UnityAxes.ToUnity(to - from);
            if (from == to)
                return !Physics.CheckCapsule(low, high, .24f, scenery, QueryTriggerInteraction.Ignore);
            return !Physics.CapsuleCast(low, high, .24f, delta.normalized, delta.magnitude + .025f,
                scenery, QueryTriggerInteraction.Ignore);
        }

        float MoveToCover(float dt)
        {
            // Only the actual goal completes a move. Stationary actors need no route or physics probes.
            var at = Position;
            if (at.DistanceTo(tactics.Goal.WithY(at.Y)) <= CoverRoute.Arrival)
            {
                tactics.Arrive();
                Speed = 0;
                return 0;
            }
            route ??= new CoverRoute(ClearRoute);
            if (!route.TryWaypoint(at, tactics.Goal, dt, out var waypoint))
            {
                Speed = 0;
                return 0;
            }
            var delta = UnityAxes.ToUnity(waypoint) - transform.position;
            float distance = delta.magnitude;
            float turn = Turn(dt, delta);
            float desired = Mathf.Min(runSpeed, Mathf.Sqrt(2 * 6 * distance));
            if (Vector3.Dot(transform.forward, delta.normalized) < .92f) desired = 0;
            float requestedSpeed = Mathf.MoveTowards(Speed, desired, dt * 8);
            float travel = Mathf.Min(distance, requestedSpeed * dt);
            // A sudden detour can leave less than one tick of travel before a corner.
            Speed = travel / dt;
            if (travel <= 0) return turn;
            transform.position += delta.normalized * travel;
            stepDistance += travel;
            float stride = Speed > 2.2f ? .99f : .68f;
            if (stepDistance >= stride)
            {
                stepDistance -= stride;
                Signal(Speed > 2.2f ? SwatCue.SprintStep : SwatCue.Step);
            }
            return turn;
        }

        // Production uses FixedUpdate. The Unity fixture can also advance this same logic alongside Physics.Simulate.
        public void Tick(float dt)
        {
            if (dt <= 0 || !enabled || !gameObject.activeInHierarchy || Body == null) return;
            var standingEye = transform.position + Vector3.up * 1.62f;
            var eye = standingEye - Vector3.up * (.51f * Crouch);
            var target = observer ? observer.position : lastKnown;
            var ray = target - eye;
            bool available = observer && observer.gameObject.activeInHierarchy && player?.IsDowned != true;
            bool inView = available && IsAlive && !Body.Down && !Body.Rising && ray.sqrMagnitude <= sight * sight
                && Vector3.Angle(transform.forward, ray) <= halfAngle;
            bool visible = inView && Clear(eye, target);
            if (visible && (AlertOnSight || Alert)) Notice(target);
            tactics.Position = Position;
            // PoliceAI schedules a burst while still crouched. Only track a seen position.
            // A scheduled burst must pass the real eye and muzzle checks once upright.
            bool canPeek = visible || (inView && Crouch > 0 && Clear(standingEye, target));
            if (!Body.Staggered) tactics.Advance(dt, UnityAxes.ToCore(lastKnown), canPeek, Body.Down, Body.Rising);

            bool suspended = !IsAlive || Body.Down || Body.Rising || Body.Staggered;
            float turn = 0;
            if (!suspended && GoingToCover) turn = MoveToCover(dt);
            else
            {
                Speed = 0;
                // Hold the cover heading until a peek calls for aim. Ignore a target inside the body.
                var aimDirection = Vector3.ProjectOnPlane(lastKnown - transform.position, Vector3.up);
                if (!suspended && tactics.Aiming && aimDirection.sqrMagnitude > .24f * .24f)
                    turn = Turn(dt, aimDirection);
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
            var offset = lastKnown - eye;
            float elevation = Mathf.Atan2(offset.y, new Vector2(offset.x, offset.z).magnitude) * Mathf.Rad2Deg;
            pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(elevation, -32, 32) * Aim, dt * 95);
            kick = Mathf.MoveTowards(kick, 0, dt * 22);
            if (Body.NeedsPose) Rig.Pose(dt, Body.Staggered ? Body.StepSpeed : Speed, turn, Crouch, Aim, pitch + kick + Body.SwayPitch);
            Body.Tick(dt);

            if (suspended || shared == null || !Peeking || Aim < .95f || Crouch > .1f) return;
            Vector3 muzzle = Rig.Muzzle.position;
            Vector3 goal = target - Vector3.up * .22f;
            // D04's light-hit reaction perturbs the actual shot. Keep this deterministic across resets.
            float error = 1 - Mathf.Clamp01(Body.AimFactor);
            float sign = (Replies & 1) == 0 ? 1 : -1;
            goal += (transform.right * sign + Vector3.up * .35f) * (error * .12f * (goal - muzzle).magnitude);
            bool aligned = Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(goal - muzzle, Vector3.up)) < 12;
            // Keep the receiver side of cover solid even when a long model protrudes through it.
            bool clear = visible && Clear(eye, muzzle) && Clear(muzzle, goal) &&
                !Physics.CheckSphere(muzzle, .02f, scenery, QueryTriggerInteraction.Ignore);
            if (!tactics.TryRound(aligned, clear)) return;
            shared.Fire(UnityAxes.ToCore(muzzle), UnityAxes.ToCore((goal - muzzle).normalized * 84), 1, 0, 12, "police", true);
            Replies++;
            kick = 2.2f;
            GameEvents.Publish(new SwatSound(SwatCue.Reply, UnityAxes.ToCore(muzzle)));
        }
    }
}
