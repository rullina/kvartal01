using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.I13
{
    public static partial class DuoYard
    {
        const string Expansion = "DuoYard";
        const string Left = "D2 left";
        const string Right = "D2 right";
        const float YardEnd = -12.4f;
        const float PadEntry = -38.4f;
        const float PadEnd = -60.4f;
        const float RoadHalfWidth = 3.5f;
        const float PadHalfWidth = 16f;
        const float WallThickness = .2f;
        const float YardSeamOverlap = .002f;

        // The generated CourtyardNiva is already loaded. Call in pair mode before spawning D2.
        // The two results are world-space feet; the matching anchors face local -Z.
        public static void Install(Transform courtyard, out Vector3 left, out Vector3 right)
        {
            if (!courtyard) throw new ArgumentNullException(nameof(courtyard));
            var expansion = courtyard.Find(Expansion);
            if (!expansion) expansion = Expand(courtyard);
            left = expansion.Find(Left).position;
            right = expansion.Find(Right).position;
        }

        static Transform Expand(Transform courtyard)
        {
            var floor = Require(courtyard, "Courtyard");
            var grass = Require(courtyard, "Lawn around courtyard");
            var yard = Require(courtyard, "DemoYard");
            var access = Require(yard, "Entrance path and driveway");
            var road = Require(yard, "Driveway");
            var pad = Require(yard, "Turning area");
            var backWall = Require(yard, "Turning area curb");
            var farHouse = Require(yard, "District/Distant building");
            var canopy = Require(yard, "District/Utility canopy");
            var trees = Require(yard, "District/By parking lot");
            var westGate = FindGateWall(courtyard, -1);
            var eastGate = FindGateWall(courtyard, 1);

            var accessMesh = access.GetComponent<MeshFilter>();
            var accessRenderer = access.GetComponent<MeshRenderer>();
            var materials = accessRenderer.sharedMaterials;
            if (accessMesh.sharedMesh.subMeshCount != 3 || materials.Length != 3 ||
                materials[1] != floor.GetComponent<MeshRenderer>().sharedMaterial)
                throw new InvalidOperationException("DuoYard: unexpected paving, asphalt and concrete slots.");
            var sourceCube = floor.GetComponent<MeshFilter>().sharedMesh;
            var grassMaterial = grass.GetComponent<MeshRenderer>().sharedMaterial;
            var gateMaterial = eastGate.GetComponent<MeshRenderer>().sharedMaterial;
            var layout = Node(courtyard, Expansion);
            var geometry = layout.gameObject.AddComponent<MeshOwner>();
            geometry.KeepEntrance(accessMesh, accessRenderer, materials[0]);

            // Use the same box extents for road surfaces, the walls and their rendered meshes.
            geometry.Box(road, sourceCube, materials[1], -RoadHalfWidth, RoadHalfWidth, PadEntry,
                YardEnd + YardSeamOverlap, -.2f, 0, true);
            geometry.Box(pad, sourceCube, materials[1], -PadHalfWidth, PadHalfWidth, PadEnd, PadEntry, -.2f, 0, true);
            geometry.Box(backWall, sourceCube, materials[2], -PadHalfWidth, PadHalfWidth, PadEnd, PadEnd + WallThickness,
                0, .56f, true);
            geometry.Box(Node(layout, "Lawn extension"), sourceCube, grassMaterial,
                -39, 39, -76, -39, -.30f, -.06f, false, 2.6f);

            for (int side = -1; side <= 1; side += 2)
            {
                bool west = side < 0;
                var gate = west ? westGate : eastGate;
                var border = gate.GetComponent<BoxCollider>();
                float outerX = Mathf.Abs(gate.localPosition.x) + gate.localScale.x * border.size.x / 2f;
                string label = west ? " left" : " right";
                Wall(gate, gateMaterial, side, RoadHalfWidth, outerX, YardEnd, YardEnd + WallThickness, .64f);
                Wall(Node(layout, "Driveway curb" + label), materials[2],
                    side, RoadHalfWidth, RoadHalfWidth + WallThickness, PadEntry, YardEnd, .56f, bottom: -.06f);
                Wall(Node(layout, "Turning area shoulder" + label), materials[2],
                    side, RoadHalfWidth, PadHalfWidth, PadEntry - WallThickness, PadEntry, .56f);
                Wall(Node(layout, "Turning area side curb" + label), materials[2],
                    side, PadHalfWidth - WallThickness, PadHalfWidth, PadEnd + WallThickness, PadEntry - WallThickness, .56f);
            }

            // These are scenery meshes. Moving the southern frontage and roadside props keeps
            // visible objects clear of the travelled surface as well as clearing the colliders.
            farHouse.localPosition = new Vector3(farHouse.localPosition.x, farHouse.localPosition.y, -65f);
            canopy.localPosition = new Vector3(-8.5f, canopy.localPosition.y, canopy.localPosition.z);
            trees.localPosition = new Vector3(15f, trees.localPosition.y, trees.localPosition.z);
            var facing = Quaternion.Euler(0, 180, 0);
            Node(layout, Left).SetLocalPositionAndRotation(new Vector3(-2.25f, 0, -3f), facing);
            Node(layout, Right).SetLocalPositionAndRotation(new Vector3(2.25f, 0, -3f), facing);
            Physics.SyncTransforms();
            return layout;

            void Wall(Transform part, Material material, int side, float inner, float outer,
                float south, float north, float height, float bottom = 0)
            {
                float minX = side < 0 ? -outer : inner;
                float maxX = side < 0 ? -inner : outer;
                geometry.Box(part, sourceCube, material, minX, maxX, south, north, bottom, height, true);
                if (!part.TryGetComponent<BulletSurface>(out var surface))
                    surface = part.gameObject.AddComponent<BulletSurface>();
                surface.surface = SurfaceKinds.Concrete;
            }
        }

        static Transform FindGateWall(Transform courtyard, int side)
        {
            foreach (Transform child in courtyard)
                if (child.name == "End of courtyard" && child.localPosition.z < 0 && child.localPosition.x * side > 0)
                    return child;
            throw new InvalidOperationException("DuoYard: missing southern courtyard border.");
        }

        static Transform Require(Transform parent, string path) =>
            parent.Find(path) ?? throw new InvalidOperationException("DuoYard: missing " + path);

        static Transform Node(Transform parent, string name)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            return node;
        }
    }
}
