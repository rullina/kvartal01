using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Kvartal.Route
{
    // Purposefully limited to this checkout's embedded, uncompressed Niva V2.
    // No URI resolution, network fetch, optional package or conversion on the PC.
    public sealed class NivaSource
    {
        public const string FileName = "assets/vehicles/niva/niva_v2.glb";
        const string Digest = "41b1f386bad444db32f53281c085d007cd73e80070ed2764ba47189bc6ddc697";

        [Serializable] public class Document
        {
            public Node[] nodes;
            public Model[] meshes;
            public Surface[] materials;
            public Image[] images;
            public View[] bufferViews;
            public Accessor[] accessors;
            public Scene[] scenes;
        }
        [Serializable] public class Scene { public int[] nodes; }
        [Serializable] public class Node
        {
            public string name;
            public int mesh;
            public float[] translation;
            public int[] children;
            // JsonUtility cannot distinguish missing mesh from mesh 0. The three
            // named pivots have children and no geometry; ShellFrame has mesh 0.
            public bool IsPivot => name == "NivaRoot" || name == "Shell" || name == "InteriorRig";
        }
        [Serializable] public class Model { public Primitive[] primitives; }
        [Serializable] public class Primitive { public Attributes attributes; public int indices, material; }
        [Serializable] public class Attributes { public int POSITION, NORMAL, TEXCOORD_0; }
        [Serializable] public class View { public int byteOffset, byteLength; }
        [Serializable] public class Accessor { public int bufferView, count, componentType; public string type; }
        [Serializable] public class Image { public int bufferView; }
        [Serializable] public class TextureIndex { public int index; }
        [Serializable] public class Pbr { public TextureIndex baseColorTexture; }
        [Serializable] public class Surface { public string name; public Pbr pbrMetallicRoughness; }

        readonly byte[] bytes;
        readonly int start;
        public readonly Document Data;
        public NivaSource(string path, Func<string,Document> deserialize)
        {
            bytes = File.ReadAllBytes(path);
            using (var h = SHA256.Create())
            {
                string hash = BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                if (hash != Digest) throw new InvalidDataException("Unexpected Niva V2 revision");
            }
            using (var reader = new BinaryReader(new MemoryStream(bytes)))
            {
                if (!BitConverter.IsLittleEndian || reader.ReadInt32()!=0x46546C67 ||
                    reader.ReadInt32()!=2 || reader.ReadInt32()!=bytes.Length)
                    throw new InvalidDataException("Expected GLB v2");
                int length = reader.ReadInt32();
                if (reader.ReadInt32()!=0x4E4F534A) throw new InvalidDataException("Missing JSON");
                Data = deserialize(Encoding.UTF8.GetString(reader.ReadBytes(length)));
                int payload = reader.ReadInt32();
                if (reader.ReadInt32()!=0x004E4942) throw new InvalidDataException("Missing binary data");
                start = (int)reader.BaseStream.Position;
                if (payload!=bytes.Length-start || Data.nodes.Length!=33 || Data.meshes.Length!=30 ||
                    Data.materials.Length!=8 || Data.scenes[0].nodes.Length!=1)
                    throw new InvalidDataException("Niva hierarchy");
            }
        }

        public byte[] Albedo(Surface material)
        {
            int n = material.pbrMetallicRoughness.baseColorTexture.index;
            var view = Data.bufferViews[Data.images[n].bufferView]; // texture i uses embedded image i
            var image = new byte[view.byteLength];
            Buffer.BlockCopy(bytes, start+view.byteOffset, image, 0, image.Length);
            return image;
        }

        void Copy(int index, Array buffer, string type, int component)
        {
            var a = Data.accessors[index];
            var view = Data.bufferViews[a.bufferView];
            if (a.type != type || a.componentType != component || view.byteLength != Buffer.ByteLength(buffer))
                throw new InvalidDataException("Unexpected GLB accessor "+index);
            Buffer.BlockCopy(bytes, start + view.byteOffset, buffer, 0, view.byteLength);
        }

        public float[] Floats(int index, int width)
        {
            var values = new float[Data.accessors[index].count*width];
            Copy(index, values, "VEC"+width, 5126);
            return values;
        }

        public int[] Triangles(Primitive primitive)
        {
            int index=primitive.indices;
            var indices = new int[Data.accessors[index].count];
            Copy(index, indices, "SCALAR", 5125);
            // glTF uses CCW. Unity needs clockwise fronts after Z reflection.
            for (int i=0; i<indices.Length; i+=3)
            {
                int swap=indices[i+1]; indices[i+1]=indices[i+2]; indices[i+2]=swap;
            }
            return indices;
        }
    }
}
