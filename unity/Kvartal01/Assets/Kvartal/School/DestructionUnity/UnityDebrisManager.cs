using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.School.Fracture;
using UnityEngine;

namespace Kvartal.School.Destruction.UnityAdapters
{
    /// <summary>Receives destruction effects (dust, glass shards, splinters and FractureEvent sounds).</summary>
    public interface IDestructionEffectsSink
    {
        void SpawnDust(Vector3 unityPosition, float radius);
        void SpawnGlassShatter(Vector3 unityPosition, GlassShatter shatter, Vector3[] unityFloorTriangles);
        void SpawnSplinters(Vector3 unityPosition, int count);
        void PlaySound(string soundName, float db, Vector3 unityPosition);
        void EmitFractureEvent(FractureEvent ev, Vector3 unityPosition);
    }

    /// <summary>
    /// Unity school debris manager. Implements <see cref="ISchoolHost"/>,
    /// enforces <see cref="DebrisBudget"/> (260 bodies, freeze after 9 s at speeds &lt; 0.3 m/s),
    /// schedules debris removal (e.g. barricade boards after <see cref="BoardSpec.Lifetime"/> = 20 s)
    /// and spawns <see cref="IFractureProvider"/> fragments (<see cref="FracturePiece"/>) and concrete block debris.
    /// </summary>
    public sealed class UnityDebrisManager : MonoBehaviour, ISchoolHost
    {
        readonly DebrisBudget _budget = new DebrisBudget();
        readonly Dictionary<int, Rigidbody> _bodies = new Dictionary<int, Rigidbody>();
        readonly Dictionary<int, float> _remainingLifetime = new Dictionary<int, float>();
        readonly List<int> _evictedOrder = new List<int>();
        readonly List<int> _expiredBuffer = new List<int>();

        public IDestructionEffectsSink Effects { get; set; }
        public DebrisBudget Budget => _budget;
        public int ActiveBodyCount => _bodies.Count;
        /// <summary>Most debris bodies kept at once. The oldest is removed first.</summary>
        public int Limit { get => _budget.Limit; set => _budget.Limit = value; }
        /// <summary>Raised for each new debris body so the game can give it a mesh.</summary>
        public event Action<GameObject> Spawned;
        public int EvictedCount => _evictedOrder.Count;
        public int ExpiredCount { get; private set; }
        public int FrozenCount { get; private set; }

        public UnityDebrisManager()
        {
            _budget.Evicted += OnEvicted;
            _budget.Frozen += OnFrozen;
        }

        public void SpawnDebris(DebrisSpec spec)
        {
            if (spec == null) return;
            var go = new GameObject("SchoolDebris_" + spec.MaterialIndex);
            go.layer = DestructionAxes.DebrisLayer;
            go.transform.position = DestructionAxes.ToUnity(spec.Position);
            go.transform.rotation = DestructionAxes.EulerRadToUnity(spec.Rotation);

            var col = go.AddComponent<BoxCollider>();
            col.size = DestructionAxes.SizeToUnity(spec.Size);

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = spec.Mass;
            rb.linearVelocity = DestructionAxes.ToUnity(spec.LinearVelocity);
            rb.angularVelocity = DestructionAxes.AngularVelToUnity(spec.AngularVelocity);

            RegisterBody(rb);
        }

        public void SpawnChunk(ChunkSpec spec)
        {
            if (spec == null) return;
            var go = new GameObject("SchoolWallChunk");
            // Large chunks (Area >= 0.45 m²) remain obstacles on the World layer. Smaller ones use Debris.
            go.layer = spec.Big ? DestructionAxes.WorldLayer : DestructionAxes.DebrisLayer;
            go.transform.position = DestructionAxes.ToUnity(spec.Center);
            go.transform.rotation = DestructionAxes.WallRotation(spec.Basis);

            for (int i = 0; i < spec.Boxes.Count; i++)
            {
                var box = spec.Boxes[i];
                var col = go.AddComponent<BoxCollider>();
                Vec3 localOffset = spec.Basis.XformInv(box.Center - spec.Center);
                col.center = DestructionAxes.ToUnity(localOffset);
                col.size = DestructionAxes.SizeToUnity(box.Size * ChunkSpec.CollisionScale);
            }

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = spec.Mass;
            rb.linearDamping = ChunkSpec.LinearDamp;
            rb.angularDamping = ChunkSpec.AngularDamp;
            rb.linearVelocity = DestructionAxes.ToUnity(spec.LinearVelocity);
            rb.angularVelocity = DestructionAxes.AngularVelToUnity(spec.AngularVelocity);

            RegisterBody(rb);
        }

        public void SpawnBoard(BoardSpec board)
        {
            if (board == null) return;
            var go = new GameObject("BarricadeBoard");
            go.layer = DestructionAxes.DebrisLayer;
            go.transform.position = DestructionAxes.ToUnity(board.Position);
            go.transform.rotation = DestructionAxes.EulerRadToUnity(board.Rotation);

            var col = go.AddComponent<BoxCollider>();
            col.size = DestructionAxes.SizeToUnity(BoardSpec.Size);

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = BoardSpec.Mass;
            rb.linearVelocity = DestructionAxes.ToUnity(board.LinearVelocity);

            RegisterBody(rb, BoardSpec.Lifetime);
        }

        /// <summary>Spawns 4 concrete block fragments from <see cref="WorldBreaker"/> (<see cref="BreakEvent.BlockPieceOffsets"/>).</summary>
        public void SpawnBlockPieces(BreakEvent ev)
        {
            if (ev == null || ev.Target == null || ev.BlockPieceOffsets.Count == 0) return;
            OrientedBox box = ev.Target.Box;
            Vec3 fullSize = ev.BlockPieceHalf * 2f;
            Quaternion rot = DestructionAxes.BasisToUnity(box.Basis);

            for (int i = 0; i < ev.BlockPieceOffsets.Count; i++)
            {
                Vec3 worldPos = box.Center + box.Basis.Xform(ev.BlockPieceOffsets[i]);
                var go = new GameObject("BlockPiece_" + i);
                go.layer = DestructionAxes.DebrisLayer;
                go.transform.position = DestructionAxes.ToUnity(worldPos);
                go.transform.rotation = rot;

                var col = go.AddComponent<BoxCollider>();
                col.size = DestructionAxes.SizeToUnity(fullSize);

                var rb = go.AddComponent<Rigidbody>();
                rb.mass = Math.Max(ev.BlockPieceMass, 1f);
                if (i < ev.BlockPieceImpulses.Count)
                {
                    rb.AddForce(DestructionAxes.ToUnity(ev.BlockPieceImpulses[i]), ForceMode.Impulse);
                }

                RegisterBody(rb);
            }
        }

        public void SpawnFracturePieces(IList<FracturePiece> pieces)
        {
            if (pieces == null) return;
            for (int i = 0; i < pieces.Count; i++)
            {
                FracturePiece p = pieces[i];
                if (p == null) continue;
                var go = new GameObject(string.IsNullOrEmpty(p.Name) ? "FracturePiece" : p.Name);
                go.layer = DestructionAxes.DebrisLayer;
                go.transform.position = DestructionAxes.ToUnity(p.Center);

                var col = go.AddComponent<BoxCollider>();
                col.size = DestructionAxes.SizeToUnity(p.Size);

                var rb = go.AddComponent<Rigidbody>();
                rb.mass = (float)Math.Max(p.Mass, 0.1);
                rb.linearVelocity = DestructionAxes.ToUnity(p.Velocity);
                rb.angularVelocity = DestructionAxes.AngularVelToUnity(p.AngularVelocity);

                RegisterBody(rb, (float)p.Lifetime);
            }
        }

        public void Dust(Vec3 position, float radius)
        {
            Effects?.SpawnDust(DestructionAxes.ToUnity(position), radius);
        }

        public void StepBudget(float dt)
        {
            if (_remainingLifetime.Count > 0)
            {
                _expiredBuffer.Clear();
                var keys = new List<int>(_remainingLifetime.Keys);
                for (int i = 0; i < keys.Count; i++)
                {
                    int id = keys[i];
                    float left = _remainingLifetime[id] - dt;
                    if (left <= 0f) _expiredBuffer.Add(id);
                    else _remainingLifetime[id] = left;
                }
                for (int i = 0; i < _expiredBuffer.Count; i++)
                {
                    ExpireBody(_expiredBuffer[i]);
                }
            }

            _budget.Tick(dt, id =>
            {
                if (!_bodies.TryGetValue(id, out Rigidbody rb) || rb == null) return null;
                return rb.linearVelocity.magnitude;
            });
        }

        void Update()
        {
            StepBudget(Time.deltaTime);
        }

        int RegisterBody(Rigidbody rb, float lifetime = 0f)
        {
            int id = _budget.Track();
            _bodies[id] = rb;
            if (lifetime > 0f) _remainingLifetime[id] = lifetime;
            Spawned?.Invoke(rb.gameObject);
            return id;
        }

        void ExpireBody(int id)
        {
            _remainingLifetime.Remove(id);
            _budget.Forget(id);
            if (_bodies.TryGetValue(id, out Rigidbody rb))
            {
                _bodies.Remove(id);
                if (rb != null && rb.gameObject != null) Destroy(rb.gameObject);
            }
            ExpiredCount++;
        }

        void OnEvicted(int id)
        {
            _evictedOrder.Add(id);
            _remainingLifetime.Remove(id);
            if (_bodies.TryGetValue(id, out Rigidbody rb))
            {
                _bodies.Remove(id);
                if (rb != null && rb.gameObject != null) Destroy(rb.gameObject);
            }
        }

        void OnFrozen(int id)
        {
            if (_bodies.TryGetValue(id, out Rigidbody rb) && rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
                FrozenCount++;
            }
        }
    }
}
