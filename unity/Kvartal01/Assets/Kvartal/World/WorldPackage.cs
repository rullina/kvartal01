// Open world export v2 with world.json and mesh_NNN.bin / inst_NNN.bin parts. Pure C# without UnityEngine.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Kvartal.World
{
    /// <summary>Mesh surface converted to Unity coordinates.</summary>
    public sealed class SurfaceData
    {
        public float[] Pos, Nrm, Uv, Col;   // 3n, 3n, 2n, 4n
        public int[] Indices;
        public int VertexCount { get { return Pos.Length / 3; } }
    }

    /// <summary>Combined mesh with shared vertex arrays and one offset index list per submesh.</summary>
    public sealed class CombinedMesh
    {
        public float[] Pos, Nrm, Uv, Col;
        public int[][] Sub;
        public int VertexCount { get { return Pos.Length / 3; } }
    }

    public sealed class InstanceSet
    {
        public int Count;
        public float[] Matrices;    // 16 values per instance in column order (Matrix4x4), relative to the node pose in Unity coordinates
        public float[] Colors;      // RGBA, empty without useColor
        public float[] Custom;      // RGBA, empty without useCustom
    }

    public sealed class WorldPackage
    {
        public readonly WorldDoc Doc;
        public readonly string Dir;
        readonly Func<string, byte[]> read;
        readonly Dictionary<string, byte[]> cache = new Dictionary<string, byte[]>();

        WorldPackage(WorldDoc doc, string dir, Func<string, byte[]> reader)
        {
            Doc = doc; Dir = dir; read = reader;
        }

        public static WorldPackage Open(string dir)
        {
            string json = File.ReadAllText(Path.Combine(dir, "world.json"), Encoding.UTF8);
            return new WorldPackage(WorldReader.Parse(json), dir, name => File.ReadAllBytes(Path.Combine(dir, name)));
        }

        public static WorldPackage Open(string json, Func<string, byte[]> reader)
        {
            return new WorldPackage(WorldReader.Parse(json), "", reader);
        }

        byte[] Blob(string file)
        {
            byte[] b;
            if (!cache.TryGetValue(file, out b)) { b = read(file); cache[file] = b; }
            return b;
        }

        public void DropCache() { cache.Clear(); }

        public SurfaceData ReadSurface(MeshRec mesh, int surface)
        {
            var s = mesh.Surfaces[surface];
            byte[] data = Blob(Doc.PartsMesh[mesh.Part].File);
            int stride = Doc.VertexStride, n = s.Vertices;
            var r = new SurfaceData { Pos = new float[n * 3], Nrm = new float[n * 3], Uv = new float[n * 2], Col = new float[n * 4], Indices = new int[s.Indices] };
            long o = s.Offset;
            if (o + (long)n * stride + (long)s.Indices * 4 > data.Length) throw new InvalidDataException("mesh " + mesh.Id + ": surface exceeds part bounds");
            for (int i = 0; i < n; i++, o += stride)
            {
                int b = (int)o;
                // 12 float32 values for position, normal, UV and RGBA. Mirror Z and flip V.
                r.Pos[i * 3] = F(data, b); r.Pos[i * 3 + 1] = F(data, b + 4); r.Pos[i * 3 + 2] = -F(data, b + 8);
                r.Nrm[i * 3] = F(data, b + 12); r.Nrm[i * 3 + 1] = F(data, b + 16); r.Nrm[i * 3 + 2] = -F(data, b + 20);
                r.Uv[i * 2] = F(data, b + 24); r.Uv[i * 2 + 1] = 1f - F(data, b + 28);
                for (int c = 0; c < 4; c++) r.Col[i * 4 + c] = F(data, b + 32 + c * 4);
            }
            int ib = (int)o;
            for (int i = 0; i < s.Indices; i++)
            {
                uint v = BitConverter.ToUInt32(data, ib + i * 4);
                if (v >= (uint)n) throw new InvalidDataException("mesh " + mesh.Id + ": index " + v + " >= " + n);
                r.Indices[i] = (int)v;
            }
            return r;
        }

        static float F(byte[] d, int o) { return BitConverter.ToSingle(d, o); }

        public CombinedMesh ReadMesh(int meshId)
        {
            var mesh = Doc.Meshes[meshId];
            int ns = mesh.Surfaces.Length, total = 0;
            var parts = new SurfaceData[ns];
            for (int i = 0; i < ns; i++) { parts[i] = ReadSurface(mesh, i); total += parts[i].VertexCount; }
            var m = new CombinedMesh { Pos = new float[total * 3], Nrm = new float[total * 3], Uv = new float[total * 2], Col = new float[total * 4], Sub = new int[ns][] };
            int v0 = 0;
            for (int i = 0; i < ns; i++)
            {
                var p = parts[i];
                Array.Copy(p.Pos, 0, m.Pos, v0 * 3, p.Pos.Length);
                Array.Copy(p.Nrm, 0, m.Nrm, v0 * 3, p.Nrm.Length);
                Array.Copy(p.Uv, 0, m.Uv, v0 * 2, p.Uv.Length);
                Array.Copy(p.Col, 0, m.Col, v0 * 4, p.Col.Length);
                m.Sub[i] = new int[p.Indices.Length];
                for (int k = 0; k < p.Indices.Length; k++) m.Sub[i][k] = p.Indices[k] + v0;
                v0 += p.VertexCount;
            }
            return m;
        }

        public InstanceSet ReadInstances(NodeRec node)
        {
            if (node.Kind != "multimesh") throw new ArgumentException("expected a multimesh node: " + node.Path);
            int fl = Doc.InstFloats, n = node.Count;
            byte[] data = Blob(Doc.PartsInst[node.InstPart].File);
            if (node.InstOffset + (long)n * fl * 4 > data.Length) throw new InvalidDataException("node " + node.Path + ": instances exceed part bounds");
            var r = new InstanceSet { Count = n, Matrices = new float[n * 16], Colors = new float[node.UseColor ? n * 4 : 0], Custom = new float[node.UseCustom ? n * 4 : 0] };
            var rec = new double[fl];
            for (int i = 0; i < n; i++)
            {
                int b = (int)node.InstOffset + i * fl * 4;
                for (int k = 0; k < fl; k++) rec[k] = BitConverter.ToSingle(data, b + k * 4);
                Conv.ToUnityMatrix(rec, 0, r.Matrices, i * 16);
                if (node.UseColor) for (int c = 0; c < 4; c++) r.Colors[i * 4 + c] = (float)rec[12 + c];
                if (node.UseCustom) for (int c = 0; c < 4; c++) r.Custom[i * 4 + c] = (float)rec[16 + c];
            }
            return r;
        }

        public byte[] ReadFile(string rel) { return read(rel); }

        /// <summary>As in verify_export.py, checks part sizes (under 50 MiB), SHA-256, mesh and instance bounds and material and mesh references. Returns an empty error list on success.</summary>
        public List<string> Validate()
        {
            var errs = new List<string>();
            const long Limit = 50L * 1024 * 1024;
            Action<string> err = m => { if (errs.Count < 50) errs.Add(m); };
            if (Doc.VertexStride != 48 || Doc.InstFloats != 20) err("unexpected stride/instFloats");
            Action<PartInfo[], string> parts = (arr, kind) =>
            {
                foreach (var p in arr)
                {
                    byte[] d;
                    try { d = Blob(p.File); } catch (Exception e) { err(p.File + ": " + e.Message); continue; }
                    if (d.LongLength != p.Bytes) err(p.File + ": size " + d.LongLength + " != " + p.Bytes);
                    if (d.LongLength >= Limit) err(p.File + ": must be under 50 MiB");
                    if (Sha(d) != p.Sha256) err(p.File + ": sha256");
                }
            };
            parts(Doc.PartsMesh, "mesh"); parts(Doc.PartsInst, "inst");
            int nmat = Doc.Materials.Length;
            foreach (var m in Doc.Meshes)
            {
                if (m.Mats.Length != m.Surfaces.Length) err("mesh " + m.Id + ": mats/surfaces");
                foreach (int mid in m.Mats) if (mid >= nmat) err("mesh " + m.Id + ": material " + mid);
                if (m.Part < 0 || m.Part >= Doc.PartsMesh.Length) { err("mesh " + m.Id + ": invalid part"); continue; }
                int len = Blob(Doc.PartsMesh[m.Part].File).Length;
                foreach (var s in m.Surfaces)
                {
                    if (s.Indices % 3 != 0) err("mesh " + m.Id + ": index count must be a multiple of 3");
                    if (s.Offset + (long)s.Vertices * Doc.VertexStride + (long)s.Indices * 4 > len) err("mesh " + m.Id + ": outside part bounds");
                }
            }
            foreach (var n in Doc.Nodes)
            {
                if (n.Mesh < 0 || n.Mesh >= Doc.Meshes.Length) err("node " + n.Path + ": mesh");
                foreach (int mid in n.Mats) if (mid >= nmat) err("node " + n.Path + ": mat");
                if (n.Kind == "multimesh")
                {
                    if (n.InstPart < 0 || n.InstPart >= Doc.PartsInst.Length) { err("node " + n.Path + ": instPart"); continue; }
                    if (n.InstOffset + (long)n.Count * Doc.InstFloats * 4 > Blob(Doc.PartsInst[n.InstPart].File).Length) err("node " + n.Path + ": instances exceed part bounds");
                }
            }
            foreach (var b in Doc.Bodies)
                foreach (var s in b.Shapes)
                    if (s.Type == "trimesh" && (s.Mesh < 0 || s.Mesh >= Doc.Meshes.Length)) err("body " + b.Path + ": trimesh mesh");
            return errs;
        }

        public static string Sha(byte[] d)
        {
            using (var h = SHA256.Create())
            {
                var hash = h.ComputeHash(d);
                var sb = new StringBuilder(64);
                foreach (byte x in hash) sb.Append(x.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
