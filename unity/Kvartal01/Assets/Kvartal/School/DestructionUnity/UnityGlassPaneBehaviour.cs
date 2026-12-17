using System;
using Kvartal.Contracts;
using Kvartal.School.Fracture;
using UnityEngine;

namespace Kvartal.School.Destruction.UnityAdapters
{
    /// <summary>
    /// Unity-адаптер оконного стекла <see cref="GlassPane"/> (U-23):
    /// реализует <see cref="IBulletTarget"/> и стыкуется с <see cref="IFractureProvider"/> (материал <c>glass_window</c>).
    /// Разбивает стекло при первом попадании и запрашивает у провайдера эффекты разрушения.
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
            CurrentStageId = Pane.Broken ? "shattered" : "intact";

            gameObject.layer = DestructionAxes.WorldLayer;
            transform.position = DestructionAxes.ToUnity(Pane.Position);
            transform.rotation = DestructionAxes.BasisToUnity(Pane.Basis);

            ApplyBrokenVisualState(Pane.Broken);
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (Pane == null || info == null) return false;
            if (Pane.Broken) return true;

            Vec3 vel = DestructionAxes.FromContracts(info.Velocity);

            FractureResult fracture = null;
            if (FractureProvider != null && FractureProvider.Supports(DestructionAxes.GlassWindowMaterialId))
            {
                var req = new FractureRequest
                {
                    MaterialId = DestructionAxes.GlassWindowMaterialId,
                    Cause = FractureCause.Bullet,
                    Hp = Hp,
                    Source = info.Source ?? "",
                    Position = DestructionAxes.ToNum(Pane.Position),
                    Size = new System.Numerics.Vector3(Pane.Size.X, Pane.Size.Y, 0.02f),
                    HitPoint = DestructionAxes.ToNum(DestructionAxes.FromContracts(info.Position)),
                    Direction = DestructionAxes.ToNum(vel.Normalized()),
                    Seed = 4099,
                };
                fracture = FractureProvider.Apply(req);
            }

            if (Pane.BulletHit(vel, out GlassShatter shatter))
            {
                bool providerShattered = fracture != null && fracture.Destroyed;
                bool playFallbackSound = !providerShattered || !fracture.Events.Exists(ev => ev.Kind == "sound");
                ApplyShatter(shatter, playFallbackSound);
                if (providerShattered) DispatchEvents(fracture);
            }
            return true;
        }

        public GlassShatter Shatter(Vec3 godotPush)
        {
            if (Pane == null || Pane.Broken) return null;
            GlassShatter shatter = Pane.Shatter(godotPush);
            ApplyShatter(shatter, playFallbackSound: true);
            return shatter;
        }

        /// <summary>Вызывается координатором <see cref="UnitySchoolDestructionCoordinator"/> после пакетного <see cref="BlastField"/>.</summary>
        internal void ApplyExternalShatter(GlassShatter shatter)
            => ApplyShatter(shatter, playFallbackSound: true);

        void ApplyShatter(GlassShatter shatter, bool playFallbackSound)
        {
            Hp = 0.0;
            CurrentStageId = "shattered";
            ApplyBrokenVisualState(true);
            StageChanged?.Invoke(CurrentStageId);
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
