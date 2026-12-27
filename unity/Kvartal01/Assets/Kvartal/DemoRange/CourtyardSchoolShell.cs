using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.DemoRange
{
    // DemoYard batches the whole shell but emits one collider per box. Remove only
    // complete boxes from a private copy, retaining all other UVs and material slots.
    internal sealed class CourtyardSchoolShell
    {
        readonly MeshFilter filter;
        readonly Mesh source;
        readonly BoxCollider[] boxes = new BoxCollider[4];
        readonly List<int>[] retained;
        Mesh opened;

        public Material Brick { get; }

        public CourtyardSchoolShell(Transform school)
        {
            var walls = school.Find("Walls and floor");
            if (!walls || !walls.TryGetComponent<MeshFilter>(out var batch) || !walls.GetComponent<Renderer>())
                throw new InvalidOperationException("Missing school Walls and floor render batch.");
            filter = batch;
            source = filter.sharedMesh;
            if (!source || !source.isReadable || filter.transform.localToWorldMatrix != school.localToWorldMatrix)
                throw new InvalidOperationException("D08 needs the readable school-space Walls and floor mesh.");

            foreach (Transform child in school)
            {
                bool side = child.name == "Side wall";
                if (!side && child.name != "Entrance pier") continue;
                int sign = child.localPosition.z < 0 ? -1 : 1;
                int index = (side ? 0 : 2) + (sign + 1) / 2;
                var center = side ? new Vector3(0, 1.5f, sign * 2.8f) : new Vector3(3.4f, 1.5f, sign * 1.9f);
                var size = side ? new Vector3(6.6f, 3, .2f) : new Vector3(.2f, 3, 2);
                if (boxes[index] || !child.TryGetComponent<BoxCollider>(out var box) || !box.enabled ||
                    child.localPosition != center || child.localRotation != Quaternion.identity ||
                    child.localScale != Vector3.one || box.center != Vector3.zero || box.size != size)
                    throw new InvalidOperationException("Unexpected school geometry at " + child.name);
                boxes[index] = box;
            }
            foreach (var box in boxes)
                if (!box) throw new InvalidOperationException("Expected two school side walls and two entrance piers.");

            var counts = new int[boxes.Length];
            var vertices = source.vertices;
            var materials = filter.GetComponent<Renderer>().sharedMaterials;
            retained = new List<int>[source.subMeshCount];
            for (int slot = 0; slot < retained.Length; slot++)
            {
                var triangles = source.GetTriangles(slot);
                var keep = retained[slot] = new List<int>(triangles.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int index = Match(vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]]);
                    if (index < 0)
                    {
                        keep.Add(triangles[i]);
                        keep.Add(triangles[i + 1]);
                        keep.Add(triangles[i + 2]);
                        continue;
                    }
                    counts[index]++;
                    Brick = materials[slot];
                }
            }
            foreach (int count in counts)
                if (count != 12) throw new InvalidOperationException("Could not isolate a complete school wall box.");
            if (!Brick) throw new InvalidOperationException("Missing school brick material.");
        }

        int Match(Vector3 a, Vector3 b, Vector3 c)
        {
            for (int i = 0; i < boxes.Length; i++)
            {
                Vector3 center = boxes[i].transform.localPosition, half = boxes[i].size * .5f;
                if (Corner(a - center, half) && Corner(b - center, half) && Corner(c - center, half)) return i;
            }
            return -1;
        }

        static bool Corner(Vector3 v, Vector3 h) =>
            Mathf.Abs(Mathf.Abs(v.x) - h.x) < .001f && Mathf.Abs(Mathf.Abs(v.y) - h.y) < .001f &&
            Mathf.Abs(Mathf.Abs(v.z) - h.z) < .001f;

        public void Replace()
        {
            opened = Object.Instantiate(source);
            opened.name = "School with marked bays";
            for (int i = 0; i < retained.Length; i++) opened.SetTriangles(retained[i], i, false);
            filter.sharedMesh = opened;
            foreach (var box in boxes) box.enabled = false;
        }

        public void Restore()
        {
            if (!opened) return;
            if (filter && filter.sharedMesh == opened) filter.sharedMesh = source;
            foreach (var box in boxes) if (box) box.enabled = true;
            if (Application.isPlaying) Object.Destroy(opened);
            else Object.DestroyImmediate(opened);
        }
    }
}
