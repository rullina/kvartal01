using Kvartal.Contracts;
using UnityEngine;
using static Kvartal.DemoYard.Editor.DemoYardBuilder;

namespace Kvartal.DemoYard.Editor
{
    // Street elevations outside the retaining wall. Keep the original east wing and its paving.
    static class Neighbourhood
    {
        const string Balcony = "district_panel_facade_balcony_bay_v2";
        const string Entry = "yard_panel_building_entry_canopy_v2";

        public static void Build(Transform yard, Transform frontage, YardArt art)
        {
            var block = Node(yard, "District", Vector3.zero);
            Elevation(art, block, "Brick building", new Vector3(16.20f, 5.98f, -1.50f), -90, 6, 2, 0);
            Elevation(art, block, "North wing", new Vector3(-1.8f, -.06f, 22.8f), 180, 8, 3, 1);
            Elevation(art, block, "West wing", new Vector3(-18.8f, -.06f, -2), 90, 7, 2, 1, entranceBay: 4);
            Elevation(art, block, "Distant building", new Vector3(1.1f, -.06f, -36f), 0, 7, 2, 0);

            // Stagger the skyline in the four sightlines between blocks. Distant walls also stop shots.
            Elevation(art, block, "Behind substation", new Vector3(21, -.06f, 20), -135, 6, 2, 1, distant: true);
            Elevation(art, block, "Behind parking lot", new Vector3(21, -.06f, -21), -45, 5, 1, 0, distant: true);
            Elevation(art, block, "Behind garage", new Vector3(-21, -.06f, 21), 135, 5, 1, 0, distant: true);
            Elevation(art, block, "Behind canopy", new Vector3(-21, -.06f, -21), 45, 5, 2, 1, distant: true);

            GameObject Prop(string id, string name, float x, float z, float yaw, float y = -.06f)
            {
                var mesh = new YardMesh(art);
                mesh.Model(id, Vector3.zero);
                return mesh.Finish(Node(block, name, new Vector3(x, y, z), yaw), "Model");
            }
            // Box the closed props over their mesh bounds. Open frames and canopies stay shoot-through.
            void Harden(GameObject model, string kind)
            {
                var bounds = model.GetComponent<MeshFilter>().sharedMesh.bounds;
                Solid(model.transform, "Wall", bounds.center, bounds.size, kind);
            }
            Prop(Entry, "Building entrance", 15.97f, -11.65f, -90, -.015f);
            Prop(Entry, "West entrance", -18.61f, -6.2f, 90);
            Harden(Prop("district_transformer_substation_tp_v2", "Substation", 5.8f, 14.65f, 180), SurfaceKinds.Concrete);
            Harden(Prop("yard_metal_garage_box_v2", "Garage", -5.92f, 15.24f, 180), SurfaceKinds.Metal);
            Prop("yard_carpet_beater_drying_rack_v2", "Carpet beating rack", -10.1f, -1.35f, 87);
            Prop("district_heating_pipes_supports", "Heating pipes", 1.21f, 15.8f, 180);
            Prop("yard_dumpster_enclosure_canopy_v2", "Utility canopy", -5.22f, -15.1f, 0);
            var fence = new YardMesh(art);
            for (int i = 0; i < 2; i++)
                fence.Model("district_po2_concrete_fence_bay", new Vector3(4 * i, 0, 0));
            Harden(fence.Finish(Node(block, "Substation fence", new Vector3(10.6f, -.06f, 10.35f), -90), "PO-2 slabs"),
                SurfaceKinds.Concrete);
            Planting(art, block, frontage);
        }

        static void Elevation(YardArt art, Transform root, string name, Vector3 pos, float yaw,
            int bays, int levels, int variant, int entranceBay = -1, bool distant = false)
        {
            var face = new YardMesh(art);
            float width = bays * 4.2f, height = levels * 5.6f;
            for (int x = 0; x < bays; x++)
            for (int y = 0; y < levels; y++)
            {
                float u = (x + .5f) * 4.2f - width / 2;
                if (x == entranceBay && y == 0)
                {
                    face.Box(art.Cement, new Vector3(u, 2.8f, -.18f), new Vector3(4.2f, 5.6f, .36f));
                    face.Box(art.Trim, new Vector3(u, 4.23f, .04f), new Vector3(1.53f, 1.45f, .09f));
                    for (int s = -1; s <= 1; s += 2)
                        face.Box(art.Finish("window_dark_night", 0), new Vector3(u + s * .354f, 4.23f, .09f),
                            new Vector3(.647f, 1.27f, .024f));
                }
                else
                {
                    int style = variant + x * 7 + y * 5 + x * y;
                    if (distant || (x + variant) % 3 == 1)
                        PlainBay(face, art, u, y * 5.6f, style, distant);
                    else face.Model(Balcony, new Vector3(u, y * 5.6f, 0), style);
                }
            }
            // Close the exposed ends and roofline of the shallow modular frontage.
            float lowerStoreys = Mathf.Max(0, pos.y + .06f);
            face.Box(art.Cement, new Vector3(0, (height - lowerStoreys) / 2, -4.41f),
                new Vector3(width, height + lowerStoreys, 8.1f));
            face.Box(art.Plinth, new Vector3(0, .21f, .04f), new Vector3(width, .42f, .12f));
            face.Box(art.Cement, new Vector3(0, height + .16f, -4), new Vector3(width + .16f, .32f, 8.3f));
            face.Box(art.Steel, new Vector3(0, height + .36f, -4), new Vector3(width + .23f, .08f, 8.38f));
            for (int i = 1; i < bays; i += 3)
            {
                float x = i * 4.2f - width / 2;
                face.Box(art.Brick, new Vector3(x, height + 1.1f, -1.75f), new Vector3(1.7f, 1.4f, .92f), 1.6f);
                face.Box(art.Plinth, new Vector3(x, height + 1.86f, -1.75f), new Vector3(1.9f, .12f, 1.1f));
            }
            var frontageNode = Node(root, name, pos, yaw);
            var building = face.Finish(frontageNode, "Panels, balconies and roof");
            // Bullets stop on every visible wall. One box from the ground up, flush with the panel face.
            Solid(frontageNode, "Wall", new Vector3(0, (height - lowerStoreys) / 2, -4.21f),
                new Vector3(width, height + lowerStoreys, 8.5f), SurfaceKinds.Concrete);
            if (distant) building.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void PlainBay(YardMesh face, YardArt art, float x, float y, int style, bool distant)
        {
            var finish = art.Finish("concrete_panel_weathered", style);
            face.Box(finish, new Vector3(x, y + 2.8f, -.18f), new Vector3(4.2f, 5.6f, .36f));
            if (!distant)
            {
                face.Box(art.Plinth, new Vector3(x, y + 2.8f, .008f), new Vector3(4.2f, .06f, .018f));
                face.Box(art.Steel, new Vector3(x - 1.94f, y + 2.8f, .076f), new Vector3(.085f, 5.6f, .085f));
            }
            for (int floor = 0; floor < 2; ++floor)
            {
                float h = y + 1.55f + 2.8f * floor;
                var glass = art.Finish(floor == 0 ? "window_dark_night" : "window_lit_warm", style);
                face.Box(art.Trim, new Vector3(x, h, .022f), new Vector3(2.42f, 1.48f, .065f));
                for (int k = -1; k <= 1; ++k)
                    face.Box(glass, new Vector3(x + k * .78f, h, .06f), new Vector3(.733f, 1.36f, .025f));
                if (!distant)
                    face.Box(art.Plinth, new Vector3(x, h - .75f, .095f), new Vector3(2.56f, .08f, .205f));
            }
        }

        static void Planting(YardArt art, Transform root, Transform frontage)
        {
            var foliage = frontage.Find("Foliage");
            var bark = frontage.Find("Bark");
            var leaves = foliage.GetComponent<MeshFilter>().sharedMesh;
            var trunks = bark.GetComponent<MeshFilter>().sharedMesh;
            var leafMat = art.Leaves;
            var barkMat = bark.GetComponent<MeshRenderer>().sharedMaterial;
            // The visual study has 19 free-floating shadow cards in front of the trees.
            // Filter those on the ORIGINAL east frontage too, without touching the imported OBJ.
            float side = leaves.bounds.center.x < 0 ? -1 : 1;
            bool Attached(Vector3 v) => v.z + .28f * side * v.x > -2.74f;
            var original = new YardMesh(art);
            original.Add(leaves, 0, Matrix4x4.identity, leafMat, include: Attached);
            original.Apply(foliage.GetComponent<MeshFilter>(), foliage.GetComponent<MeshRenderer>());

            var shrubs = new YardMesh(art);
            for (int s = -1; s <= 1; s += 2)
            {
                var rotation = Quaternion.Euler(0, s * 86, 0);
                var trs = Matrix4x4.TRS(new Vector3(s * 3.5f, .10f, 4), rotation, new Vector3(1.22f, 1.26f, .96f))
                    * Matrix4x4.Translate(new Vector3(-side * 5.65f, 0, .23f));
                shrubs.Add(leaves, 0, trs, leafMat, include: v => v.x * side > 4.7f && v.y > .26f && v.y < 1.6f);
            }
            shrubs.Finish(root, "Potted shrubs");

            // Reuse a single mesh for all rows, with different silhouettes and spacing.
            var trees = new YardMesh(art);
            trees.Add(trunks, 0, Matrix4x4.identity, barkMat);
            trees.Add(leaves, 0, Matrix4x4.identity, leafMat, include: v => v.y > 1.6f && Attached(v));
            GameObject grove = null;
            void Trees(string label, float x, float z, float yaw, float width, float height)
            {
                var row = grove ? Object.Instantiate(grove, root, false) : trees.Finish(root, label);
                if (!grove) grove = row;
                row.name = label;
                row.transform.SetLocalPositionAndRotation(new Vector3(x, -.06f - .23f * height, z),
                    Quaternion.Euler(0, yaw, 0));
                row.transform.localScale = new Vector3(width, height, width);
            }
            Trees("By west building", -11.05f, 5.92f, 84, 1.25f, 1.43f);
            Trees("Between buildings", -3.41f, 18.85f, 175, 1.10f, 1.22f);
            Trees("By parking lot", 5.85f, -15.5f, 6, 1.29f, 1.5f);
            Trees("By entrance", 10.55f, -6.14f, 93, 1.06f, 1.13f);
            Trees("By fence", 13.46f, 15.15f, 22, 1.14f, 1.49f);
        }
    }
}
