#if UNITY_5_3_OR_NEWER
using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.SoundDsp;
using UnityEngine;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>
    /// Шаги, посадка и перекладины игрока (scripts/player.gd + scripts/sound/footsteps.gd).
    /// Ядро сообщает момент (PlayerLocomotion.FootstepDue/LandedHard/RungDue), покрытие определяется лучом вниз
    /// от точки на 0,3 м выше ног на 1,2 м (как Footsteps.ground), клип и громкость берутся из FootstepsMix (U-72).
    /// Звук играет Services.Sfx. Покрытие читается с метки BulletSurface коллайдера или родителей (до трёх уровней),
    /// иначе по имени объекта (SurfaceTables.SurfaceOf). Не проверено в Unity: слух и реальные клипы.
    /// </summary>
    public sealed class PlayerFootsteps : MonoBehaviour
    {
        public const float RayStart = 0.3f;
        public const float RayLength = 1.2f;
        public const float LandVolumeDb = -4f;
        public const float RungVolumeDb = -6f;

        public PlayerAdapter player;
        // Optional scene-local footstep output; the normal game keeps the existing Sfx service.
        public Action<string, float> LocalFootstepOutput { get; set; }
        private readonly FootstepsMix mix = new FootstepsMix();
        private GodotRandom random = new GodotRandom((ulong)Environment.TickCount);
        private int worldMask;

        private void Awake()
        {
            if (player == null) player = GetComponent<PlayerAdapter>();
            worldMask = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
        }

        private void OnEnable()
        {
            if (player == null) return;
            player.Footstep += OnFootstep;
            player.Landed += OnLanded;
            player.Rung += OnRung;
        }

        private void OnDisable()
        {
            if (player == null) return;
            player.Footstep -= OnFootstep;
            player.Landed -= OnLanded;
            player.Rung -= OnRung;
        }

        /// <summary>Для тестов: повторяемый выбор записей.</summary>
        public void Seed(ulong seed) => random = new GodotRandom(seed);

        private void OnFootstep(bool running)
        {
            string clip = mix.Clip(GroundKind(), random);
            float db = (float)FootstepsMix.VolumeDb(running, player.Locomotion.Crouch, player.Locomotion.Prone);
            if (LocalFootstepOutput != null) LocalFootstepOutput(clip, db);
            else Services.Sfx.Play(clip, db);
        }

        private void OnLanded() => Services.Sfx.Play("land", LandVolumeDb);

        private void OnRung() => Services.Sfx.Play("rung" + (random.Randi() % 2), RungVolumeDb);

        /// <summary>Покрытие под ногами: grass, metal, water, wood, glass, gravel или tile (всё, что озвучено записями boot).</summary>
        public string GroundKind()
        {
            Vector3 from = player.transform.position + Vector3.up * RayStart;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, RayLength, worldMask, QueryTriggerInteraction.Ignore)
                || hit.collider == null)
                return "tile";
            return FootstepsMix.KindOf(SurfaceTables.SurfaceOf(new TransformSurfaceNode(hit.collider.transform)));
        }

        /// <summary>Узел для SurfaceTables.SurfaceOf поверх Transform. Групп в Unity нет: покрытие даёт BulletSurface.</summary>
        private sealed class TransformSurfaceNode : ISurfaceNode
        {
            private readonly Transform node;
            public TransformSurfaceNode(Transform node) { this.node = node; }
            public string Name => node.gameObject.name;
            public string SurfaceMeta
            {
                get
                {
                    BulletSurface s = node.GetComponent<BulletSurface>();
                    return s != null && !string.IsNullOrEmpty(s.surface) ? s.surface : null;
                }
            }
            public bool IsVehicle => false;
            public bool IsInGroup(string group) => false;
            public ISurfaceNode Parent => node.parent != null ? new TransformSurfaceNode(node.parent) : null;
        }
    }
}
#endif
