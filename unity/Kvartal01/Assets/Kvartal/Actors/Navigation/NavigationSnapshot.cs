using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Actors.Navigation
{
    /// <summary>Выпуклые полигоны Godot до повторного запекания. Координаты в метрах.</summary>
    [Serializable]
    public sealed class NavigationSnapshot
    {
        public int version;
        public string id;
        public float cellSize, cellHeight, agentRadius, agentHeight, agentClimb, agentSlope;
        public float[] vertices;
        public int[] sizes, indices;

        public static NavigationSnapshot Read(string json)
        {
            var data = JsonUtility.FromJson<NavigationSnapshot>(json);
            if (data == null || data.version != 1 ||
                (data.id != "district_nav" && data.id != "district_nav_open" && data.id != "school_nav"))
                throw new InvalidDataException("Неизвестный формат или карта навигации");
            return data;
        }

        // Сетка для сравнения с NavMesh в сцене. Владелец Mesh освобождает его через Object.Destroy.
        public Mesh CreateMesh()
        {
            if (vertices == null || vertices.Length % 3 != 0 || vertices.Length / 3 > 65535 ||
                sizes == null || sizes.Length == 0 || indices == null)
                throw new InvalidDataException("Неверный размер сетки " + id);

            var points = new Vector3[vertices.Length / 3];
            for (int i = 0; i < points.Length; i++)
            {
                int k = i * 3;
                var point = new Vec3(vertices[k], vertices[k + 1], vertices[k + 2]);
                if (!point.IsFinite) throw new InvalidDataException("Неверная вершина " + i);
                points[i] = UnityAxes.ToUnity(point);
            }
            foreach (int index in indices)
                if (index < 0 || index >= points.Length) throw new InvalidDataException("Неверный индекс " + index);

            var triangles = new List<int>(indices.Length);
            int start = 0;
            foreach (int size in sizes)
            {
                if (size < 3 || size > indices.Length - start)
                    throw new InvalidDataException("Неверная грань " + id);
                for (int i = 2; i < size; i++)
                {
                    triangles.Add(indices[start]);
                    triangles.Add(indices[start + i - 1]);
                    triangles.Add(indices[start + i]);
                }
                start += size;
            }
            if (start != indices.Length) throw new InvalidDataException("Лишние индексы " + id);
            return new Mesh { name = id, vertices = points, triangles = triangles.ToArray() };
        }
    }
}
