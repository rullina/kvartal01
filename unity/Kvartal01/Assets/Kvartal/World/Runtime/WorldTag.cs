using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.World.Runtime
{
    /// <summary>
    /// Imported world node metadata includes Godot scene path, scope, groups and simple meta values.
    /// Door, AI and destruction ports use it to find objects like all PoliceStop Marker3D nodes or School/Gym/Door1.
    /// WorldImporter populates this. Never edit by hand.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldTag : MonoBehaviour, ISurface
    {
        public string kind;                 // mesh, multimesh, body, light, marker, label
        public string scope;                // district | school
        public string path;                 // node path relative to the Godot scene root (School/Hall/Wall3)
        public string[] groups = new string[0];
        public string[] metaKeys = new string[0];
        public string[] metaValues = new string[0];       // JSON-encoded values
        public string[] instanceParamKeys = new string[0];  // shader instance uniforms (tint, kind…) in JSON
        public string[] instanceParamValues = new string[0];
        public int godotLayer;              // original Godot body bitmasks
        public int godotMask;
        public float visibleFrom, visibleTo;  // visibility_range_begin/end, 0 = unlimited

        public int UnityLayer => Conv.UnityLayer(godotLayer);
        public int UnityMask => Conv.UnityLayerMask(godotMask);

        public string SurfaceMeta => TryGetMeta("surface", out string json) ? Conv.ParseSurfaceMeta(json) : null;

        public bool IsVehicle => InGroup("vehicle");

        public bool InGroup(string group)
        {
            for (int i = 0; i < groups.Length; i++)
                if (groups[i] == group) return true;
            return false;
        }

        public bool TryGetMeta(string key, out string json)
        {
            for (int i = 0; i < metaKeys.Length; i++)
                if (metaKeys[i] == key) { json = metaValues[i]; return true; }
            json = null;
            return false;
        }
    }
}
