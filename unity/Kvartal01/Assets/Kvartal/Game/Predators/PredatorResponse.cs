using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Game.Predators
{
    public enum AnimalBodyPhase { Idle, Recoil, Knockdown, Rising, Dead, Unavailable }

    // A notification after damage was accepted. Never debit HP or start bleeding here.
    internal readonly struct PredatorStrike
    {
        internal readonly Vector3 Point, Direction;
        internal readonly IBulletCollider Contact;
        internal readonly float Loss;
        internal readonly bool Head, Car, Killed;

        PredatorStrike(Vector3 point, Vector3 direction, double loss, bool head, bool car, bool killed,
            IBulletCollider contact = null)
        {
            Contact = contact;
            Point = point;
            Direction = direction;
            Loss = (float)Math.Min(90, loss);
            Head = head;
            Car = car;
            Killed = killed;
        }

        internal static bool Weapon(BulletHitInfo hit, IBulletTarget owner, out PredatorStrike strike)
        {
            strike = default;
            // HitLanded follows BulletHit. Neither Discharged nor a string on generic damage proves contact.
            if (owner == null || hit == null || !hit.IsTarget ||
                !(hit.Source is "rifle" or "mg" or "knife" or "arrow" or "bolt") ||
                !ReferenceEquals(hit.Collider?.Target, owner) ||
                !hit.Position.IsFinite || !hit.Velocity.IsFinite ||
                !(hit.Damage > 0) || double.IsInfinity(hit.Damage)) return false;
            bool head = hit.Zone == "head";
            strike = new PredatorStrike(UnityAxes.ToUnity(hit.Position), UnityAxes.ToUnity(hit.Velocity),
                head ? 2 * hit.Damage : hit.Damage, head, false, hit.Killed, hit.Collider);
            return true;
        }

        internal static bool Vehicle(in DamageInfo damage, Vector3 point, Vector3 direction, bool killed,
            out PredatorStrike strike)
        {
            strike = default;
            // PredatorLife.CarDamage already coalesces head/torso and repeated chassis contact.
            if (damage.Kind != DamageKind.Collision || damage.Source != "vehicle" || !damage.HasOrigin ||
                !(damage.Amount > 0) || double.IsInfinity(damage.Amount)) return false;
            strike = new PredatorStrike(point, direction, damage.Amount, damage.Zone == "head", true, killed);
            return true;
        }
    }

    // One owner, one world. Fixed steps only while a hit drives the body.
    public sealed class PredatorResponse : IDisposable
    {
        readonly bool wolf;
        readonly float maxHp;
        readonly Func<QuadrupedSolver, bool> seedObstacles;
        readonly Func<IBulletCollider, int> identifyLeg;
        QuadrupedSolver body;
        float accumulator, elapsed, settled, rise, injury;
        bool heavy;
        public QuadrupedBackend Backend { get; private set; }
        public AnimalBodyPhase Phase { get; private set; }
        public bool Provoked { get; private set; }
        public bool HasBody => body != null;
        public string Failure { get; private set; }
        public int Impacts { get; private set; }
        public int Steps { get; private set; }
        public int Recoveries { get; private set; }
        public int LastPart { get; private set; } = -1;
        public int InjuredLeg { get; private set; } = -1;
        public float Injury => injury;
        public float SpeedFactor => (1f - .45f * injury) * (InjuredLeg >= 0 ? .78f : 1f);
        internal float Weight => Phase == AnimalBodyPhase.Rising ? 1f - rise : 1f;
        internal QuadrupedSolver Body => body;
        internal Quaternion InitialTorso { get; private set; }
        internal Quaternion InitialHead { get; private set; }

        internal PredatorResponse(bool wolf, QuadrupedBackend backend, double maxHp,
            Func<QuadrupedSolver, bool> seedObstacles = null, Func<IBulletCollider, int> identifyLeg = null)
        {
            this.seedObstacles = seedObstacles;
            this.identifyLeg = identifyLeg;
            this.wolf = wolf;
            this.maxHp = (float)maxHp;
            Backend = backend;
        }

        internal void Select(QuadrupedBackend backend)
        {
            Reset();
            Backend = backend;
        }

        static bool Valid(Vector3 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        internal bool Impact(bool enabled, in PredatorStrike strike, Vector3 feet, Quaternion heading, bool allowResponse=true)
        {
            if (!enabled || Phase == AnimalBodyPhase.Dead || !(strike.Loss > 0) ||
                !Valid(strike.Point) || !Valid(strike.Direction) || !Valid(feet)) return false;
            float length = strike.Direction.magnitude;
            if (!(length > .00001f) || float.IsInfinity(length)) return false;
            if (strike.Killed) Provoked = false;
            else if (!strike.Car) Provoked = allowResponse;
            if (Phase == AnimalBodyPhase.Unavailable) return false;
            if (body == null)
            {
                if (!QuadrupedSolver.TryCreate(Backend, wolf, feet, heading, out body, out string error))
                    return Fail(error);
                if (seedObstacles != null && !seedObstacles(body)) return Fail(body.Error);
                InitialTorso = body.Rotation(0);
                InitialHead = body.Rotation(1);
            }
            // The car impulse uses the accepted closing-speed damage, not chassis speed parallel to a door.
            float severity = Math.Min(1f, strike.Loss / maxHp);
            float impulse = strike.Car ? Math.Min(94f, 16f + strike.Loss * 1.45f) :
                Math.Min(43f, 4f + strike.Loss * .61f);
            Vector3 contact = body.Feet + (strike.Point - feet);
            int leg = strike.Contact == null ? -1 : identifyLeg?.Invoke(strike.Contact) ?? -1;
            if (!body.TryImpulse(contact, strike.Direction * (impulse / length), leg)) return Fail(body.Error);
            LastPart = body.LastPart;
            if (LastPart >= 2) InjuredLeg = (LastPart - 2) / 3;
            injury = Math.Min(1f, injury + severity);
            heavy = heavy || strike.Killed || severity >= (strike.Head ? .28f : .43f) ||
                (strike.Car && strike.Loss >= 12f);
            Phase = strike.Killed ? AnimalBodyPhase.Dead :
                heavy ? AnimalBodyPhase.Knockdown : AnimalBodyPhase.Recoil;
            elapsed = rise = settled = 0;
            Impacts++;
            return true;
        }

        // The scene callback sweeps the displacement and rechecks standing space, including during the rise.
        internal void Tick(float dt, bool dead, Func<Vector3, bool> moveAndCheck)
        {
            if (dead)
            {
                Provoked = false;
                if (body != null && Phase != AnimalBodyPhase.Dead)
                {
                    Phase = AnimalBodyPhase.Dead;
                    elapsed = rise = 0;
                }
            }
            if (body == null || !(dt > 0) || float.IsInfinity(dt)) return;
            const float step = QuadrupedSolver.Dt;
            accumulator += Math.Min(.1f, dt);
            while (accumulator >= step && body != null)
            {
                accumulator -= step;
                if (Phase == AnimalBodyPhase.Rising)
                {
                    if (!moveAndCheck(Vector3.zero))
                    {
                        Phase = AnimalBodyPhase.Knockdown;
                        heavy = true;
                        rise = settled = 0;
                        continue;
                    }
                    rise = Math.Min(1f, rise + step / (heavy ? .54f : .16f));
                    if (rise >= 1)
                    {
                        if (heavy) Recoveries++;
                        Finish();
                    }
                    continue;
                }
                if (Phase == AnimalBodyPhase.Dead && elapsed >= 2.5f) continue;
                Vector3 before = body.Feet;
                Vector3 torso = body.Position(0);
                if (!body.TryStep()) { Fail(body.Error); return; }
                Steps++;
                elapsed += step;
                Vector3 travel = body.Feet - before;
                if (!Valid(travel) || travel.sqrMagnitude > 1f)
                {
                    Fail("Native displacement exceeded one metre per fixed step.");
                    return;
                }
                bool clear = moveAndCheck(travel);
                if (Phase == AnimalBodyPhase.Dead) continue;
                if (Phase == AnimalBodyPhase.Recoil)
                {
                    if (elapsed >= .083f && clear) Phase = AnimalBodyPhase.Rising;
                    else if (elapsed > .18f) { heavy = true; Phase = AnimalBodyPhase.Knockdown; }
                    continue;
                }
                bool stable = (body.Position(0) - torso).sqrMagnitude < .0001f;
                settled = body.Supported && clear && stable ? settled + step : 0;
                if (elapsed >= (wolf ? 1.12f : .94f) && settled >= .18f)
                    Phase = AnimalBodyPhase.Rising;
            }
        }

        bool Fail(string message)
        {
            Finish();
            Phase = AnimalBodyPhase.Unavailable;
            Failure = string.IsNullOrEmpty(message) ? "Native quadruped unavailable." : message;
            return false;
        }

        void Finish()
        {
            body?.Dispose();
            body = null;
            accumulator = elapsed = rise = settled = 0;
            heavy = false;
            Phase = AnimalBodyPhase.Idle;
        }

        // Changing Y never erases physical momentum, health loss or a current wound.
        internal void Disengage() => Provoked = false;

        internal void StopBody()
        {
            Provoked = false;
            if (Phase != AnimalBodyPhase.Unavailable) Finish();
        }

        internal void Reset()
        {
            Finish();
            Provoked = false;
            Failure = null;
            injury = 0;
            Impacts = Steps = Recoveries = 0;
            LastPart = InjuredLeg = -1;
        }

        public void Dispose() => Reset();
    }
}
