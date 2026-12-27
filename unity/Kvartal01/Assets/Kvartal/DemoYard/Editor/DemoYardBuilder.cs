using System;
using Kvartal.Contracts;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoYard.Editor
{
    public static class DemoYardBuilder
    {
        public const string Path = "Assets/Kvartal/DemoYard";
        static readonly int World = CollisionLayers.ToUnityLayer(CollisionLayers.World);

        // Call after BuildCourtyard + LightCourse, before SaveScene. All lengths in metres.
        public static Transform Install(Transform courtyard, Transform vehicle = null)
        {
            if (!courtyard || courtyard.gameObject.scene != SceneManager.GetActiveScene())
                throw new ArgumentException("DemoYard requires the active courtyard.", nameof(courtyard));
            Transform existing = courtyard.Find("DemoYard");
            if (existing) return existing;
            Transform road = courtyard.Find("Courtyard");
            Transform frontage = courtyard.Find("Demo courtyard facade and trees");
            if (!road || !road.GetComponent<BoxCollider>() || !frontage || !RenderSettings.sun ||
                !RenderSettings.sun.transform.IsChildOf(courtyard))
                throw new InvalidOperationException("Run BuildCourtyard and LightCourse first.");

            var art = new YardArt(road.GetComponent<MeshFilter>().sharedMesh);
            Transform yard = Node(courtyard, "DemoYard", Vector3.zero);
            Node(yard, "Stop", new Vector3(1.394f, 0, 6.358f), 8.93f);
            Node(yard, "FiringLine", new Vector3(-1.9f, 0, 9.1f), 93);
            Node(yard, "Target", new Vector3(2.1f, 0, 11.19f), -117.6f);
            Node(yard, "SwatStart", new Vector3(6.9f, 0, 10.15f), -97);
            Node(yard, "Cover", new Vector3(6.78f, 0, 6.86f), -76);
            var pane = Node(yard, "Pane", new Vector3(7.55f, .9f, 4), -90);

            FinishBase(courtyard, art);
            WindowBay(yard, pane, art);
            Street(yard, art);
            Neighbourhood.Build(yard, frontage, art);
            BuildPhysicsRoom(yard, art);
            art.Daylight(RenderSettings.sun);
            if (vehicle) VehicleShade(yard, vehicle);
            Debug.Log($"KV-YARD INSTALL scene={courtyard.name} anchors=6 " +
                      $"worldBoxes={courtyard.GetComponentsInChildren<BoxCollider>().Length} " +
                      $"renderers={courtyard.GetComponentsInChildren<MeshRenderer>().Length}");
            return yard;
        }

        // A single transparent patch on the road. No objects or components on the car.
        static void VehicleShade(Transform yard, Transform vehicle)
        {
            var shade = Node(yard, "Underbody shadow", Vector3.zero).gameObject;
            var quad = new Mesh
            {
                vertices = new[] { new Vector3(-1.5f, 0, -2.4f), new Vector3(-1.5f, 0, 2.4f),
                                   new Vector3(1.5f, 0, 2.4f), new Vector3(1.5f, 0, -2.4f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            shade.AddComponent<MeshFilter>().sharedMesh = YardArt.Keep("Contact", quad);
            var renderer = shade.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = YardArt.Keep("Contact", new Material(YardArt.Load<Shader>(Path + "/Contact.shader")));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shade.AddComponent<YardContact>().vehicle = vehicle;
        }

        internal static Transform Node(Transform parent, string name, Vector3 point, float yaw = 0)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetLocalPositionAndRotation(point, Quaternion.Euler(0, yaw, 0));
            return t;
        }

        static void Tag(Transform t, string kind)
        {
            if (!t.TryGetComponent<YardSurface>(out var tag)) tag = t.gameObject.AddComponent<YardSurface>();
            tag.kind = kind;
        }

        internal static void Solid(Transform parent, string name, Vector3 center, Vector3 size, string kind)
        {
            var part = Node(parent, name, center);
            part.gameObject.layer = World;
            part.gameObject.AddComponent<BoxCollider>().size = size;
            Tag(part, kind);
        }

        static void BuildPhysicsRoom(Transform yard, YardArt art)
        {
            var surfaces = new YardMesh(art);
            var school = Node(yard, "School", new Vector3(-13, 0, -5));
            void BuildBox(Transform parent, string name, Vector3 center, Vector3 size, Material material, string surface)
            {
                surfaces.Box(material, center, size);
                Solid(parent, name, center, size, surface);
            }

            BuildBox(school, "Floor and entrance", new Vector3(.65f, -.10f, 0),
                new Vector3(8.3f, .20f, 6), art.Paving, SurfaceKinds.Stone);
            BuildBox(school, "Back wall", new Vector3(-3.4f, 1.5f, 0),
                new Vector3(.2f, 3, 5.8f), art.Brick, SurfaceKinds.Brick);
            BuildBox(school, "Roof", new Vector3(0, 3.05f, 0),
                new Vector3(7, .20f, 5.8f), art.Cement, SurfaceKinds.Concrete);
            for (int side = -1; side <= 1; side += 2)
            {
                BuildBox(school, "Side wall", new Vector3(0, 1.5f, side * 2.8f),
                    new Vector3(6.6f, 3, .2f), art.Brick, SurfaceKinds.Brick);
                BuildBox(school, "Entrance pier", new Vector3(3.4f, 1.5f, side * 1.9f),
                    new Vector3(.2f, 3, 2), art.Brick, SurfaceKinds.Brick);
            }
            BuildBox(school, "Entrance lintel", new Vector3(3.4f, 2.65f, 0),
                new Vector3(.2f, .70f, 1.8f), art.Cement, SurfaceKinds.Concrete);
            const float partition = .48f;
            for (int side = -1; side <= 1; side += 2)
                BuildBox(school, "Wall between corridor and classroom", new Vector3(partition, 1.5f, side * 1.86f),
                    new Vector3(.16f, 3f, 1.70f), art.Paint, SurfaceKinds.Concrete);
            BuildBox(school, "Wall above classroom door", new Vector3(partition, 2.69f, 0),
                new Vector3(.16f, .62f, 2.02f), art.Paint, SurfaceKinds.Concrete);
            surfaces.Finish(school, "Walls and floor");

            AddClassroomDoor(school, art, partition);
            var figures = Node(school, "Test characters", Vector3.zero);
            Node(figures, "By the desk", new Vector3(-2.1f, 0, -1.5f), 55);
            Node(figures, "In passage", new Vector3(-2.75f, 0, 2.18f), 90);
            Node(figures, "In the corridor", new Vector3(1.28f, 0, 1.75f), 200);
            Node(school, "End of passage", new Vector3(-.28f, 0, 2.18f));

            var fixtures = new YardMesh(art);
            var furniture = new Vector3(-.8f, 0, -1.72f);
            fixtures.Model("room203_school_desk_chair_set_v2", furniture);
            fixtures.Finish(school, "Desk and chair");
            Solid(school, "Furniture collision", furniture + Vector3.up * .415f,
                new Vector3(1.43f, .83f, 1.22f), SurfaceKinds.Wood);
            var boxArt = new YardMesh(art);
            // The controller can step up 0.30 m plus its skin width. Leave a
            // side contact for pushing the prop while keeping the aisle open.
            Vector3 boxSize = new Vector3(.54f, .52f, .42f);
            boxArt.Box(art.Paint, Vector3.zero, boxSize);
            var box = boxArt.Finish(school, "Movable crate");
            box.layer = World;
            box.transform.localPosition = new Vector3(1.45f, .30f, -1.1f);
            box.AddComponent<BoxCollider>().size = boxSize;
            box.AddComponent<Rigidbody>().mass = 4;
            Tag(box.transform, SurfaceKinds.Wood);
            var light = Node(school, "Classroom light", new Vector3(-1.5f, 2.65f, 0)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .94f, .83f);
            light.intensity = 5f;
            light.range = 5.5f;
            var corridorLight = Node(school, "Corridor light", new Vector3(2, 2.65f, 0)).gameObject.AddComponent<Light>();
            corridorLight.type = LightType.Point;
            corridorLight.color = new Color(.85f, .93f, 1f);
            corridorLight.intensity = 3f;
            corridorLight.range = 4.2f;

            var access = new YardMesh(art);
            access.Box(art.Paving, new Vector3(-8.8f, -.1f, -5), new Vector3(2.4f, .2f, 2.4f));
            access.Box(art.Asphalt, new Vector3(0, -.1f, -20.3f), new Vector3(5, .2f, 16));
            access.Box(art.Asphalt, new Vector3(0, -.1f, -31.3f), new Vector3(11, .2f, 6));
            access.Box(art.Cement, new Vector3(0, .28f, -34.2f), new Vector3(11, .56f, .22f));
            access.Finish(yard, "Entrance path and driveway");
            Solid(yard, "Path", new Vector3(-8.8f, -.1f, -5), new Vector3(2.4f, .2f, 2.4f), SurfaceKinds.Stone);
            Solid(yard, "Driveway", new Vector3(0, -.1f, -20.3f), new Vector3(5, .2f, 16), SurfaceKinds.Asphalt);
            Solid(yard, "Turning area", new Vector3(0, -.1f, -31.3f), new Vector3(11, .2f, 6), SurfaceKinds.Asphalt);
            Solid(yard, "Turning area curb", new Vector3(0, .28f, -34.2f), new Vector3(11, .56f, .22f), SurfaceKinds.Concrete);
        }

        static void AddClassroomDoor(Transform school, YardArt art, float partition)
        {
            Transform door = Node(school, "Door 203", new Vector3(partition, 0, 0), 90);
            door.localScale = new Vector3(1.55f, 1f, 1f);
            var frame = new YardMesh(art);
            // The block includes its original closed leaf. Keep the jambs, plaque and threshold.
            frame.Model("corridor2f_door_block_203", Vector3.zero,
                include: point => Mathf.Abs(point.x) >= .618f || point.y >= 2.337f || point.y < .019f);
            frame.Finish(door, "Frame and sign");
            for (int side = -1; side <= 1; side += 2)
                Solid(door, "Jamb", new Vector3(side * .65f, 1.19f, 0),
                    new Vector3(.06f, 2.38f, .26f), SurfaceKinds.Wood);
            Solid(door, "Frame head", new Vector3(0, 2.37f, 0),
                new Vector3(1.36f, .06f, .26f), SurfaceKinds.Wood);

            var leaf = new YardMesh(art);
            leaf.Model("corridor2f_door_leaf_pivot0_v2", Vector3.zero);
            GameObject panel = leaf.Finish(door, "Open door leaf");
            float direction = Mathf.Sign(panel.GetComponent<MeshFilter>().sharedMesh.bounds.center.x);
            panel.transform.SetLocalPositionAndRotation(new Vector3(-direction * .615f, 0, .095f),
                Quaternion.Euler(0, direction * 90f, 0));
            Solid(panel.transform, "Door leaf", new Vector3(direction * .615f, 1.178f, 0),
                new Vector3(1.22f, 2.31f, .055f), SurfaceKinds.Wood);
        }

        static void FinishBase(Transform root, YardArt art)
        {
            foreach (Transform part in root)
            {
                switch (part.name)
                {
                    case "Courtyard":
                        art.Dress(part, art.Asphalt, YardArt.AsphaltTile);
                        Tag(part, SurfaceKinds.Asphalt);
                        break;
                    case "Lawn around courtyard":
                        part.localScale = new Vector3(78, part.localScale.y, 78);
                        art.Dress(part, art.Grass, 2.6f);
                        break;
                    case "Courtyard curb":
                    case "End of courtyard":
                        art.Dress(part, art.Plinth, 2.5f);
                        Tag(part, SurfaceKinds.Concrete);
                        break;
                    case "Flower bed":
                        art.Dress(part, art.Cement, 2.5f);
                        Tag(part, SurfaceKinds.Concrete);
                        break;
                    case "Plants in flower bed":
                        part.localPosition = new Vector3(part.localPosition.x, .36f, 4);
                        part.localScale = new Vector3(1.14f, .10f, 1.97f);
                        art.Dress(part, art.Soil, 1.3f);
                        break;
                    case "Parking line":
                        art.Dress(part, art.Paint, 1.2f);
                        break;
                    case "Bench collision":
                        Tag(part, SurfaceKinds.Wood);
                        break;
                }
            }
        }

        static void WindowBay(Transform yard, Transform pane, YardArt art)
        {
            // Pane stays empty. SandboxWindow owns 1.50×1.80 glass and 60 mm jambs.
            // The four masonry boxes leave 10 mm clearance all around the assembled unit.
            var bay = Node(yard, "Dispatch office", pane.localPosition - Vector3.up * .9f, -90);
            var walls = new YardMesh(art);
            void Wall(string label, Vector3 p, Vector3 size, Material mat, string kind)
            {
                walls.Box(mat, p, size, mat == art.Brick ? 1.6f : 2.5f);
                Solid(bay, label, p, size, kind);
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Wall("Pier", new Vector3(1.31f * sign, 1.55f, 0),
                    new Vector3(.98f, 3.1f, .32f), art.Brick, SurfaceKinds.Brick);
                Wall("End wall", new Vector3(1.66f * sign, 1.55f, -.38f),
                    new Vector3(.28f, 3.1f, .44f), art.Brick, SurfaceKinds.Brick);
                Wall("Above curb", new Vector3(1.66f * sign, 1.87f, -.7425f),
                    new Vector3(.28f, 2.46f, .285f), art.Brick, SurfaceKinds.Brick);
                walls.Box(art.Trim, new Vector3(.875f * sign, 1.8f, .172f), new Vector3(.11f, 1.94f, .024f));
            }
            Wall("Sill block", new Vector3(0, .415f, 0), new Vector3(1.64f, .83f, .32f),
                art.Cement, SurfaceKinds.Concrete);
            Wall("Lintel", new Vector3(0, 2.935f, 0), new Vector3(1.64f, .33f, .32f),
                art.Cement, SurfaceKinds.Concrete);
            Wall("Flashing", new Vector3(0, .79f, .235f), new Vector3(1.92f, .08f, .15f),
                art.Trim, SurfaceKinds.Metal);
            Wall("Awning", new Vector3(0, 3.17f, -.69f), new Vector3(3.88f, .14f, 2.7f),
                art.Steel, SurfaceKinds.Metal);
            // Beyond the original courtyard border. Leave a recess and a backstop behind the glass.
            Wall("Back wall", new Vector3(0, 1.52f, -1.86f), new Vector3(3.54f, 3.16f, .25f),
                art.Plinth, SurfaceKinds.Concrete);
            for (int sign = -1; sign <= 1; sign += 2)
                Wall("Return", new Vector3(1.66f * sign, 1.52f, -1.31f),
                    new Vector3(.28f, 3.16f, .85f), art.Brick, SurfaceKinds.Brick);
            walls.Box(art.Metal, new Vector3(0, .14f, .17f), new Vector3(3.6f, .28f, .02f), 1.85f);
            walls.Box(art.Metal, new Vector3(0, 3.17f, .667f), new Vector3(3.9f, .15f, .024f), 2f);
            walls.Box(art.Steel, new Vector3(1.59f, 1.55f, .204f), new Vector3(.076f, 3.1f, .075f));
            for (int i = 0; i < 3; i++)
                walls.Box(art.Metal, new Vector3(1.59f, .34f + i * 1.22f, .204f), new Vector3(.11f, .048f, .094f));
            walls.Box(art.Trim, new Vector3(0, 2.82f, .18f), new Vector3(1.98f, .10f, .04f));
            for (int i = 0; i < 8; i++)
                walls.Box(art.Steel, new Vector3(-1.35f, 2.30f + i * .043f, .19f),
                    new Vector3(.46f, .023f, .056f));
            walls.Finish(bay, "Masonry and flashing");
        }

        static void Street(Transform yard, YardArt art)
        {
            var street = Node(yard, "Street", Vector3.zero);
            var detail = new YardMesh(art);
            // The footway terminates before the parking end. One step, no second ground plane.
            Solid(street, "Sidewalk", new Vector3(-7.3f, .07f, 2), new Vector3(1.8f, .14f, 19), SurfaceKinds.Stone);
            detail.Box(art.Paving, new Vector3(-7.39f, .07f, 2), new Vector3(1.62f, .14f, 19), 2.2f);
            for (int i = 0; i < 19; ++i)
                detail.Box(art.Cement, new Vector3(-6.49f, .072f, i - 7), new Vector3(.18f, .144f, .992f));
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 12; ++i)
                    if (s > 0 || i != 3)
                        detail.Box(art.Cement, new Vector3(s * 8.3f, .66f, 2 * i - 11), new Vector3(.245f,.045f,1.986f));
                for (int i = 0; i < 8; ++i)
                    if (s > 0 || i < 3 || i > 4)
                        detail.Box(art.Cement, new Vector3(i * 2 - 7, .66f, s * 12.3f), new Vector3(1.986f,.045f,.245f));
                detail.Box(art.Paint, new Vector3(s * 3.99f, .003f, -9), new Vector3(.07f, .006f, 4.48f));
                detail.Box(art.Paint, new Vector3(s * 2.66f, .003f, -11.22f), new Vector3(2.58f, .006f, .07f));
            }
            detail.Finish(street, "Curb and parking");

            var cover = Node(street, "Bin area", new Vector3(5.05f, 0, 7.85f), -90);
            var props = new YardMesh(art);
            props.Model("yard_tactical_cover_containers_blocks_v2", Vector3.zero);
            props.Finish(cover, "Streetlight, bin and blocks");
            // Derive the boxes from imported submeshes, including OBJ handedness and the raised lid.
            foreach (var part in new[] { "dumpster_green_rust", "concrete_fbs_block", "concrete_stair_grey" })
            {
                var b = props.BoundsFor(part);
                if (part == "concrete_stair_grey")
                    b.Encapsulate(new Vector3(b.center.x, 4.42f, b.center.z));
                b.Encapsulate(new Vector3(b.center.x, 0, b.center.z));
                Solid(cover, part, b.center, b.size,
                    part == "concrete_fbs_block" ? SurfaceKinds.Concrete : SurfaceKinds.Metal);
            }
        }
    }
}
