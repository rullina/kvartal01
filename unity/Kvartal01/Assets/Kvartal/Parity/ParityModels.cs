using System;
using UnityEngine;

namespace Kvartal.Parity
{
    /// <summary>Подготовка сцены перед снимком (поле prep из points.json): что повторить руками в Unity.</summary>
    [Serializable]
    public class ParityPrep
    {
        public string id;
        public string note;
    }

    /// <summary>Одна точка снимка. Поля называются как в points.json (JsonUtility читает их по имени).</summary>
    [Serializable]
    public class ParityPoint
    {
        public string id;
        public string src;
        public string title;
        public int order;
        public float k;
        public string mode;        // "player": ноги в pos, камера выше на eye_height; "free": камера в pos, смотрит на look_at
        public float[] pos;        // Godot-координаты (x, y, z); null у точек, которые резолвит только экспорт из Godot
        public float yaw;
        public float pitch;
        public float[] look_at;
        public float fov;          // вертикальный, градусы; 0 — по умолчанию
        public int settle;         // физических кадров ожидания перед снимком
        public bool has_prep;      // точки из export_points.gd
        public ParityPrep prep;    // точки из points.json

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

    /// <summary>points.json (ручной) или points.exported.json (из Godot): у второго параметры лежат на верхнем уровне.</summary>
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
        public const float DefaultPlayerFov = 62.205299f;   // измерено в tools/unity203/FORMAT.md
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
                throw new FormatException("points.json: нет массива points");
            return file;
        }
    }

    /// <summary>Строка metrics.json: те же ключи, что у Godot (tests/shots.gd), чтобы compare.py читал оба.</summary>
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
        public string status;     // "ok" или причина пропуска
        public string note;       // что не повторено (prep, время суток)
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
