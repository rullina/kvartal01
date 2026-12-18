using UnityEngine;
using static Kvartal.DemoYard.Editor.DemoYardBuilder;

namespace Kvartal.DemoYard.Editor
{
    // Street elevations outside the physical retaining wall. The original east wing,
    // its paving and thirteen VisualDemo objects stay where #144 placed them.
    static class Neighbourhood
    {
        const string Balcony = "district_panel_facade_balcony_bay_v2";
        const string Entry = "yard_panel_building_entry_canopy_v2";

        public static void Build(Transform yard, Transform frontage, YardArt art)
        {
            var block = Node(yard, "Квартал", Vector3.zero);
            Elevation(art, block, "Кирпичный дом", new Vector3(16.20f, 5.98f, -1.50f), -90, 6, 2, 0);
            Elevation(art, block, "Северный корпус", new Vector3(-1.8f, -.06f, 22.8f), 180, 8, 3, 1);
            Elevation(art, block, "Западный корпус", new Vector3(-15.8f, -.06f, -2), 90, 7, 2, 1, entranceBay: 4);
            Elevation(art, block, "Дальний дом", new Vector3(1.1f, -.06f, -21f), 0, 7, 2, 0);

            void Prop(string id, string name, float x, float z, float yaw, float y = -.06f)
            {
                var mesh = new YardMesh(art);
                mesh.Model(id, Vector3.zero);
                mesh.Finish(Node(block, name, new Vector3(x, y, z), yaw), "Модель");
            }
            Prop(Entry, "Подъезд", 15.97f, -11.65f, -90, -.015f);
            Prop(Entry, "Западный подъезд", -15.61f, -6.2f, 90);
            Prop("district_transformer_substation_tp_v2", "Подстанция", 5.8f, 14.65f, 180);
            Prop("yard_metal_garage_box_v2", "Гараж", -5.92f, 15.24f, 180);
            Prop("yard_carpet_beater_drying_rack_v2", "Выбивалка", -10.1f, -3.9f, 87);
            Prop("district_heating_pipes_supports", "Теплотрасса", 1.21f, 15.8f, 180);
            Prop("yard_dumpster_enclosure_canopy_v2", "Хозяйственный навес", -5.22f, -15.1f, 0);
            Planting(art, block, frontage);
        }

        static void Elevation(YardArt art, Transform root, string name, Vector3 pos, float yaw,
            int bays, int levels, int variant, int entranceBay = -1)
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
                else face.Model(Balcony, new Vector3(u, y * 5.6f, 0), (variant + x / 3) % 2);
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
            face.Finish(Node(root, name, pos, yaw), "Панели, балконы и кровля");
        }

        static void Planting(YardArt art, Transform root, Transform frontage)
        {
            var foliage = frontage.Find("Foliage");
            var bark = frontage.Find("Bark");
            var leaves = foliage.GetComponent<MeshFilter>().sharedMesh;
            var trunks = bark.GetComponent<MeshFilter>().sharedMesh;
            var leafMat = foliage.GetComponent<MeshRenderer>().sharedMaterial;
            var barkMat = bark.GetComponent<MeshRenderer>().sharedMaterial;
            // Keep a whole low cluster of the original leaf cards. Ground cover outside
            // the planters and the detached shadow cards of the visual study are excluded.
            float side = leaves.bounds.center.x < 0 ? -1 : 1;
            var shrubs = new YardMesh(art);
            for (int s = -1; s <= 1; s += 2)
            {
                var rotation = Quaternion.Euler(0, s * 90, 0);
                var trs = Matrix4x4.TRS(new Vector3(s * 3.5f, .14f, 4), rotation, new Vector3(1.05f, 1, .9f))
                    * Matrix4x4.Translate(new Vector3(-side * 5.65f, 0, .23f));
                shrubs.Add(leaves, 0, trs, leafMat, include: v => v.x * side > 4.7f && v.y > .26f && v.y < 1.6f);
            }
            shrubs.Finish(root, "Кусты в вазонах");

            void Trees(string label, float x, float z, float yaw, float scale)
            {
                var trees = new YardMesh(art);
                var trs = Matrix4x4.TRS(new Vector3(x, -.06f - .20f * scale, z),
                    Quaternion.Euler(0, yaw, 0), Vector3.one * scale);
                trees.Add(trunks, 0, trs, barkMat);
                trees.Add(leaves, 0, trs, leafMat, include: v => v.y > 1.6f && v.z + .28f * side * v.x > -2.74f);
                trees.Finish(root, label);
            }
            Trees("У западного дома", -11.05f, 5.92f, 90, 1.28f);
            Trees("Между домами", -3.41f, 18.52f, 180, 1.12f);
            Trees("У стоянки", 5.85f, -15.5f, 2, 1.34f);
            Trees("У подъезда", 10.55f, -6.14f, 90, 1.14f);
        }
    }
}
