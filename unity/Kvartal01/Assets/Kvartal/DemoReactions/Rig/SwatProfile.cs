using UnityEngine;

namespace Kvartal.DemoReactions
{
    // One imported rig. Slots are the stable joint-map keys, names are model-specific.
    [CreateAssetMenu(menuName = "Kvartal/SWAT profile")]
    public sealed class SwatProfile : ScriptableObject
    {
        public string[] slots, names;
        public int[] parents;
        public Vector3[] bindPositions;
        public Quaternion[] bindRotations;
        public Mesh body, rifle;
        public Material[] uniform, weapon;
        // One entry per body submesh, in mesh order. "none" excludes a surface.
        public string[] impactSurfaces;
        [System.Serializable]
        public struct SurfaceRegion
        {
            public int submesh;
            public Rect uv;
            public string surface;
        }
        public SurfaceRegion[] regions;
        public AnimationClip idle, walk, run, crouch, aim;
        public float walkStride, runStride;

        // Local to the rifle. Offsets are wrist centres, not the points on the grip surface.
        public Vector3 muzzle = new Vector3(0, -.005f, .62f);
        public Vector3 rightWrist = new Vector3(.024f, -.115f, -.036f);
        public Vector3 leftWrist = new Vector3(-.052f, -.079f, .224f);
        public Quaternion rightGrip, leftGrip;
        public Vector3 lowReady = new Vector3(.105f, .034f, .239f);
        public Vector3 shouldered = new Vector3(.094f, .169f, .235f);
    }
}
