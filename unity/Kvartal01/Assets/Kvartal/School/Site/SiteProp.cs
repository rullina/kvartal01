using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.School.Destruction.UnityAdapters;
using Kvartal.School.Fracture;
using UnityEngine;
using Num = System.Numerics.Vector3;

namespace Kvartal.School.Site
{
    public enum PropKind { Crate, Barrel, GasCylinder, FuelCan }

    /// <summary>
    /// A marked movable prop. Bullets and blasts push it. Crates splinter, fuel cans catch fire,
    /// gas cylinders leak and explode.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class SiteProp : MonoBehaviour, IBulletTarget
    {
        public const float FuseSeconds = 1.2f;
        public PropKind kind;
        /// <summary>Hits a crate takes before it splinters.</summary>
        public int toughness = 4;

        public Rigidbody Body => GetComponent<Rigidbody>();
        public bool Spent { get; private set; }
        public bool Leaking => fuse > 0f;

        DestructionSite site;
        float fuse;

        public void Build(DestructionSite owner) => site = owner;

        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null || !site) return false;
            Vector3 push = UnityAxes.ToUnity(info.Velocity).normalized;
            var body = Body;
            if (!body.isKinematic)
                body.AddForceAtPosition(push * 5f, UnityAxes.ToUnity(info.Position), ForceMode.Impulse);
            if (Spent) return false;
            switch (kind)
            {
                case PropKind.Crate:
                    if (--toughness <= 0) Splinter(push);
                    break;
                case PropKind.GasCylinder:
                    if (fuse <= 0f) fuse = FuseSeconds;
                    break;
                case PropKind.FuelCan:
                    Spent = true;
                    site.Fire.Spill(transform.position);
                    break;
            }
            return false; // Keep bullet holes, sparks and surface audio.
        }

        /// <summary>A nearby blast sets off other cylinders and cans.</summary>
        internal void Shocked(Vector3 at, float power)
        {
            if (Spent || !gameObject.activeInHierarchy) return;
            float distance = Vector3.Distance(at, transform.position);
            if (distance > power * 3f) return;
            if (kind == PropKind.GasCylinder && fuse <= 0f) fuse = .25f + distance * .08f;
            else if (kind == PropKind.FuelCan)
            {
                Spent = true;
                site.Fire.Spill(transform.position);
            }
            else if (kind == PropKind.Crate && distance < power * 1.6f)
                Splinter((transform.position - at).normalized);
        }

        void Update() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            if (Spent || fuse <= 0f || dt <= 0f) return;
            fuse -= dt;
            Vector3 valve = transform.position + transform.up * .55f;
            site.Effects.Jet(valve, transform.up);
            if (fuse > 0f) return;
            Spent = true;
            Vector3 centre = transform.position;
            gameObject.SetActive(false);
            site.Explode(centre, 1.2f);
        }

        void Splinter(Vector3 push)
        {
            Spent = true;
            var pieces = new System.Collections.Generic.List<FracturePiece>();
            Vector3 size = transform.lossyScale * .5f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 offset = new Vector3((i % 2 - .5f) * size.x, (i / 2 - 1) * size.y * .6f, (i % 3 - 1) * size.z * .5f);
                Vector3 at = transform.position + offset, speed = push * 1.5f + offset * 4f + Vector3.up;
                pieces.Add(new FracturePiece
                {
                    Name = "Splinter",
                    Center = new Num(at.x, at.y, -at.z),
                    Size = new Num(size.x * 1.6f, size.y * .25f, size.z * .35f),
                    Velocity = new Num(speed.x, speed.y, -speed.z),
                    AngularVelocity = new Num(i - 3, 3 - i % 4, i % 3),
                    Mass = 1.0,
                    Lifetime = 25.0
                });
            }
            site.Effects.SpawnSplinters(transform.position, 24);
            gameObject.SetActive(false);
            site.Debris.SpawnFracturePieces(pieces);
        }
    }
}
