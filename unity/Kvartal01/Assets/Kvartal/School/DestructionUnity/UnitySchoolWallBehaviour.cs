using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.School.Fracture;
using UnityEngine;

namespace Kvartal.School.Destruction.UnityAdapters
{
    /// <summary>Данные одной живой ячейки стены для инстансинга/шейдера в Unity.</summary>
    public readonly struct WallCellInstance
    {
        public readonly int Index;
        public readonly Vector3 UnityCenter;
        public readonly Vector3 UnitySize;
        public readonly Vector4 CustomData;

        public WallCellInstance(int index, Vector3 center, Vector3 size, Vector4 customData)
        {
            Index = index;
            UnityCenter = center;
            UnitySize = size;
            CustomData = customData;
        }
    }

    /// <summary>
    /// Unity-адаптер разрушаемой стены <see cref="SchoolWall"/> (U-23):
    /// перестраивает <see cref="BoxCollider"/> по <see cref="SchoolWall.CollisionRects"/>,
    /// принимает пули через <see cref="IBulletTarget"/> и при подключённом <see cref="IFractureProvider"/>
    /// пробрасывает стадии/события (сколы, пыль, звуки) в <see cref="IDestructionEffectsSink"/>.
    /// </summary>
    public sealed class UnitySchoolWallBehaviour : MonoBehaviour, IBulletTarget, ISurface
    {
        readonly List<BoxCollider> _colliders = new List<BoxCollider>();
        readonly List<WallCellInstance> _aliveInstances = new List<WallCellInstance>();

        public SchoolWall Wall { get; private set; }
        public IFractureProvider FractureProvider { get; set; }
        public IDestructionEffectsSink Effects { get; set; }
        public UnityDebrisManager DebrisManager { get; set; }

        public string SurfaceMeta => Wall != null && Wall.Exterior ? "brick" : "concrete";
        public bool IsVehicle => false;
        public string MaterialId => Wall != null && Wall.Exterior
            ? DestructionAxes.ExteriorWallMaterialId
            : DestructionAxes.PartitionWallMaterialId;

        public IReadOnlyList<BoxCollider> ActiveColliders => _colliders;
        public IReadOnlyList<WallCellInstance> AliveInstances => _aliveInstances;
        public int RebuildCount { get; private set; }
        public FractureResult LastFractureResult { get; private set; }

        public event Action<UnitySchoolWallBehaviour> Rebuilt;

        public void Bind(SchoolWall wall, IFractureProvider fractureProvider = null, IDestructionEffectsSink effects = null, UnityDebrisManager debrisManager = null)
        {
            if (Wall != null) Wall.CellsChanged -= OnCellsChanged;
            Wall = wall ?? throw new ArgumentNullException(nameof(wall));
            FractureProvider = fractureProvider;
            Effects = effects;
            DebrisManager = debrisManager;
            if (debrisManager != null && Wall.Host == null) Wall.Host = debrisManager;

            gameObject.layer = DestructionAxes.WorldLayer;
            transform.position = DestructionAxes.ToUnity(Wall.Origin);
            transform.rotation = DestructionAxes.BasisToUnity(Wall.Basis);

            Wall.CellsChanged += OnCellsChanged;
            RebuildVisualsAndColliders();
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (Wall == null || info == null) return false;
            Vec3 pos = DestructionAxes.FromContracts(info.Position);
            Vec3 vel = DestructionAxes.FromContracts(info.Velocity);

            // Если подключён IFractureProvider, прогоняем стадийный запрос для ячейки под точкой попадания
            // (для звуков/пыли на промежуточных стадиях скола) до мутации SchoolWall.Bullet.
            if (FractureProvider != null && FractureProvider.Supports(MaterialId))
            {
                Vec3 local = Wall.ToLocal(pos);
                int i = School.Destruction.Mathf.BSearch(Wall.Us, local.X) - 1;
                int j = School.Destruction.Mathf.BSearch(Wall.Vs, local.Y) - 1;
                if (i >= 0 && i < Wall.Nu && j >= 0 && j < Wall.Nv)
                {
                    int k = j * Wall.Nu + i;
                    if (Wall.Alive[k] != 0)
                    {
                        var req = new FractureRequest
                        {
                            MaterialId = MaterialId,
                            Cause = FractureCause.Bullet,
                            Hp = Wall.Hp[k],
                            Source = info.Source ?? "",
                            Position = DestructionAxes.ToNum(Wall.CellWorld(i, j)),
                            Size = DestructionAxes.ToNum(Wall.CellSize(i, j)),
                            HitPoint = DestructionAxes.ToNum(pos),
                            Direction = DestructionAxes.ToNum(vel.Normalized()),
                            Exterior = Wall.Exterior,
                            Seed = (k + 1) * 7919,
                        };
                        FractureResult fres = FractureProvider.Apply(req);
                        LastFractureResult = fres;
                        DispatchFractureEvents(fres);
                    }
                }
            }

            Wall.Bullet(new BulletInfo
            {
                Position = pos,
                Source = info.Source ?? "",
                Velocity = vel,
            });
            return true;
        }

        public bool Scorch(Vector3 unityPoint, float loss, bool dropImmediately = true)
        {
            if (Wall == null) return false;
            Vec3 p = DestructionAxes.ToGodot(unityPoint);
            if (FractureProvider != null && FractureProvider.Supports(MaterialId))
            {
                Vec3 local = Wall.ToLocal(p);
                int i = School.Destruction.Mathf.BSearch(Wall.Us, local.X) - 1;
                int j = School.Destruction.Mathf.BSearch(Wall.Vs, local.Y) - 1;
                if (i >= 0 && i < Wall.Nu && j >= 0 && j < Wall.Nv)
                {
                    int k = j * Wall.Nu + i;
                    if (Wall.Alive[k] != 0)
                    {
                        var req = new FractureRequest
                        {
                            MaterialId = MaterialId,
                            Cause = FractureCause.Fire,
                            Hp = Wall.Hp[k],
                            Power = loss,
                            Position = DestructionAxes.ToNum(Wall.CellWorld(i, j)),
                            Size = DestructionAxes.ToNum(Wall.CellSize(i, j)),
                            HitPoint = DestructionAxes.ToNum(p),
                            Exterior = Wall.Exterior,
                            Seed = (k + 1) * 3571,
                        };
                        FractureResult fres = FractureProvider.Apply(req);
                        LastFractureResult = fres;
                        DispatchFractureEvents(fres);
                    }
                }
            }
            bool broken = Wall.Scorch(p, loss);
            if (broken && dropImmediately) Wall.DropScorched(p);
            return broken;
        }

        public void RebuildVisualsAndColliders()
        {
            if (Wall == null) return;

            var rects = Wall.CollisionRects;
            while (_colliders.Count < rects.Count)
            {
                _colliders.Add(gameObject.AddComponent<BoxCollider>());
            }
            for (int i = 0; i < _colliders.Count; i++)
            {
                BoxCollider col = _colliders[i];
                if (i < rects.Count)
                {
                    var box = Wall.RectBox(rects[i]);
                    col.enabled = true;
                    col.center = DestructionAxes.ToUnity(box.Center);
                    col.size = DestructionAxes.SizeToUnity(box.Size);
                }
                else
                {
                    col.enabled = false;
                }
            }

            _aliveInstances.Clear();
            for (int j = 0; j < Wall.Nv; j++)
            {
                for (int i = 0; i < Wall.Nu; i++)
                {
                    int k = j * Wall.Nu + i;
                    if (Wall.Alive[k] == 0) continue;
                    var cd = Wall.CustomData(k);
                    _aliveInstances.Add(new WallCellInstance(
                        k,
                        DestructionAxes.ToUnity(Wall.CellWorld(i, j)),
                        DestructionAxes.SizeToUnity(Wall.CellSize(i, j)),
                        new Vector4(cd.R, cd.G, cd.B, cd.A)));
                }
            }

            RebuildCount++;
            Rebuilt?.Invoke(this);
        }

        void OnCellsChanged()
        {
            RebuildVisualsAndColliders();
        }

        void DispatchFractureEvents(FractureResult res)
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
