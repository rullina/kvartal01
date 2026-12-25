using System;
using System.IO;
using System.Collections.Generic;
using Kvartal.Actors.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.AdapterCheck
{
    public class NavigationSnapshotTests
    {
        static NavigationSnapshot Load(string id)
        {
            string file = Path.Combine(AppContext.BaseDirectory, "Navigation", id + ".json");
            return NavigationSnapshot.Read(File.ReadAllText(file));
        }

        [TestCase("district_nav", 0.25f)]
        [TestCase("district_nav_open", 0.25f)]
        [TestCase("school_nav", 0.1f)]
        public void ExportedFacesAreWalkableInUnityAxes(string id, float cell)
        {
            var data = Load(id);
            Assert.That(data.id, Is.EqualTo(id));
            Assert.That(data.cellSize, Is.EqualTo(cell));
            Assert.That(data.sizes.Length, Is.GreaterThan(50));
            Mesh mesh = data.CreateMesh();
            var points = mesh.vertices;
            var indices = mesh.triangles;
            Assert.That(points[0].z, Is.EqualTo(-data.vertices[2]));
            Assert.That(indices.Length, Is.EqualTo(3 * (data.indices.Length - 2 * data.sizes.Length)));
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = points[indices[i]];
                var b = points[indices[i + 1]];
                var c = points[indices[i + 2]];
                Assert.That(Vector3.Cross(b - a, c - a).y, Is.GreaterThan(0), "Face " + i / 3);
            }
        }

        [Test]
        public void SchoolRoutesShareEdgesFromEntranceToBothStairsAndRooms()
        {
            // Points from tests/school_nav.gd in Unity coordinates. A shared corner alone does not permit passage.
            var mesh = Load("school_nav").CreateMesh();
            var v = mesh.vertices;
            var t = mesh.triangles;
            var edges = new Dictionary<(int, int), int>();
            var neighbours = new List<int>[t.Length / 3];
            for (int i = 0; i < neighbours.Length; i++)
            {
                neighbours[i] = new List<int>();
                for (int j = 0; j < 3; j++)
                {
                    int a = t[3 * i + j], b = t[3 * i + (j + 1) % 3];
                    var key = a < b ? (a, b) : (b, a);
                    if (edges.TryGetValue(key, out var other))
                    {
                        neighbours[other].Add(i);
                        neighbours[i].Add(other);
                    }
                    else edges[key] = i;
                }
            }

            int Face(float x, float y, float z)
            {
                var p = new Vector3(x, y, z);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var a = v[t[i]];
                    var b = v[t[i + 1]];
                    var c = v[t[i + 2]];
                    float u = Vector3.Cross(b - p, c - p).y;
                    float w = Vector3.Cross(c - p, a - p).y;
                    float h = Vector3.Cross(a - p, b - p).y;
                    if (u < 0 || w < 0 || h < 0) continue;
                    float floor = (a.y * u + b.y * w + c.y * h) / (u + w + h);
                    if (Math.Abs(floor - y) < 0.6f) return i / 3;
                }
                throw new AssertionException("No floor at " + p);
            }

            var pending = new Queue<int>();
            var reached = new HashSet<int>();
            pending.Enqueue(Face(15, 0.6f, -12.4f));
            while (pending.Count > 0)
            {
                int i = pending.Dequeue();
                if (!reached.Add(i)) continue;
                foreach (int next in neighbours[i]) pending.Enqueue(next);
            }
            Assert.That(reached, Does.Contain(Face(8.35f, 4.35f, -6.4f)), "Main stairs");
            Assert.That(reached, Does.Contain(Face(-19.4f, 4.35f, 9.4f)), "Back stairs");
            Assert.That(reached, Does.Contain(Face(-2, 4.35f, -4.2f)), "Main corridor");
            Assert.That(reached, Does.Contain(Face(1.5f, 4.35f, -4.4f)), "At the door to classroom 203");
            Assert.That(reached, Does.Contain(Face(1.5f, 4.35f, -9)), "Classroom 203");
            Assert.That(reached, Does.Contain(Face(17.7f, 0.6f, 7.9f)), "Gym");
            Assert.That(reached, Does.Contain(Face(-22, 0.6f, -9)), "Classroom 101");
        }

        [Test]
        public void PolygonFanAndCorruptIndices()
        {
            var data = new NavigationSnapshot {
                vertices = new float[] { 0,0,0, 1,0,0, 1,0,1, 0,0,1 },
                sizes = new[] { 4 }, indices = new[] { 0, 1, 2, 3 }
            };
            Assert.That(data.CreateMesh().triangles, Is.EqualTo(new[] { 0, 1, 2, 0, 2, 3 }));
            data.indices[3] = 4;
            Assert.Throws<InvalidDataException>(() => data.CreateMesh());
            data.indices = new[] { 0, 1, 2 };
            Assert.Throws<InvalidDataException>(() => data.CreateMesh());
            Assert.Throws<InvalidDataException>(() => NavigationSnapshot.Read("{}"));
        }
    }
}
