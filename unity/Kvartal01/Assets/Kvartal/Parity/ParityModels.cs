using System;
using UnityEngine;

namespace Kvartal.Parity
{
    /// <summary>Manual Unity scene setup before capture (prep field in points.json).</summary>
    [Serializable]
    public class ParityPrep
    {
        public string id;
        public string note;
    }

    /// <summary>One capture point. Match points.json field names for JsonUtility.</summary>
    [Serializable]
    public class ParityPoint
    {
        public string id;
        public string src;
        public string title;
        public int order;
        public float k;
        public string mode;        // "player" places feet at pos and camera eye_height above. "free" looks from pos at look_at.
        public float[] pos;        // Godot coordinates (x, y, z) or null for points resolved only by Godot export
        public float yaw;
        public float pitch;
        public float[] look_at;
        public float fov;          // vertical degrees, 0 for default
        public int settle;         // physics frames to wait before capture
        public bool has_prep;      // points from export_points.gd
        public ParityPrep prep;    // points from points.json

        public bool IsFree { get { return mode == "free"; } }
        public bool HasPos { get { return pos != null && pos.Length == 3; } }
        public bool HasLookAt { get { return look_at != null && look_at.Length == 3; } }
        public bool HasPrep { get { return has_prep || (prep != null && !string.IsNullOrEmpty(prep.id)); } }
        public string PrepId { get { return prep != null && !string.IsNullOrEmpty(prep.id) ? prep.id : id; } }
    }

    [Serializable]
    public class ParityGodotInfo
    {
        public float eye_height;
        public float player_fov_v;
        public float free_fov_default;
        public float near;
        public float far;
    }

    /// <summary>Manual points.json or Godot points.exported.json. The latter stores parameters at top level.</summary>
    [Serializable]
    public class ParityPointsFile
    {
        public int schema;
        public string source;
        public int[] size;
        public ParityGodotInfo godot;
        public float eye_height;
        public float player_fov_v;
        public float free_fov_default;
        public ParityPoint[] points;

        public const float DefaultEye = 1.59f;
        public const float DefaultPlayerFov = 62.205299f;   // measured in tools/unity203/FORMAT.md
        public const float DefaultFreeFov = 70.0f;

        public float EyeHeight { get { return First(godot != null ? godot.eye_height : 0f, eye_height, DefaultEye); } }
        public float PlayerFov { get { return First(godot != null ? godot.player_fov_v : 0f, player_fov_v, DefaultPlayerFov); } }
        public float FreeFov { get { return First(godot != null ? godot.free_fov_default : 0f, free_fov_default, DefaultFreeFov); } }
        public int Width { get { return size != null && size.Length == 2 ? size[0] : 1024; } }
        public int Height { get { return size != null && size.Length == 2 ? size[1] : 576; } }

        static float First(float a, float b, float fallback)
        {
            return a > 0f ? a : (b > 0f ? b : fallback);
        }

        public static ParityPointsFile Parse(string json)
        {
            var file = JsonUtility.FromJson<ParityPointsFile>(json);
            if (file == null || file.points == null)
                throw new FormatException("points.json: missing points array");
            return file;
        }
    }

    /// <summary>One metrics.json row. Match Godot keys (tests/shots.gd) so compare.py reads both.</summary>
    [Serializable]
    public class ParityResult
    {
        public string id;
        public string src;
        public string title;
        public float ms;
        public long draws = -1;
        public long prims = -1;
        public float mem_mb = -1f;
        public string status;     // "ok" or reason skipped
        public string note;       // omissions (prep, time of day)
    }

    [Serializable]
    public class ParityMetrics
    {
        public string engine = "unity";
        public string unity;
        public string adapter;
        public int[] size;
        public ParityResult[] points;
    }
}
