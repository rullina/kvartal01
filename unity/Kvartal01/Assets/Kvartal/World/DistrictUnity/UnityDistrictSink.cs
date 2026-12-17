using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.World.District.UnityAdapters
{
    /// <summary>Ключ пакета инстансинга для <see cref="UnityDistrictSink"/> (аналог Batcher в Godot).</summary>
    public readonly struct DistrictBatchKey : IEquatable<DistrictBatchKey>
    {
        public readonly MeshKind Mesh;
        public readonly MatKind Mat;
        public readonly bool Shadow;

        public DistrictBatchKey(MeshKind mesh, MatKind mat, bool shadow)
        {
            Mesh = mesh;
            Mat = mat;
            Shadow = shadow;
        }

        public bool Equals(DistrictBatchKey other) => Mesh == other.Mesh && Mat == other.Mat && Shadow == other.Shadow;
        public override bool Equals(object obj) => obj is DistrictBatchKey k && Equals(k);
        public override int GetHashCode() => ((int)Mesh * 397) ^ ((int)Mat * 17) ^ (Shadow ? 1 : 0);
        public override string ToString() => Mesh + "/" + Mat + (Shadow ? "/shadow" : "/noshadow");
    }

    /// <summary>Чанк экземпляров для обычного вызова Graphics.RenderMeshInstanced.</summary>
    public sealed class DistrictDrawChunk
    {
        public readonly Matrix4x4[] Matrices;
        public readonly Vector4[] Colors;
        public readonly Vector4[] CustomData;
        public int Count => Matrices.Length;

        public DistrictDrawChunk(Matrix4x4[] matrices, Vector4[] colors, Vector4[] customData)
        {
            Matrices = matrices;
            Colors = colors;
            CustomData = customData;
        }
    }

    /// <summary>Пакет экземпляров одного меша/материала для передачи в RenderMeshInstanced / MaterialPropertyBlock.</summary>
    public sealed class DistrictInstanceBatch
    {
        // При неравномерном масштабе в Unity 6 нужен worldToObject для каждого экземпляра.
        public const int MaxInstancesPerDrawCall = 511;

        public readonly DistrictBatchKey Key;
        public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
        public readonly List<Vector4> Colors = new List<Vector4>();
        public readonly List<Vector4> CustomData = new List<Vector4>();

        public int Count => Matrices.Count;

        public DistrictInstanceBatch(DistrictBatchKey key)
        {
            Key = key;
        }

        public void Add(Xf xf, Rgba color, Rgba custom)
        {
            Matrices.Add(DistrictAxes.ToMatrix(xf));
            Colors.Add(DistrictAxes.ToVector4(color));
            CustomData.Add(DistrictAxes.ToVector4(custom));
        }

        /// <summary>Разбивает пакет на группы до 511 экземпляров для одного вызова отрисовки.</summary>
        public List<DistrictDrawChunk> BuildDrawChunks()
        {
            var chunks = new List<DistrictDrawChunk>();
            int total = Matrices.Count;
            for (int offset = 0; offset < total; offset += MaxInstancesPerDrawCall)
            {
                int len = Math.Min(MaxInstancesPerDrawCall, total - offset);
                var m = new Matrix4x4[len];
                var c = new Vector4[len];
                var d = new Vector4[len];
                Matrices.CopyTo(offset, m, 0, len);
                Colors.CopyTo(offset, c, 0, len);
                CustomData.CopyTo(offset, d, 0, len);
                chunks.Add(new DistrictDrawChunk(m, c, d));
            }
            return chunks;
        }
    }

    /// <summary>Сводка по размещённой готовой модели укрытия (скамейка, контейнер) или надписи.</summary>
    public readonly struct PlacedCoverModel
    {
        public readonly string CoverName;
        public readonly ModelKind Model;
        public readonly Vector3 UnityLocalPos;
        public readonly Quaternion UnityLocalRot;

        public PlacedCoverModel(string coverName, ModelKind model, Vector3 pos, Quaternion rot)
        {
            CoverName = coverName;
            Model = model;
            UnityLocalPos = pos;
            UnityLocalRot = rot;
        }
    }

    public readonly struct PlacedSign
    {
        public readonly string Text;
        public readonly Vector3 UnityPosition;
        public readonly Color Color;
        public readonly float PixelSize;

        public PlacedSign(string text, Vector3 pos, Color color, float pixelSize)
        {
            Text = text;
            UnityPosition = pos;
            Color = color;
            PixelSize = pixelSize;
        }
    }

    /// <summary>Фабрика префабов для готовых моделей укрытий и 3D-надписей (если не задана — создаются узлы-плейсхолдеры).</summary>
    public interface IDistrictPrefabFactory
    {
        GameObject InstantiateCoverModel(GameObject coverParent, PlacedCoverModel model);
        GameObject CreateSign(Transform root, PlacedSign sign);
    }

    /// <summary>
    /// Реализация <see cref="IDistrictSink"/> для Unity 6 (URP):
    /// группирует экземпляры в <see cref="DistrictInstanceBatch"/> (с нарезкой по 511), создаёт плоскости земли,
    /// статические коллайдеры <c>Solid</c>, укрытия <c>Cover</c> с применением <c>CoverMovedZ</c>,
    /// фонари (<see cref="Light"/> Spot/Point + лампочки + коллизия) и узлы для <c>CoverModel</c>/<c>Sign</c>.
    /// </summary>
    public sealed class UnityDistrictSink : IDistrictSink
    {
        readonly Transform _root;
        readonly Dictionary<DistrictBatchKey, DistrictInstanceBatch> _batches =
            new Dictionary<DistrictBatchKey, DistrictInstanceBatch>();
        readonly Dictionary<string, GameObject> _covers = new Dictionary<string, GameObject>();

        public IDistrictPrefabFactory PrefabFactory { get; set; }
        public string CurrentStage { get; private set; } = "";
        public int InstanceCount { get; private set; }
        public int GroundPlaneCount { get; private set; }
        public int SolidCount { get; private set; }
        public int CoverCount => _covers.Count;
        public int CoverMovedCount { get; private set; }
        public int LampCount { get; private set; }
        public int LightCount { get; private set; }
        public int BulbCount { get; private set; }

        public IReadOnlyDictionary<DistrictBatchKey, DistrictInstanceBatch> Batches => _batches;
        public IReadOnlyDictionary<string, GameObject> Covers => _covers;
        public readonly List<PlacedCoverModel> CoverModels = new List<PlacedCoverModel>();
        public readonly List<PlacedSign> Signs = new List<PlacedSign>();
        public readonly List<GameObject> SpawnedCoverModels = new List<GameObject>();
        public readonly List<GameObject> SpawnedSigns = new List<GameObject>();
        public readonly List<GameObject> GroundPlanes = new List<GameObject>();
        public readonly List<GameObject> Solids = new List<GameObject>();
        public readonly List<GameObject> Lamps = new List<GameObject>();

        public Action<GameObject, int, Rgba> OnGroundPlaneCreated;
        public Action<GameObject, PlacedCoverModel> OnCoverModelRequested;

        public UnityDistrictSink(Transform root = null, IDistrictPrefabFactory prefabFactory = null)
        {
            _root = root;
            PrefabFactory = prefabFactory;
        }

        public void BeginStage(string stage)
        {
            CurrentStage = stage ?? "";
        }

        public void Instance(MeshKind mesh, MatKind mat, Xf xf, Rgba color, bool shadow, Rgba custom)
        {
            var key = new DistrictBatchKey(mesh, mat, shadow);
            if (!_batches.TryGetValue(key, out DistrictInstanceBatch batch))
            {
                batch = new DistrictInstanceBatch(key);
                _batches[key] = batch;
            }
            batch.Add(xf, color, custom);
            InstanceCount++;
        }

        public void GroundPlane(string name, double sizeX, double sizeZ, Xf xf, Rgba tint, int kind)
        {
            var go = new GameObject(string.IsNullOrEmpty(name) ? "GroundPlane" : name);
            go.layer = DistrictAxes.WorldLayer;
            DistrictAxes.DecomposeXf(xf, out Vector3 pos, out Quaternion rot, out _);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = new Vector3((float)sizeX, 1f, (float)sizeZ);
            if (_root != null) go.transform.SetParent(_root, worldPositionStays: true);

            GroundPlanes.Add(go);
            GroundPlaneCount++;
            OnGroundPlaneCreated?.Invoke(go, kind, tint);
        }

        public void Solid(string kind, double x, double z, double w, double d, double a, double h, double y0)
        {
            var go = new GameObject("Solid_" + (kind ?? "box"));
            go.layer = DistrictAxes.WorldLayer;
            go.transform.position = DistrictAxes.ToUnity(new V3(x, y0 + h * 0.5, z));
            go.transform.rotation = DistrictAxes.YawRadToUnity(-a);
            if (_root != null) go.transform.SetParent(_root, worldPositionStays: true);

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3((float)w, (float)h, (float)d);

            Solids.Add(go);
            SolidCount++;
        }

        public void Cover(string name, double x, double z, double w, double h, double d, double a)
        {
            string key = string.IsNullOrEmpty(name) ? ("Cover_" + _covers.Count) : name;
            var go = new GameObject(key);
            go.layer = DistrictAxes.WorldLayer;
            go.transform.position = DistrictAxes.ToUnity(new V3(x, 0.0, z));
            go.transform.rotation = DistrictAxes.YawRadToUnity(-a);
            if (_root != null) go.transform.SetParent(_root, worldPositionStays: true);

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, (float)(h * 0.5), 0f);
            col.size = new Vector3((float)w, (float)h, (float)d);

            _covers[key] = go;
        }

        public void CoverMovedZ(string name, double z)
        {
            if (name != null && _covers.TryGetValue(name, out GameObject go) && go != null)
            {
                Vector3 p = go.transform.position;
                go.transform.position = new Vector3(p.x, p.y, -(float)z);
                CoverMovedCount++;
            }
        }

        public void CoverModel(string cover, ModelKind model, V3 localPos, double yaw)
        {
            var placed = new PlacedCoverModel(
                cover ?? "",
                model,
                DistrictAxes.ToUnity(localPos),
                DistrictAxes.YawRadToUnity(yaw));
            CoverModels.Add(placed);

            GameObject parent = null;
            if (cover != null) _covers.TryGetValue(cover, out parent);

            GameObject spawned = PrefabFactory != null
                ? PrefabFactory.InstantiateCoverModel(parent, placed)
                : CreateDefaultCoverModelNode(parent, placed);
            if (spawned != null) SpawnedCoverModels.Add(spawned);

            if (parent != null)
            {
                OnCoverModelRequested?.Invoke(parent, placed);
            }
        }

        public void Sign(string text, V3 pos, Rgba color, double pixelSize)
        {
            var placed = new PlacedSign(
                text ?? "",
                DistrictAxes.ToUnity(pos),
                DistrictAxes.ToUnity(color),
                (float)pixelSize);
            Signs.Add(placed);

            GameObject spawned = PrefabFactory != null
                ? PrefabFactory.CreateSign(_root, placed)
                : CreateDefaultSignNode(_root, placed);
            if (spawned != null) SpawnedSigns.Add(spawned);
        }

        public void Lamp(LampSpec lamp)
        {
            if (lamp == null) return;
            var go = new GameObject(string.IsNullOrEmpty(lamp.Name) ? ("Lamp_" + LampCount) : lamp.Name);
            go.layer = DistrictAxes.WorldLayer;
            DistrictAxes.DecomposeXf(lamp.Local, out Vector3 pos, out Quaternion rot, out _);
            go.transform.position = pos;
            go.transform.rotation = rot;
            if (_root != null) go.transform.SetParent(_root, worldPositionStays: true);

            for (int i = 0; i < lamp.Lights.Count; i++)
            {
                LampLight spec = lamp.Lights[i];
                var lgo = new GameObject(spec.Spot ? "SpotLight" : "PointLight");
                DistrictAxes.DecomposeXf(spec.Local, out Vector3 lp, out Quaternion lr, out _);
                lgo.transform.SetParent(go.transform, worldPositionStays: false);
                lgo.transform.localPosition = lp;
                lgo.transform.localRotation = lr;

                var light = lgo.AddComponent<Light>();
                light.type = spec.Spot ? LightType.Spot : LightType.Point;
                light.color = DistrictAxes.ToUnity(spec.Color);
                light.intensity = (float)spec.Energy;
                light.range = (float)spec.Range;
                if (spec.Spot) light.spotAngle = (float)(spec.Angle * 2.0);
                light.shadows = spec.Shadow ? LightShadows.Soft : LightShadows.None;
                LightCount++;
            }

            for (int i = 0; i < lamp.Bulbs.Count; i++)
            {
                LampBulb bulb = lamp.Bulbs[i];
                var bgo = new GameObject("Bulb_" + i);
                DistrictAxes.DecomposeXf(bulb.Local, out Vector3 bp, out Quaternion br, out _);
                bgo.transform.SetParent(go.transform, worldPositionStays: false);
                bgo.transform.localPosition = bp;
                bgo.transform.localRotation = br;
                bgo.transform.localScale = new Vector3((float)bulb.Size.X, (float)bulb.Size.Y, (float)bulb.Size.Z);
                BulbCount++;
            }

            if (lamp.ColliderSize.X > 0.0 || lamp.ColliderSize.Y > 0.0 || lamp.ColliderSize.Z > 0.0)
            {
                var col = go.AddComponent<BoxCollider>();
                col.size = new Vector3((float)lamp.ColliderSize.X, (float)lamp.ColliderSize.Y, (float)lamp.ColliderSize.Z);
                col.center = new Vector3(0f, (float)(lamp.ColliderSize.Y * 0.5), 0f);
            }

            Lamps.Add(go);
            LampCount++;
        }

        static GameObject CreateDefaultCoverModelNode(GameObject parent, PlacedCoverModel placed)
        {
            var go = new GameObject("Model_" + placed.Model);
            go.layer = DistrictAxes.WorldLayer;
            if (parent != null) go.transform.SetParent(parent.transform, worldPositionStays: false);
            go.transform.localPosition = placed.UnityLocalPos;
            go.transform.localRotation = placed.UnityLocalRot;
            return go;
        }

        static GameObject CreateDefaultSignNode(Transform root, PlacedSign placed)
        {
            var go = new GameObject("Sign_" + placed.Text);
            go.layer = DistrictAxes.WorldLayer;
            if (root != null) go.transform.SetParent(root, worldPositionStays: true);
            go.transform.position = placed.UnityPosition;
            return go;
        }
    }
}
