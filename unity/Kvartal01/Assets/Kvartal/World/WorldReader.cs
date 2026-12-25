// world.json → WorldDoc in pure C# without UnityEngine.
using System;
using System.Collections.Generic;

namespace Kvartal.World
{
    public static class WorldReader
    {
        public static WorldDoc Parse(string json)
        {
            var root = J.Obj(MiniJson.Parse(json));
            if (root == null) throw new FormatException("world.json: expected a root object");
            var d = new WorldDoc
            {
                Version = J.Int(root, "version"),
                VertexStride = J.Int(root, "vertexStride"),
                InstFloats = J.Int(root, "instFloats"),
                Scope = J.Str(root, "scope"),
                Source = J.Str(root, "source"),
                SkyK = J.Num(root, "skyK"),
                Unsupported = J.Obj(J.Get(root, "unsupported")) ?? new Dictionary<string, object>()
            };
            if (d.Version != 2) throw new FormatException("world.json: version " + d.Version + ", expected 2");
            d.PartsMesh = Map(root, "partsMesh", Part);
            d.PartsInst = Map(root, "partsInst", Part);
            d.Materials = Map(root, "materials", Material);
            d.Meshes = Map(root, "meshes", Mesh);
            d.Nodes = Map(root, "nodes", Node);
            d.Bodies = Map(root, "bodies", Body);
            d.Lights = Map(root, "lights", Light);
            d.Markers = Map(root, "markers", Marker);
            d.Labels = Map(root, "labels", Label);
            d.Assets = Map(root, "assets", Asset);
            d.Gradients = Map(root, "gradients", Gradient);
            var emb = J.Obj(J.Get(root, "embedded"));
            var el = new List<string>();
            if (emb != null) foreach (var k in emb.Keys) el.Add(k);
            el.Sort(StringComparer.Ordinal);
            d.Embedded = el.ToArray();
            foreach (var e in J.Arr(J.Get(root, "effects")) ?? new List<object>())
                if (J.Str(J.Obj(e), "kind") == "fog_volume") d.FogVolumes++; else d.ParticleEffects++;
            d.Environments = (J.Arr(J.Get(root, "environments")) ?? new List<object>()).Count;
            return d;
        }

        delegate T Make<T>(Dictionary<string, object> o);

        static T[] Map<T>(Dictionary<string, object> root, string key, Make<T> make)
        {
            var l = J.Arr(J.Get(root, key)) ?? new List<object>();
            var r = new T[l.Count];
            for (int i = 0; i < r.Length; i++) r[i] = make(J.Obj(l[i]) ?? new Dictionary<string, object>());
            return r;
        }

        static Pose P(Dictionary<string, object> o, string key) { return Pose.From(J.Doubles(J.Get(o, key))); }

        static PartInfo Part(Dictionary<string, object> o)
        {
            return new PartInfo { File = J.Str(o, "file"), Bytes = J.Long(o, "bytes"), Sha256 = J.Str(o, "sha256") };
        }

        static MeshRec Mesh(Dictionary<string, object> o)
        {
            var surfs = J.Arr(J.Get(o, "surfaces")) ?? new List<object>();
            var m = new MeshRec
            {
                Id = J.Int(o, "id"), Part = J.Int(o, "part"), Mats = J.Ints(J.Get(o, "mats")),
                Aabb = J.Doubles(J.Get(o, "aabb")), Surfaces = new SurfaceInfo[surfs.Count]
            };
            for (int i = 0; i < surfs.Count; i++)
            {
                var s = J.Obj(surfs[i]);
                m.Surfaces[i] = new SurfaceInfo { Vertices = J.Int(s, "vertices"), Indices = J.Int(s, "indices"), Offset = J.Long(s, "offset") };
            }
            return m;
        }

        static MaterialRec Material(Dictionary<string, object> o)
        {
            var m = new MaterialRec { Id = J.Int(o, "id"), Type = J.Str(o, "type", "unknown") };
            if (m.Type == "standard")
            {
                m.Albedo = J.Floats(o, "albedo", 4, 1);
                m.AlbedoTex = J.Str(o, "albedoTex"); m.NormalTex = J.Str(o, "normalTex");
                m.RoughTex = J.Str(o, "roughTex"); m.MetalTex = J.Str(o, "metalTex"); m.EmissionTex = J.Str(o, "emissionTex");
                m.Rough = (float)J.Num(o, "rough", 1); m.Metal = (float)J.Num(o, "metal"); m.Specular = (float)J.Num(o, "specular", 0.5);
                m.EmissionOn = J.Bool(o, "emissionOn"); m.Unshaded = J.Bool(o, "unshaded");
                m.VertexColorAlbedo = J.Bool(o, "vertexColorAlbedo");
                m.Emission = J.Floats(o, "emission", 4, 0); m.EmissionEnergy = (float)J.Num(o, "emissionEnergy", 1);
                m.Transparency = J.Int(o, "transparency"); m.Cull = J.Int(o, "cull"); m.Shading = J.Int(o, "shading");
                m.UvScale = J.Floats(o, "uvScale", 3, 1); m.UvOffset = J.Floats(o, "uvOffset", 3, 0);
            }
            else if (m.Type == "shader")
            {
                m.Shader = J.Str(o, "shader");
                m.Params = J.Obj(J.Get(o, "params")) ?? new Dictionary<string, object>();
                m.InstanceUniforms = J.Strings(J.Get(o, "instanceUniforms"));
                m.RenderPriority = J.Int(o, "renderPriority");
            }
            return m;
        }

        static NodeRec Node(Dictionary<string, object> o)
        {
            return new NodeRec
            {
                Kind = J.Str(o, "kind"), Scope = J.Str(o, "scope"), Path = J.Str(o, "path"),
                Mesh = J.Int(o, "mesh", -1), Mats = J.Ints(J.Get(o, "mats")), Pose = P(o, "pose"),
                Shadow = J.Bool(o, "shadow", true), Visible = J.Bool(o, "visible", true),
                VisBegin = J.Num(o, "visBegin"), VisEnd = J.Num(o, "visEnd"), Layers = J.Int(o, "layers", 1),
                Groups = J.Strings(J.Get(o, "groups")),
                Meta = J.Obj(J.Get(o, "meta")) ?? new Dictionary<string, object>(),
                InstParams = J.Obj(J.Get(o, "instParams")) ?? new Dictionary<string, object>(),
                Count = J.Int(o, "count"), InstPart = J.Int(o, "instPart"), InstOffset = J.Long(o, "instOffset"),
                UseColor = J.Bool(o, "useColor"), UseCustom = J.Bool(o, "useCustom")
            };
        }

        static BodyRec Body(Dictionary<string, object> o)
        {
            var sl = J.Arr(J.Get(o, "shapes")) ?? new List<object>();
            var b = new BodyRec
            {
                Scope = J.Str(o, "scope"), Path = J.Str(o, "path"), Type = J.Str(o, "type"), Pose = P(o, "pose"),
                Layer = J.Int(o, "layer"), Mask = J.Int(o, "mask"), Enabled = J.Bool(o, "enabled", true),
                Visible = J.Bool(o, "visible", true), Frozen = J.Bool(o, "frozen"), Mass = (float)J.Num(o, "mass"),
                Groups = J.Strings(J.Get(o, "groups")), Meta = J.Obj(J.Get(o, "meta")) ?? new Dictionary<string, object>(),
                Shapes = new ShapeRec[sl.Count]
            };
            for (int i = 0; i < sl.Count; i++)
            {
                var s = J.Obj(sl[i]);
                var sh = new ShapeRec
                {
                    Type = J.Str(s, "type"), Pose = P(s, "pose"), Local = P(s, "local"), Disabled = J.Bool(s, "disabled"),
                    Radius = (float)J.Num(s, "radius"), Height = (float)J.Num(s, "height"), Mesh = J.Int(s, "mesh", -1),
                    D = (float)J.Num(s, "d")
                };
                if (sh.Type == "box") sh.Size = J.Floats(s, "size", 3, 1);
                if (sh.Type == "plane") sh.Normal = J.Floats(s, "normal", 3, 0);
                if (sh.Type == "convex")
                {
                    var pts = J.Arr(J.Get(s, "points")) ?? new List<object>();
                    sh.Points = new float[pts.Count * 3];
                    for (int k = 0; k < pts.Count; k++)
                    {
                        var v = J.Doubles(pts[k]);
                        for (int c = 0; c < 3; c++) sh.Points[k * 3 + c] = c < v.Length ? (float)v[c] : 0;
                    }
                }
                b.Shapes[i] = sh;
            }
            return b;
        }

        static LightRec Light(Dictionary<string, object> o)
        {
            return new LightRec
            {
                Scope = J.Str(o, "scope"), Path = J.Str(o, "path"), Type = J.Str(o, "type"), Pose = P(o, "pose"),
                Color = J.Floats(o, "color", 4, 1), Energy = (float)J.Num(o, "energy", 1), Indirect = (float)J.Num(o, "indirect", 1),
                Range = (float)J.Num(o, "range", 5), Attenuation = (float)J.Num(o, "attenuation", 1),
                Angle = (float)J.Num(o, "angle", 45), AngleAttenuation = (float)J.Num(o, "angleAttenuation", 1),
                VolFog = (float)J.Num(o, "volFog"), Shadow = J.Bool(o, "shadow"), Visible = J.Bool(o, "visible", true),
                CullMask = J.Int(o, "cullMask", -1), Bake = J.Int(o, "bake", 2),
                Groups = J.Strings(J.Get(o, "groups")), Meta = J.Obj(J.Get(o, "meta")) ?? new Dictionary<string, object>()
            };
        }

        static MarkerRec Marker(Dictionary<string, object> o)
        {
            return new MarkerRec
            {
                Scope = J.Str(o, "scope"), Name = J.Str(o, "name"), Path = J.Str(o, "path"), Pose = P(o, "pose"),
                Groups = J.Strings(J.Get(o, "groups")), Meta = J.Obj(J.Get(o, "meta")) ?? new Dictionary<string, object>()
            };
        }

        static LabelRec Label(Dictionary<string, object> o)
        {
            return new LabelRec
            {
                Scope = J.Str(o, "scope"), Path = J.Str(o, "path"), Text = J.Str(o, "text"), Pose = P(o, "pose"),
                Font = J.Int(o, "font", 16), Outline = J.Int(o, "outline"), Pixel = (float)J.Num(o, "pixel", 0.005),
                Color = J.Floats(o, "color", 4, 1), Shaded = J.Bool(o, "shaded"), Visible = J.Bool(o, "visible", true)
            };
        }

        static AssetRec Asset(Dictionary<string, object> o)
        {
            return new AssetRec { Path = J.Str(o, "path"), Bytes = J.Long(o, "bytes"), Sha256 = J.Str(o, "sha256") };
        }

        static GradientRec Gradient(Dictionary<string, object> o)
        {
            var cl = J.Arr(J.Get(o, "colors")) ?? new List<object>();
            var g = new GradientRec
            {
                Width = J.Int(o, "width", 1), Height = J.Int(o, "height", 1), Fill = J.Int(o, "fill"), Repeat = J.Int(o, "repeat"),
                Interpolation = J.Int(o, "interpolation"), From = J.Floats(o, "from", 2, 0), To = J.Floats(o, "to", 2, 0),
                Offsets = J.Floats(o, "offsets", J.Doubles(J.Get(o, "offsets")).Length), Colors = new float[cl.Count][]
            };
            for (int i = 0; i < cl.Count; i++)
            {
                var c = J.Doubles(cl[i]);
                g.Colors[i] = new float[4];
                for (int k = 0; k < 4; k++) g.Colors[i][k] = k < c.Length ? (float)c[k] : 1;
            }
            return g;
        }
    }
}
