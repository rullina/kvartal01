using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kvartal.Vehicles.Pilot
{
    // The source viewer mirrors its final image. Reflect the district instead so a
    // north-facing player sees east on the right, with normal driving and controls.
    // Keep the pin, ownership bounds and source IDs in native Map coordinates.
    internal static class TavdaSpace
    {
        internal static Vector3 ToGame(Vector3 map) => new Vector3(-map.x, map.y, map.z);
        internal static Vector3 ToMap(Vector3 game) => new Vector3(-game.x, game.y, game.z);
        internal static Vector2 XZ(float east, float south) => new Vector2(-east, south);

        internal static void ReverseWinding(int[] indices)
        {
            for (int i = 0; i < indices.Length; i += 3)
                (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
        }

        // KVT2 stores little-endian float32 position, normal, UV. Toggle the X
        // signs of both vectors. Preserve UVs and do not mutate the signed packet.
        internal static void CopyVertices(byte[] data, int offset, byte[] target, int length)
        {
            Buffer.BlockCopy(data, offset, target, 0, length);
            for (int i = 0; i < length; i += 32)
            {
                target[i + 3] ^= 0x80;
                target[i + 15] ^= 0x80;
            }
        }
    }

    // This private sidecar is independent of StreamingAssets and the original game build.
    internal sealed class TavdaPayload : IDisposable
    {
        internal const string MapPin = "308c627be6149702612258d82ec5e3fb83acad2b";
        internal const string IndexSha = "dd15d57d1f8ddc0027a349c22b0fbb27bbbf8e02d8aed3763bd6497b584d30af";
        internal static readonly int Layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);

#pragma warning disable CS0649
        [Serializable] internal class Entry
        {
            public string file, sha;
            public int size;
        }
        [Serializable] internal class Cell
        {
            public string id;
            public bool preview, studyOnly;
            public float[] bounds;
            public long[] properties;
            public Entry data;
            internal float Distance(Vector3 p)
            {
                float x = p.x - Mathf.Clamp(p.x, bounds[0], bounds[2]);
                float z = p.z - Mathf.Clamp(p.z, bounds[1], bounds[3]);
                return x * x + z * z;
            }
            internal bool Contains(Vector3 p) => p.x >= bounds[0] && p.x < bounds[2] && p.z >= bounds[1] && p.z < bounds[3];
        }
        [Serializable] internal class Lot
        {
            public long feature;
            public string label;
            public float[] origin_world;
            public Entry data;
            internal Vector3 Point => new Vector3(origin_world[0], origin_world[1], origin_world[2]);
        }
        [Serializable] internal class Manifest
        {
            public int format;
            public string map, unity, urp, attribution;
            public Cell[] cells;
            public Lot[] lots;
            public Entry floor, terrain;
            public Entry[] textures;
        }
#pragma warning restore CS0649

        internal readonly Manifest Index;
        readonly string folder;
        readonly Shader shader;
        readonly Dictionary<string, Entry> surfaces = new Dictionary<string, Entry>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        const string CampusSha="c3801f03c97a5999217eb10fe3badbd69a6f0a9d24062691e637b47702fd90a6";
        internal TavdaPayload(string directory, bool school = false, bool campus = false)
        {
            folder = directory;
            byte[] bytes = ReadFile("index.json", campus ? CampusSha : school ? SchoolSite.IndexSha : IndexSha, -1);
            Index = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(bytes));
            if (Index == null || Index.format != (school ? 3 : 2) || Index.map != MapPin || Index.unity != Application.unityVersion ||
                Index.urp != "17.3.0" || Index.cells.Length != (campus ? 2 : school ? 0 : 24) || Index.lots.Length != (campus ? 4 : school ? 0 : 18))
                throw new InvalidDataException("Tavda release is incompatible");
            shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Tavda requires URP/Lit");
            foreach (Entry entry in Index.textures) surfaces.Add(entry.file, entry);
        }

        byte[] ReadFile(string file, string sha, int size)
        {
            if (string.IsNullOrEmpty(file) || Path.GetFileName(file) != file || file.Contains(":"))
                throw new InvalidDataException("Tavda path");
            string path = Path.Combine(folder, file);
            long length = new FileInfo(path).Length;
            if (size < 0 ? length > 2000000 : length != size) throw new InvalidDataException("Tavda length " + file);
            byte[] bytes = File.ReadAllBytes(path);
            using var hash = SHA256.Create();
            string actual = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
            if (!string.Equals(actual, sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Tavda checksum " + file);
            return bytes;
        }

        internal byte[] Read(Entry e) => ReadFile(e.file, e.sha, e.size);

        Texture2D Texture(string file)
        {
            if (textures.TryGetValue(file, out var texture)) return texture;
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false)
                { name = file, anisoLevel = 4, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            try
            {
                if (!texture.LoadImage(Read(surfaces[file]), true)) throw new InvalidDataException("Texture " + file);
                textures.Add(file, texture);
            }
            catch { Object.Destroy(texture); throw; }
            return texture;
        }

        internal Material Concrete => Surface("sidewalk_grey",174,174,174);

        Material Surface(string key, byte red, byte green, byte blue)
        {
            string id = key + "/" + ((red << 16) | (green << 8) | blue);
            if (materials.TryGetValue(id, out var cached)) return cached;
            Color tint = new Color32(red, green, blue, 255);
            float metres = 1f;
            string file = null;
            if (key.StartsWith("lot_", StringComparison.Ordinal))
                file = key.Substring(4) + "_base.png";
            else if (key == "paving_asphalt")
            {
                file = "asphalt_02_diff_2k.jpg"; metres = 3f; tint = new Color(.93f,.94f,1);
            }
            else if (key == "terrain_grass" || key == "stadium_grass" || key == "yard_green" || key == "yard_olive")
            {
                file = "grass_ground_diff_1k.jpg"; metres = 2.51f; tint = new Color(.85f,1.05f,.87f);
            }
            else if (key == "road_worn" || key == "road_shoulder" || key == "unpaved_estimate" || key == "yard_track")
            {
                file = "stony_dirt_path_diff_1k.jpg"; metres = 2.17f; tint = Color.white;
            }
            else if (key == "gravel_road" || key == "sand_road")
            {
                file = "sandy_gravel_diff_1k.jpg"; metres = 2.1f; tint = new Color(.83f,.79f,.71f);
            }
            else if (key == "sidewalk_grey" || key == "porch_concrete")
            {
                file = "rough_concrete_diff_1k.jpg"; metres = 1.23f; tint = new Color(.73f,.73f,.77f);
            }
            Texture2D texture = file == null ? null : Texture(file);
            var material = new Material(shader) { name = "Tavda " + key };
            if (texture)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTextureScale("_BaseMap", Vector2.one / metres);
            }
            tint.a = 1f;
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", key.Contains("glass") || key == "lot_Glass" ? .76f : .18f);
            materials.Add(id, material);
            return material;
        }

        internal static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(parent, false);
            return go;
        }

        static Vector3 Point(BinaryReader f) => new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
        static string Text(BinaryReader f) => Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16()));
        static void End(BinaryReader f)
        {
            if (f.BaseStream.Position != f.BaseStream.Length) throw new InvalidDataException("Trailing Tavda data");
        }

        internal sealed class Batch : IDisposable
        {
            internal readonly GameObject Root;
            internal int Objects, Triangles, Solids;
            internal readonly List<(Vector3 origin, Vector3[] points, int[] indices, string key)> Ground =
                new List<(Vector3, Vector3[], int[], string)>();
            readonly List<Mesh> meshes = new List<Mesh>();
            internal Batch(Transform parent, string name) => Root = Child(parent, name);
            internal Mesh New(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                meshes.Add(mesh);
                return mesh;
            }
            public void Dispose()
            {
                if (Root)
                {
                    Root.SetActive(false);
                    Object.Destroy(Root);
                }
                foreach (var mesh in meshes) if (mesh) Object.Destroy(mesh);
                meshes.Clear();
                Ground.Clear();
            }
        }

        internal MeshCollider InstallFloor(Batch batch)
        {
            using var f = new BinaryReader(new MemoryStream(Read(Index.floor)));
            if (f.ReadUInt32() != 0x3146564B) throw new InvalidDataException("Unknown floor packet");
            int n = f.ReadInt32(), count = f.ReadInt32();
            GameObject go = Child(batch.Root.transform, "Welded terrain");
            go.transform.localPosition = TavdaSpace.ToGame(Point(f));
            var vertices = new Vector3[n];
            for (int i = 0; i < n; i++) vertices[i] = TavdaSpace.ToGame(Point(f));
            var ids = new int[count];
            for (int i = 0; i < count; i++) ids[i] = f.ReadInt32();
            End(f);
            var mesh = batch.New("Tavda walk surface");
            mesh.vertices = vertices;
            TavdaSpace.ReverseWinding(ids);
            mesh.triangles = ids;
            mesh.RecalculateBounds();
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            return collider;
        }

        static readonly VertexAttributeDescriptor[] Layout = {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        internal Batch Load(Transform parent, string name, byte[] bytes)
        {
            var batch = new Batch(parent, name);
            try
            {
                using var f = new BinaryReader(new MemoryStream(bytes, 0, bytes.Length, false, true));
                if (f.ReadUInt32() != 0x3254564B) throw new InvalidDataException("Unknown district packet");
                int objects = f.ReadInt32();
                for (int i = 0; i < objects; ++i) LoadMesh(batch, f);
                End(f);
                return batch;
            }
            catch { batch.Dispose(); throw; }
        }

        void LoadMesh(Batch batch, BinaryReader f)
        {
            string name = Text(f);
            long feature = f.ReadInt64();
            var go = Child(batch.Root.transform, name);
            go.transform.localPosition = TavdaSpace.ToGame(Point(f));
            go.transform.localRotation = Quaternion.Euler(0f, -f.ReadSingle(), 0f);
            int n = f.ReadInt32(), groups = f.ReadInt32();
            Mesh mesh = batch.New(name);
            int length = checked(n * 32);
            int offset = checked((int)f.BaseStream.Position);
            var source = (MemoryStream)f.BaseStream;
            byte[] raw = source.GetBuffer();
            source.Position += length;
            mesh.SetVertexBufferParams(n, Layout);
            var vertices = System.Buffers.ArrayPool<byte>.Shared.Rent(length);
            try
            {
                TavdaSpace.CopyVertices(raw, offset, vertices, length);
                mesh.SetVertexBufferData(vertices, 0, 0, length);
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(vertices); }
            var mats = new Material[groups];
            var sections = new SubMeshDescriptor[groups];
            var triangles = new int[groups][];
            int indexCount = 0;
            Vector3[] ground = null;
            bool school = name == "q01_g1_school1";
            if (school || name.EndsWith("_ground", StringComparison.Ordinal) || name == "q01_roads_seams_nw")
            {
                if (go.transform.localRotation != Quaternion.identity) throw new InvalidDataException("Rotated terrain " + name);
                ground = new Vector3[n];
                for (int k = 0; k < n; ++k)
                {
                    int pos = offset + k * 32;
                    ground[k] = new Vector3(-BitConverter.ToSingle(raw, pos),
                        BitConverter.ToSingle(raw, pos + 4), BitConverter.ToSingle(raw, pos + 8));
                }
            }
            var contact = new List<int>();
            for (int j = 0; j < groups; j++)
            {
                string key = Text(f);
                mats[j] = Surface(key, f.ReadByte(), f.ReadByte(), f.ReadByte());
                bool solid = f.ReadBoolean();
                int count = f.ReadInt32();
                var ids = new int[count];
                Buffer.BlockCopy(raw, checked((int)source.Position), ids, 0, count * 4);
                source.Position += count * 4;
                TavdaSpace.ReverseWinding(ids);
                triangles[j] = ids;
                sections[j] = new SubMeshDescriptor(indexCount, count);
                indexCount = checked(indexCount + count);
                // The field and track fill holes in the district floor. Exclude
                // the rest of the school mesh and Q01 paint and wear decals.
                if (ground != null && (school ? key == "stadium_grass" || key == "stadium_track_clay" :
                    name != "q01_roads_seams_nw" || (key != "road_worn" && !key.StartsWith("paint_", StringComparison.Ordinal))))
                    batch.Ground.Add((go.transform.localPosition, ground, ids, key));
                if (solid) contact.AddRange(ids);
                batch.Triangles += count / 3;
            }
            batch.Objects++;
            // Size the index buffer once. Rebuilding each preceding material region
            // for every new lot material causes visible stalls on the main thread.
            mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt32);
            for (int j = 0; j < groups; ++j)
                mesh.SetIndexBufferData(triangles[j], 0, sections[j].indexStart, sections[j].indexCount);
            mesh.SetSubMeshes(sections);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (contact.Count != 0)
            {
                var physics = batch.New(name + " collision");
                // Lots contain much denser decoration than physical surfaces. Keep only
                // referenced positions and preserve triangle order and vertex identity.
                // One-based indices make zero mean unseen. Keep sparse decoration
                // on the dictionary path instead of allocating by visual size.
                var dense = n <= 2L * contact.Count ? new int[n] : null;
                var remap = dense == null ? new Dictionary<int, int>() : null;
                var points = new List<Vector3>();
                for (int k = 0; k < contact.Count; ++k)
                {
                    int sourceId = contact[k];
                    int index;
                    if (dense != null) index = dense[sourceId] - 1;
                    else if (!remap.TryGetValue(sourceId, out index)) index = -1;
                    if (index < 0)
                    {
                        int start = checked(offset + sourceId * 32);
                        index = points.Count;
                        if (dense != null) dense[sourceId] = index + 1;
                        else remap.Add(sourceId, index);
                        points.Add(new Vector3(-BitConverter.ToSingle(raw, start),
                            BitConverter.ToSingle(raw, start + 4), BitConverter.ToSingle(raw, start + 8)));
                    }
                    contact[k] = index;
                }
                physics.SetVertices(points);
                physics.SetTriangles(contact, 0);
                go.AddComponent<MeshCollider>().sharedMesh = physics;
                batch.Solids++;
            }
            if (feature != 0) go.AddComponent<TavdaAddress>().Feature = feature;
            mesh.UploadMeshData(true);
        }

        public void Dispose()
        {
            foreach (var m in materials.Values) if (m) Object.Destroy(m);
            foreach (var t in textures.Values) if (t) Object.Destroy(t);
            materials.Clear();
            textures.Clear();
        }
    }
}
