using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Game.Injuries;
using UnityEngine;

namespace Kvartal.Game.PredatorDamage
{
    public readonly struct PredatorImpact
    {
        public readonly DamageInfo Damage;
        public readonly Vector3 Point, Direction;
        public readonly Transform Anchor;
        public readonly bool Killed;

        internal PredatorImpact(DamageInfo damage, Vector3 point, Vector3 direction, Transform anchor, bool killed)
        {
            Damage = damage;
            Point = point;
            Direction = direction;
            Anchor = anchor;
            Killed = killed;
        }
    }

    [DisallowMultipleComponent]
    public sealed class PredatorHealth : MonoBehaviour, IBulletTarget, IDamageable
    {
        static readonly int Cover = 1 | CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle);
        PredatorLife life;
        PredatorHitbox bodyBox, headBox;
        CharacterController walker;
        PlayerHealth player;
        WoundTarget wound;
        double hitUntil;
        bool active;

        public Transform Torso { get; private set; }
        public Transform Head { get; private set; }
        public double Hp => life.Hp;
        public bool IsDead => life.IsDead;
        public bool IsAlive => !IsDead;
        public float Hit01 => Mathf.Clamp01((float)((hitUntil - Time.timeAsDouble) / .32));
        public event Action<PredatorImpact> Hit;

        public bool Active
        {
            get => active;
            set
            {
                if (active == value) return;
                active = value;
                RefreshBoxes();
            }
        }

        internal bool CanReceive => active && isActiveAndEnabled && IsAlive && Time.timeScale > 0 &&
            !player.IsDowned && (!Application.isPlaying || ReplayWindow.Focused);

        public static PredatorHealth Install(Transform root, bool wolf, Transform torso, Transform head,
            Transform playerFeet, PlayerHealth health)
        {
            if (!root || !torso || !head || !torso.IsChildOf(root) || !head.IsChildOf(root))
                throw new ArgumentException("Animal anchors must belong to the encounter root.");
            if (!playerFeet || !playerFeet.TryGetComponent(out CharacterController controller) || health == null)
                throw new ArgumentException("Use Range.Feet and Range.Health.");
            if (root.GetComponent<PredatorHealth>())
                throw new InvalidOperationException("Reset the existing animal instead of installing twice.");

            var target = root.gameObject.AddComponent<PredatorHealth>();
            target.life = new PredatorLife(wolf);
            target.Torso = torso;
            target.Head = head;
            target.walker = controller;
            target.player = health;
            float scale = wolf ? 1 : .82f;
            target.bodyBox = PredatorHitbox.Attach(target, torso, false, scale);
            target.headBox = PredatorHitbox.Attach(target, head, true, scale);
            target.Active = true;
            return target;
        }

        public void BindWounds(WoundSystem wounds)
        {
            if (wound != null) throw new InvalidOperationException("Animal wounds already registered.");
            wound = wounds.RegisterAnimal(transform, () => IsAlive, Bleed, () => CanReceive);
        }

        void Start()
        {
            if (wound == null) Debug.LogError("Call BindWounds on both predators after encounter installation.", this);
        }

        void OnDestroy() => wound?.Dispose();

        public void ResetLife()
        {
            life.Reset();
            hitUntil = 0;
            RefreshBoxes();
            wound?.Reset();
        }

        void RefreshBoxes()
        {
            bodyBox.Show(active && IsAlive);
            headBox.Show(active && IsAlive);
        }

        void Bleed(double amount)
        {
            if (CanReceive && life.Lose(amount) > 0 && IsDead) RefreshBoxes();
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (!CanReceive || info == null || !info.Position.IsFinite) return true;
            bool head = info.Collider is UnityBulletCollider hit && hit.Collider.transform == headBox.transform;
            string zone = head ? "head" : "torso";
            double loss = life.Weapon(info, zone);
            if (loss <= 0) return true;

            Vector3 velocity = UnityAxes.ToUnity(info.Velocity.IsFinite ? info.Velocity : Vec3.Zero);
            var kind = info.Source == "knife" ? DamageKind.Other : DamageKind.Bullet;
            Report(new DamageInfo(loss, kind, source: info.Source, zone: zone),
                UnityAxes.ToUnity(info.Position), velocity);
            return true;
        }

        internal void CarContact(PredatorHitbox box, Rigidbody car, Vector3 point, Vector3 velocity, float approach)
        {
            double amount = life.CarDamage(car, Time.fixedTimeAsDouble, approach);
            if (amount <= 0) return;
            string zone = box == headBox ? "head" : "torso";
            Apply(new DamageInfo(amount, DamageKind.Collision, UnityAxes.ToCore(car.worldCenterOfMass),
                "vehicle", zone), point, velocity);
        }

        public void TakeDamage(in DamageInfo damage)
        {
            if (!CanReceive) return;
            if (damage.Source == "bleeding")
            {
                Bleed(damage.Amount);
                return;
            }
            Vector3 point = damage.Zone == "head" ? Head.position : Torso.position;
            Apply(damage, point, damage.HasOrigin ? point - UnityAxes.ToUnity(damage.Origin) : Vector3.zero);
        }

        void Apply(in DamageInfo damage, Vector3 point, Vector3 direction)
        {
            double loss = life.Lose(damage.Amount);
            if (loss > 0)
                Report(new DamageInfo(loss, damage.Kind, damage.Origin, damage.Source, damage.Zone ?? "torso"),
                    point, direction);
        }

        void Report(in DamageInfo damage, Vector3 point, Vector3 direction)
        {
            hitUntil = Time.timeAsDouble + .32;
            if (IsDead) RefreshBoxes();
            var impact = new PredatorImpact(damage, point, direction.normalized,
                damage.Zone == "head" ? Head : Torso, IsDead);
            wound?.Hit(damage.Amount, point, damage.Zone);
            Hit?.Invoke(impact);
        }

        // Only D27 can authorize one attempt during the contact phase of a visible lunge.
        public bool TryBite(Vector3 jaw, bool eligible)
        {
            if (!eligible || !CanReceive || !walker || !walker.enabled || !walker.gameObject.activeInHierarchy)
                return false;

            Vector3 axis = walker.transform.TransformPoint(walker.center);
            float span = Mathf.Max(0, walker.height * .5f - walker.radius);
            axis.y = Mathf.Clamp(jaw.y, axis.y - span, axis.y + span);
            float reach = walker.radius + .17f;
            if (!((jaw - axis).sqrMagnitude <= reach * reach)) return false;

            // A jaw can animate past a thin wall. Check the path from inside the body too.
            bool clear = !Physics.Linecast(Torso.position, jaw, Cover, QueryTriggerInteraction.Ignore) &&
                !Physics.Linecast(jaw, axis, Cover, QueryTriggerInteraction.Ignore);
            return life.TryBite(player, UnityAxes.ToCore(Torso.position), Time.timeAsDouble, clear);
        }
    }
}
