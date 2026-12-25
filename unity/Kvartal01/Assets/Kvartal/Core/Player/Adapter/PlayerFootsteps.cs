#if UNITY_5_3_OR_NEWER
using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.SoundDsp;
using UnityEngine;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>
    /// Player footsteps, landings and ladder rungs (scripts/player.gd + scripts/sound/footsteps.gd).
    /// The core signals timing (PlayerLocomotion.FootstepDue/LandedHard/RungDue). Detect the surface with a
    /// 1.2 m downward ray from 0.3 m above the feet (Footsteps.ground). FootstepsMix (U-72) sets clip and volume.
    /// Services.Sfx plays the sound. Read BulletSurface from the collider or parents (up to three levels),
    /// then fall back to object name (SurfaceTables.SurfaceOf). Listening and real clips remain unverified in Unity.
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

        /// <summary>Repeatable clip selection for tests.</summary>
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

        /// <summary>Ground materials with boot recordings include grass, metal, water, wood, glass, gravel and tile.</summary>
        public string GroundKind()
        {
            Vector3 from = player.transform.position + Vector3.up * RayStart;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, RayLength, worldMask, QueryTriggerInteraction.Ignore)
                || hit.collider == null)
                return "tile";
            return FootstepsMix.KindOf(SurfaceTables.SurfaceOf(new TransformSurfaceNode(hit.collider.transform)));
        }

        /// <summary>Transform wrapper for SurfaceTables.SurfaceOf. Unity lacks groups, so BulletSurface supplies the material.</summary>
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
