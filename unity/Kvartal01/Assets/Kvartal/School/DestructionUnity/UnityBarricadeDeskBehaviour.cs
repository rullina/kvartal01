using System;
using Kvartal.Contracts;
using Kvartal.School.Fracture;
using UnityEngine;

namespace Kvartal.School.Destruction.UnityAdapters
{
    /// <summary>
    /// Unity-адаптер парты-баррикады <see cref="BarricadeDesk"/> (U-23):
    /// принимает пули через <see cref="IBulletTarget"/>, передаёт импульс в <see cref="Rigidbody"/>,
    /// спавнит щепки и 6 досок при поломке, а при подключённом <see cref="IFractureProvider"/>
    /// пробрасывает промежуточные стадии/звуки мебели (<c>barricade_desk</c>).
    /// </summary>
    public sealed class UnityBarricadeDeskBehaviour : MonoBehaviour, IBulletTarget, ISurface
    {
        public Rigidbody body;
        public Collider deskCollider;
        public GameObject visualRoot;

        public BarricadeDesk Desk { get; private set; }
        public UnityDebrisManager DebrisManager { get; set; }
        public IDestructionEffectsSink Effects { get; set; }
        public IFractureProvider FractureProvider { get; set; }

        public bool IsCover => Desk != null && Desk.IsCover;
        public bool Broken => Desk != null && Desk.Broken;
        public string SurfaceMeta => "wood";
        public bool IsVehicle => false;
        public string CurrentStageId { get; private set; } = "intact";

        public void Bind(BarricadeDesk desk, UnityDebrisManager debrisManager = null, IDestructionEffectsSink effects = null, IFractureProvider fractureProvider = null)
        {
            Desk = desk ?? throw new ArgumentNullException(nameof(desk));
            DebrisManager = debrisManager;
            Effects = effects;
            FractureProvider = fractureProvider;
            CurrentStageId = Desk.Broken ? "broken" : "intact";

            gameObject.layer = DestructionAxes.WorldLayer;
            transform.position = DestructionAxes.ToUnity(Desk.Position);
            if (body != null) body.mass = BarricadeDesk.Mass;
            ApplyBrokenState(Desk.Broken);
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (Desk == null || info == null) return false;
            if (Desk.Broken) return false;

            Vec3 pos = DestructionAxes.FromContracts(info.Position);
            Vec3 vel = DestructionAxes.FromContracts(info.Velocity);
            float dmg = info.Damage > 0.0 ? (float)info.Damage : BarricadeDesk.DefaultDamage;

            double hpBeforeRatio = Math.Max(0.0, Desk.Hp / BarricadeDesk.MaxHp);
            BarricadeHit hit = Desk.BulletHit(pos, vel, dmg);
            if (!hit.Handled) return false;

            if (FractureProvider != null && FractureProvider.Supports(DestructionAxes.FurnitureMaterialId))
            {
                var req = new FractureRequest
                {
                    MaterialId = DestructionAxes.FurnitureMaterialId,
                    ItemId = DestructionAxes.BarricadeItemId,
                    Cause = FractureCause.Bullet,
                    Hp = hpBeforeRatio,
                    Source = info.Source ?? "",
                    Damage = dmg,
                    Position = DestructionAxes.ToNum(Desk.Position),
                    HitPoint = DestructionAxes.ToNum(pos),
                    Direction = DestructionAxes.ToNum(vel.Normalized()),
                    Seed = 1337,
                };
                FractureResult fres = FractureProvider.Apply(req);
                if (!string.IsNullOrEmpty(fres.StageId)) CurrentStageId = fres.StageId;
                if (Effects != null)
                {
                    for (int i = 0; i < fres.Events.Count; i++)
                    {
                        FractureEvent ev = fres.Events[i];
                        Vector3 at = DestructionAxes.ToUnity(ev.At);
                        if (ev.Kind == "sound") Effects.PlaySound(ev.Name, (float)ev.Db, at);
                        else Effects.EmitFractureEvent(ev, at);
                    }
                }
            }
            else if (Effects != null)
            {
                Vector3 at = DestructionAxes.ToUnity(hit.SplinterAt);
                Effects.PlaySound(hit.Broke ? "stone" : "fence", hit.Broke ? -2f : -10f, at);
            }

            Effects?.SpawnSplinters(DestructionAxes.ToUnity(hit.SplinterAt), hit.Splinters);

            if (body != null && !hit.Broke)
            {
                body.AddForceAtPosition(
                    DestructionAxes.ToUnity(hit.Impulse),
                    DestructionAxes.ToUnity(Desk.Position + hit.ImpulseAt),
                    ForceMode.Impulse);
            }

            if (hit.Broke)
            {
                CurrentStageId = "broken";
                ApplyBrokenState(true);
                if (DebrisManager != null)
                {
                    for (int i = 0; i < hit.Boards.Count; i++)
                    {
                        DebrisManager.SpawnBoard(hit.Boards[i]);
                    }
                }
            }

            return true;
        }

        void ApplyBrokenState(bool broken)
        {
            if (visualRoot != null) visualRoot.SetActive(!broken);
            if (deskCollider != null) deskCollider.enabled = !broken;
        }
    }
}
