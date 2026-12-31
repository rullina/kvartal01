using System;
using System.Collections.Generic;
using UnityEngine;
using NumVec3 = System.Numerics.Vector3;

namespace Kvartal.Vehicles.Niva.UnityAdapters
{
    /// <summary>Receives Niva damage effects (glass shards, sparks and underhood smoke).</summary>
    public interface INivaEffectsSink
    {
        void SpawnGlassShards(Vector3 unityWorldPosition);
        void SpawnSparks(Vector3 unityWorldPosition, Vector3 unityWorldNormal, float intensity);
        void UpdateHoodSmoke(bool emitting, int amount, Color color, Vector3 unityDirection);
    }

    /// <summary>
    /// Main MonoBehaviour for the U-52 VAZ-21214 damage adapter.
    /// Implements <see cref="INivaHost"/> and <see cref="ISparkSink"/>. Connects <see cref="NivaDamage"/>,
    /// <see cref="NivaEffects"/> and <see cref="MountSet"/> to Unity <see cref="Rigidbody"/> and <see cref="Transform"/>.
    /// </summary>
    public sealed class UnityNivaDamageBehaviour : MonoBehaviour, INivaHost, ISparkSink
    {
        readonly List<GameObject> _activeDebris = new List<GameObject>();
        readonly System.Random _rnd = new System.Random(21214);
        NivaRig _rig;

        public Transform shellTransform;
        public Rigidbody chassisBody;
        public float fallbackMass = 1210f;

        /// <summary>
        /// Called with the part name and debris GameObject after spawning physical debris.
        /// The scene can copy the actual MeshFilter/MeshRenderer or move the license plate with a detached bumper.
        /// </summary>
        public event Action<string, GameObject> OnDebrisSpawned;

        public NivaDamage Damage { get; private set; }
        public NivaEffects Effects { get; private set; }
        public MountSet Mounts { get; private set; }
        public INivaEffectsSink EffectsSink { get; set; }

        public int ActiveDebrisCount => _activeDebris.Count;
        public int SpawnedDebrisTotal { get; private set; }
        public int FreedDebrisTotal { get; private set; }

        public double Mass => chassisBody != null && chassisBody.mass > 0f ? chassisBody.mass : fallbackMass;
        public Xf ShellGlobal => NivaAxes.GlobalXf(shellTransform != null ? shellTransform : transform);

        public void Bind(NivaRig rig, MountSet mounts = null, INivaEffectsSink effectsSink = null)
        {
            if (rig == null) throw new ArgumentNullException(nameof(rig));
            ResetAll();
            ClearDebris();
            _rig = rig;
            Mounts = mounts ?? new MountSet();
            EffectsSink = effectsSink;

            Damage = new NivaDamage(this, Mounts);
            Damage.Setup(rig);

            Effects = new NivaEffects(this, this);
            Effects.Setup();
            PushSmokeState();
        }

        /// <summary>Test the normal load before marking a collider as damaged. A scrape can precede a hit.</summary>
        public static bool TryGetDamageImpulse(Vector3 impulse, Vector3 normal, double mass, out float normalImpulse)
        {
            // Either body can report the impulse. Tangential motion only contributes to scuffing and sparks.
            normalImpulse = Math.Abs(Vector3.Dot(impulse, normal.normalized));
            return NivaDamage.DamageDeltaV(normalImpulse, mass) > 0.0;
        }

        /// <summary>Unity world point and normal, normal impulse in N·s and slip in m/s.</summary>
        public (ImpactResult DamageResult, NivaEffects.ImpactInfo EffectsInfo) ApplyImpactUnity(
            Vector3 unityWorldPoint, Vector3 unityWorldNormal, double impulse,
            double sliding = 0.0, bool chassisContact = false, bool spansBumper = false)
        {
            NumVec3 pt = NivaAxes.ToGodot(unityWorldPoint);
            NumVec3 n = NivaAxes.ToGodot(unityWorldNormal);
            ImpactResult dmg = Damage != null ? Damage.ApplyImpact(pt, n, impulse, sliding, chassisContact, spansBumper) : new ImpactResult();
            NivaEffects.ImpactInfo fx = Effects != null ? Effects.OnImpact(pt, n, impulse, sliding) : new NivaEffects.ImpactInfo();
            PushSmokeState();
            return (dmg, fx);
        }

        /// <summary>Suspension bottoming at a Unity point, equivalent to the chassis bottomed signal.</summary>
        public void OnBottomedUnity(Vector3 unityWorldPoint, double speed)
        {
            Effects?.OnBottomed(NivaAxes.ToGodot(unityWorldPoint), speed);
        }

        /// <summary>Each physics step rattles hinges, ages debris (6 s) and deflects smoke in the oncoming airflow.</summary>
        public void StepPhysics(double dt, double speed)
        {
            Damage?.Update(dt, speed);
            Effects?.Update(dt, speed);
            PushSmokeState();
        }

        public void ResetAll()
        {
            Damage?.ResetDamage();
            Effects?.Reset();
            PushSmokeState();
        }

        void FixedUpdate()
        {
            double speed = chassisBody != null ? chassisBody.linearVelocity.magnitude : 0.0;
            StepPhysics(Time.fixedDeltaTime, speed);
        }

        void OnDestroy() => ClearDebris();

        public object SpawnDebris(string part, Xf world, NumVec3 normal, double severity, double mass)
        {
            var go = new GameObject("NivaDebris_" + (part ?? "part"));
            go.layer = NivaAxes.DebrisLayer;
            go.transform.position = NivaAxes.ToUnity(world.Origin);
            go.transform.rotation = NivaAxes.BasisToUnity(world.Basis);

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.45f, 0.25f, 0.35f);
            if (_rig != null && part != null
                && _rig.Movables.TryGetValue(part, out IMovablePart mov)
                && mov is UnityNivaPart uPart && uPart.Renderer != null)
            {
                Bounds local = PartBounds(uPart.Transform, uPart.Renderer);
                Vector3 scale = uPart.Transform.lossyScale;
                if (Vector3.Scale(local.size, scale).magnitude > 0.01f)
                {
                    // The detached root has no parent. Its copied mesh and box share this scale.
                    go.transform.localScale = scale;
                    col.center = local.center;
                    col.size = local.size;
                }
            }

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = (float)Math.Max(mass, 0.5);

            Vector3 n = NivaAxes.ToUnity(normal);
            float kick = (float)(2.0 + severity * 5.0);
            float rx = (float)(_rnd.NextDouble() - 0.5) * 4f;
            float ry = (float)(_rnd.NextDouble() - 0.5) * 4f;
            float rz = (float)(_rnd.NextDouble() - 0.5) * 4f;
            rb.linearVelocity = new Vector3(n.x * kick, n.y * kick + 1.5f, n.z * kick);
            rb.angularVelocity = new Vector3(rx, ry, rz);

            _activeDebris.Add(go);
            SpawnedDebrisTotal++;
            OnDebrisSpawned?.Invoke(part, go);
            return go;
        }

        static Bounds PartBounds(Transform part, Renderer renderer)
        {
            Bounds local = renderer.localBounds;
            Transform source = renderer.transform;
            if (source == part) return local;

            // A custom renderer provider can return a child with a different pivot and axes.
            Vector3 ToPart(Vector3 point) => part.InverseTransformPoint(source.TransformPoint(point));
            var result = new Bounds(ToPart(local.center), Vector3.zero);
            Vector3 lo = local.min, hi = local.max;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? lo.x : hi.x,
                    (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z);
                result.Encapsulate(ToPart(corner));
            }
            return result;
        }

        public void FreeDebris(object handle)
        {
            if (!(handle is GameObject go) || !_activeDebris.Remove(go)) return;
            Destroy(go);
            FreedDebrisTotal++;
        }

        void ClearDebris()
        {
            foreach (GameObject go in _activeDebris)
                Destroy(go);
            FreedDebrisTotal += _activeDebris.Count;
            _activeDebris.Clear();
        }

        public void SpawnGlassShards(NumVec3 world)
        {
            EffectsSink?.SpawnGlassShards(NivaAxes.ToUnity(world));
        }

        public void SpawnSparks(NumVec3 world, NumVec3 normal, double intensity)
        {
            EffectsSink?.SpawnSparks(NivaAxes.ToUnity(world), NivaAxes.ToUnity(normal), (float)intensity);
        }

        void PushSmokeState()
        {
            if (Effects == null || EffectsSink == null) return;
            float[] c = Effects.SmokeColor;
            var color = c != null && c.Length >= 4
                ? new Color(c[0], c[1], c[2], c[3])
                : new Color(0.86f, 0.88f, 0.90f, 0.32f);
            EffectsSink.UpdateHoodSmoke(Effects.SmokeEmitting, Effects.SmokeAmount, color, NivaAxes.ToUnity(Effects.SmokeDirection));
        }
    }
}
