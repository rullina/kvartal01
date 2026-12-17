using System;
using Kvartal.Contracts;
using Kvartal.School.Fracture;
using UnityEngine;

namespace Kvartal.School.Destruction.UnityAdapters
{
    /// <summary>
    /// Unity-адаптер оконного стекла <see cref="GlassPane"/> (U-23):
    /// реализует <see cref="IBulletTarget"/> и стыкуется с <see cref="IFractureProvider"/> (материал <c>glass_window</c>).
    /// В профиле <c>parity</c> (или без провайдера) бьётся с одного попадания; в профиле <c>staged</c>
    /// проходит через промежуточные стадии трещин до окончательного разрушения.
    /// </summary>
    public sealed class UnityGlassPaneBehaviour : MonoBehaviour, IBulletTarget, ISurface
    {
        public GameObject paneVisual;
        public Collider paneCollider;

        public GlassPane Pane { get; private set; }
        public IFractureProvider FractureProvider { get; set; }
        public IDestructionEffectsSink Effects { get; set; }

        public double Hp { get; private set; } = 1.0;
        public string CurrentStageId { get; private set; } = "intact";
        public bool Broken => Pane != null && Pane.Broken;
        public string SurfaceMeta => "glass";
        public bool IsVehicle => false;

        public event Action<string> StageChanged;

        public void Bind(GlassPane pane, IFractureProvider fractureProvider = null, IDestructionEffectsSink effects = null)
        {
            Pane = pane ?? throw new ArgumentNullException(nameof(pane));
            FractureProvider = fractureProvider;
            Effects = effects;
            Hp = Pane.Broken ? 0.0 : 1.0;
            CurrentStageId = Pane.Broken ? "broken" : "intact";

            gameObject.layer = DestructionAxes.WorldLayer;
            transform.position = DestructionAxes.ToUnity(Pane.Position);
            transform.rotation = DestructionAxes.BasisToUnity(Pane.Basis);

            ApplyBrokenVisualState(Pane.Broken);
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (Pane == null || info == null) return false;
            if (Pane.Broken) return true;

            Vec3 pos = DestructionAxes.FromContracts(info.Position);
            Vec3 vel = DestructionAxes.FromContracts(info.Velocity);

            if (FractureProvider != null && FractureProvider.Supports(DestructionAxes.GlassWindowMaterialId))
            {
                var req = new FractureRequest
                {
                    MaterialId = DestructionAxes.GlassWindowMaterialId,
                    Cause = FractureCause.Bullet,
                    Hp = Hp,
                    Source = info.Source ?? "",
                    Damage = info.Damage > 0.0 ? info.Damage : double.NaN,
                    Position = DestructionAxes.ToNum(Pane.Position),
                    Size = new System.Numerics.Vector3(Pane.Size.X, Pane.Size.Y, 0.02f),
                    HitPoint = DestructionAxes.ToNum(pos),
                    Direction = DestructionAxes.ToNum(vel.Normalized()),
                    Seed = 4099,
                };
                FractureResult fres = FractureProvider.Apply(req);
                Hp = fres.Hp;
                if (fres.StageChanged && !string.IsNullOrEmpty(fres.StageId))
                {
                    CurrentStageId = fres.StageId;
                    StageChanged?.Invoke(CurrentStageId);
                }
                DispatchEvents(fres);
                if (!fres.Destroyed) return true;
            }

            if (Pane.BulletHit(vel, out GlassShatter shatter))
            {
                EmitShatter(shatter, playFallbackSound: FractureProvider == null);
            }
            return true;
        }

        public GlassShatter Shatter(Vec3 godotPush)
        {
            if (Pane == null || Pane.Broken) return null;
            Hp = 0.0;
            CurrentStageId = "broken";
            GlassShatter shatter = Pane.Shatter(godotPush);
            EmitShatter(shatter, playFallbackSound: true);
            return shatter;
        }

        /// <summary>Вызывается координатором <see cref="UnitySchoolDestructionCoordinator"/> после пакетного <see cref="BlastField"/>.</summary>
        internal void ApplyExternalShatter(GlassShatter shatter)
        {
            Hp = 0.0;
            CurrentStageId = "broken";
            EmitShatter(shatter, playFallbackSound: true);
        }

        void EmitShatter(GlassShatter shatter, bool playFallbackSound)
        {
            ApplyBrokenVisualState(true);
            if (shatter == null || Effects == null) return;

            Vector3 at = DestructionAxes.ToUnity(Pane.Position);
            var tris = new Vector3[shatter.FloorTriangles.Count];
            for (int i = 0; i < tris.Length; i++)
            {
                tris[i] = DestructionAxes.ToUnity(shatter.FloorTriangles[i]);
            }
            Effects.SpawnGlassShatter(at, shatter, tris);
            if (playFallbackSound)
            {
                Effects.PlaySound("glass", -4f, at);
            }
        }

        void ApplyBrokenVisualState(bool broken)
        {
            if (paneVisual != null) paneVisual.SetActive(!broken);
            if (paneCollider != null) paneCollider.enabled = !broken;
        }

        void DispatchEvents(FractureResult res)
        {
            if (res == null || Effects == null) return;
            for (int i = 0; i < res.Events.Count; i++)
            {
                FractureEvent ev = res.Events[i];
                Vector3 at = DestructionAxes.ToUnity(ev.At);
                if (ev.Kind == "sound") Effects.PlaySound(ev.Name, (float)ev.Db, at);
                else Effects.EmitFractureEvent(ev, at);
            }
        }
    }
}
