// Решения «как данные Godot ложатся на Unity» без UnityEngine: материалы URP, коллайдеры, свет, градиенты.
// Unity-часть (Editor/WorldImporter.cs) только применяет эти планы, поэтому всё здесь проверяется dotnet-тестами.
using System;
using System.Collections.Generic;

namespace Kvartal.World
{
    public enum MatKind { Lit, Unlit, Placeholder, Custom }
    public enum SurfaceMode { Opaque, AlphaBlend, AlphaClip }

    public sealed class MaterialPlan
    {
        public MatKind Kind;
        public string Name;
        public float[] BaseColor;           // RGBA, как в Godot (линейные)
        public float Smoothness, Metallic;
        public bool EmissionOn;
        public float[] EmissionColor;       // RGB × энергия (HDR)
        public SurfaceMode Surface;
        public int Cull;                    // значения Unity _Cull: 0 Off, 1 Front, 2 Back
        public float TilingX, TilingY, OffsetX, OffsetY;
        public string AlbedoTex, NormalTex, EmissionTex;   // как в выгрузке: res://…, embedded:…, gradient:N, пусто
        public List<string> Notes = new List<string>();     // что не перенесено
        public string UnityShader;                          // Custom: имя шейдера URP (GodotShaders), параметры в ShaderParams
        public List<ShaderParamPlan> ShaderParams = new List<ShaderParamPlan>();
        public int RenderPriority;
    }

    public static class MaterialMapper
    {
        public static MaterialPlan Plan(MaterialRec m)
        {
            var p = new MaterialPlan { Name = "mat_" + m.Id, BaseColor = new float[] { 1, 1, 1, 1 }, Cull = 2, TilingX = 1, TilingY = 1 };
            if (m.Type != "standard")
            {
                p.Kind = MatKind.Placeholder;
                p.BaseColor = new float[] { 0.75f, 0.2f, 0.75f, 1 };
                p.Smoothness = 0.2f;
                if (m.Type == "shader")
                {
                    p.Name = "mat_" + m.Id + "_shader_" + ShaderName(m.Shader);
                    var info = GodotShaders.Find(m.Shader);
                    if (info != null) { PlanShader(m, info, p); return p; }
                    p.Notes.Add("для шейдера Godot " + m.Shader + " нет перенесённого шейдера Unity, параметров " + m.Params.Count);
                }
                else p.Notes.Add("неизвестный материал " + m.Type);
                return p;
            }
            p.Kind = m.Unshaded ? MatKind.Unlit : MatKind.Lit;
            p.BaseColor = (float[])m.Albedo.Clone();
            p.Smoothness = Clamp01(1f - m.Rough);
            p.Metallic = Clamp01(m.Metal);
            p.AlbedoTex = m.AlbedoTex; p.NormalTex = m.NormalTex; p.EmissionTex = m.EmissionTex;
            p.EmissionOn = m.EmissionOn;
            p.EmissionColor = new[] { m.Emission[0] * m.EmissionEnergy, m.Emission[1] * m.EmissionEnergy, m.Emission[2] * m.EmissionEnergy };
            // Godot transparency: 0 выкл, 1 alpha, 2 alpha scissor, 3 alpha hash, 4 depth pre-pass
            p.Surface = m.Transparency == 0 ? SurfaceMode.Opaque : (m.Transparency == 2 || m.Transparency == 3) ? SurfaceMode.AlphaClip : SurfaceMode.AlphaBlend;
            if (m.Transparency == 3) p.Notes.Add("alpha hash заменён порогом (alpha clip)");
            // Godot cull: 0 back, 1 front, 2 disabled → Unity _Cull: 2 Back, 1 Front, 0 Off
            p.Cull = m.Cull == 0 ? 2 : m.Cull == 1 ? 1 : 0;
            p.TilingX = m.UvScale[0]; p.TilingY = m.UvScale[1];
            p.OffsetX = m.UvOffset[0];
            // V переворачивается при импорте (v' = 1-v), поэтому offsetY' = 1 - scaleY - offsetY
            p.OffsetY = 1f - m.UvScale[1] - m.UvOffset[1];
            if (m.VertexColorAlbedo) p.Notes.Add("vertex color как albedo: URP Lit не умеет, нужен свой Shader Graph");
            if (!string.IsNullOrEmpty(m.RoughTex)) p.Notes.Add("текстура шероховатости " + m.RoughTex + ": каналы пакует U-02 (channels.py), здесь только скаляр");
            if (!string.IsNullOrEmpty(m.MetalTex)) p.Notes.Add("текстура металличности " + m.MetalTex + ": каналы пакует U-02");
            return p;
        }

        /// <summary>Материал-шейдер Godot → шейдер URP из GodotShaders: свойство "_имя" на каждый заданный uniform.</summary>
        static void PlanShader(MaterialRec m, ShaderInfo info, MaterialPlan p)
        {
            p.Kind = MatKind.Custom;
            p.UnityShader = info.UnityShader;
            p.RenderPriority = m.RenderPriority;
            p.BaseColor = new float[] { 1, 1, 1, 1 };
            var names = new List<string>(m.Params.Keys);
            names.Sort(StringComparer.Ordinal);
            foreach (string name in names)
            {
                var sp = info.Find(name);
                if (sp == null) { p.Notes.Add("параметр " + name + " не найден в шейдере " + info.UnityShader); continue; }
                var plan = new ShaderParamPlan { Property = sp.Property, Kind = sp.Kind };
                object v = m.Params[name];
                if (sp.Kind == ParamKind.Texture || sp.Kind == ParamKind.NormalTexture)
                {
                    var d = J.Obj(v);
                    plan.Texture = J.Str(d, "tex");
                    if (string.IsNullOrEmpty(plan.Texture)) { p.Notes.Add("параметр " + name + ": нет текстуры"); continue; }
                }
                else if (sp.Kind == ParamKind.Float)
                {
                    if (v is bool) plan.Float = (bool)v ? 1f : 0f;
                    else if (v is double) plan.Float = (float)(double)v;
                    else { p.Notes.Add("параметр " + name + ": ожидалось число"); continue; }
                }
                else
                {
                    var a = J.Doubles(v);
                    if (a.Length < 2) { p.Notes.Add("параметр " + name + ": ожидался вектор"); continue; }
                    plan.Vector = new float[4];
                    for (int i = 0; i < 4; i++) plan.Vector[i] = i < a.Length ? (float)a[i] : (sp.Kind == ParamKind.Color && i == 3 ? 1f : 0f);
                }
                p.ShaderParams.Add(plan);
            }
        }

        /// <summary>Свойства-значения на узел (instance uniform Godot, WorldTag.instanceParam*): имя Unity и значение.</summary>
        public static ShaderParamPlan PlanInstanceParam(ShaderInfo info, string name, object value)
        {
            var sp = info == null ? null : info.Find(name);
            var plan = new ShaderParamPlan { Property = "_" + name, Kind = sp != null ? sp.Kind : ParamKind.Float };
            if (value is double) { plan.Kind = ParamKind.Float; plan.Float = (float)(double)value; return plan; }
            var a = J.Doubles(value);
            if (a.Length == 0) return null;
            if (plan.Kind == ParamKind.Float) plan.Kind = ParamKind.Vector;
            plan.Vector = new float[4];
            for (int i = 0; i < 4; i++) plan.Vector[i] = i < a.Length ? (float)a[i] : 0f;
            return plan;
        }

        static string ShaderName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "none";
            int i = path.LastIndexOf('/');
            string n = i >= 0 ? path.Substring(i + 1) : path;
            return n.Replace(".gdshader", "");
        }

        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    }

    public enum ColliderKind { Box, Sphere, Capsule, ConvexMesh, TriangleMesh }

    /// <summary>Коллайдер одной формы Godot в системе Unity: положение и поворот относительно тела.</summary>
    public sealed class ColliderPlan
    {
        public ColliderKind Kind;
        public Trs Local;                   // масштаб всегда 1
        public float[] Size;                // Box: полные размеры
        public float Radius, Height;        // Sphere/Capsule (капсула по оси Y, высота с полусферами, как в Godot)
        public float[] Points;              // ConvexMesh: вершины (Unity), x,y,z подряд
        public int[] Triangles;             // ConvexMesh: индексы (для MeshCollider)
        public int MeshId = -1;             // TriangleMesh
        public bool Disabled;
        public string Note;
    }

    public static class ColliderMapper
    {
        public const int CylinderSegments = 24;
        public const float PlaneThickness = 1f, PlaneExtent = 2000f;

        public static ColliderPlan Plan(ShapeRec s)
        {
            var c = new ColliderPlan { Disabled = s.Disabled, Local = Conv.ToUnityRigid(s.Local) };
            switch (s.Type)
            {
                case "box": c.Kind = ColliderKind.Box; c.Size = (float[])s.Size.Clone(); break;
                case "sphere": c.Kind = ColliderKind.Sphere; c.Radius = s.Radius; break;
                case "capsule": c.Kind = ColliderKind.Capsule; c.Radius = s.Radius; c.Height = s.Height; break;
                case "cylinder":
                    // В Unity нет цилиндрического коллайдера: выпуклый меш из 24 граней.
                    c.Kind = ColliderKind.ConvexMesh;
                    Primitives.Cylinder(s.Radius, s.Height, CylinderSegments, out c.Points, out c.Triangles);
                    c.Note = "цилиндр → выпуклый меш";
                    break;
                case "convex":
                    c.Kind = ColliderKind.ConvexMesh;
                    c.Points = new float[s.Points.Length];
                    for (int i = 0; i < s.Points.Length; i += 3) { c.Points[i] = s.Points[i]; c.Points[i + 1] = s.Points[i + 1]; c.Points[i + 2] = -s.Points[i + 2]; }
                    c.Triangles = Primitives.PointFan(s.Points.Length / 3);
                    break;
                case "trimesh": c.Kind = ColliderKind.TriangleMesh; c.MeshId = s.Mesh; break;
                case "plane":
                    // Плоскость n·x = d в системе формы → тонкий большой бокс, верхняя грань на плоскости.
                    c.Kind = ColliderKind.Box;
                    c.Size = new[] { PlaneExtent, PlaneThickness, PlaneExtent };
                    c.Local = Conv.ToUnityRigid(s.Local.Mul(PlaneFrame(s.Normal, s.D)));
                    c.Note = "плоскость → бокс " + PlaneExtent + "×" + PlaneThickness + "×" + PlaneExtent;
                    break;
                default: throw new ArgumentException("неизвестная форма " + s.Type);
            }
            return c;
        }

        /// <summary>Поза бокса (центр и ось Y по нормали) для плоскости; бокс лежит под плоскостью.</summary>
        public static Pose PlaneFrame(float[] normal, float d)
        {
            double nx = normal[0], ny = normal[1], nz = normal[2];
            double l = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (l < 1e-9) { nx = 0; ny = 1; nz = 0; l = 1; }
            nx /= l; ny /= l; nz /= l;
            // X ⟂ Y: берём ось, наименее параллельную нормали.
            double ax = 1, ay = 0, az = 0;
            if (Math.Abs(nx) > 0.9) { ax = 0; ay = 0; az = 1; }
            // X = a - n (a·n)
            double dp = ax * nx + ay * ny + az * nz;
            double xx = ax - nx * dp, xy = ay - ny * dp, xz = az - nz * dp;
            double xl = Math.Sqrt(xx * xx + xy * xy + xz * xz);
            xx /= xl; xy /= xl; xz /= xl;
            // Z = X × Y
            double zx = xy * nz - xz * ny, zy = xz * nx - xx * nz, zz = xx * ny - xy * nx;
            double t = PlaneThickness * 0.5;
            double dd = d / l;
            return new Pose
            {
                Ox = nx * (dd - t), Oy = ny * (dd - t), Oz = nz * (dd - t),
                Xx = xx, Xy = xy, Xz = xz, Yx = nx, Yy = ny, Yz = nz, Zx = zx, Zy = zy, Zz = zz
            };
        }
    }

    public static class Primitives
    {
        /// <summary>Цилиндр с осью Y (как в Godot): вершины в системе Unity и треугольники.</summary>
        public static void Cylinder(float radius, float height, int segments, out float[] pts, out int[] tris)
        {
            pts = new float[(segments * 2 + 2) * 3];
            float h = height * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                double a = Math.PI * 2 * i / segments;
                float x = (float)Math.Cos(a) * radius, z = (float)Math.Sin(a) * radius;
                pts[i * 3] = x; pts[i * 3 + 1] = h; pts[i * 3 + 2] = z;
                int j = segments + i;
                pts[j * 3] = x; pts[j * 3 + 1] = -h; pts[j * 3 + 2] = z;
            }
            int top = segments * 2, bot = segments * 2 + 1;
            pts[top * 3 + 1] = h; pts[bot * 3 + 1] = -h;
            var t = new List<int>();
            for (int i = 0; i < segments; i++)
            {
                int n = (i + 1) % segments;
                t.Add(top); t.Add(n); t.Add(i);
                t.Add(bot); t.Add(segments + i); t.Add(segments + n);
                t.Add(i); t.Add(n); t.Add(segments + i);
                t.Add(n); t.Add(segments + n); t.Add(segments + i);
            }
            tris = t.ToArray();
        }

        /// <summary>Веер треугольников по набору точек: нужен только чтобы Unity взял вершины для выпуклой оболочки.</summary>
        public static int[] PointFan(int count)
        {
            if (count < 3) return new int[0];
            var t = new int[(count - 2) * 3];
            for (int i = 0; i < count - 2; i++) { t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = i + 2; }
            return t;
        }
    }

    public enum UnityLightType { Point, Spot, Directional }

    public sealed class LightPlan
    {
        public UnityLightType Type;
        public Trs Pose;
        public float[] Color;
        public float Intensity, Range, SpotAngle;
        public bool Shadows, Enabled;
        public int Bake;                    // Godot: 0 выкл, 1 static, 2 dynamic
    }

    public static class LightMapper
    {
        /// <summary>energyScale — множитель Godot energy → intensity URP, настраивается в окне импорта (по умолчанию 1; финальные числа даёт паритетная сверка U-03).</summary>
        public static LightPlan Plan(LightRec l, float energyScale)
        {
            var p = new LightPlan
            {
                Pose = Conv.ToUnityRigid(l.Pose), Color = new[] { l.Color[0], l.Color[1], l.Color[2] },
                Intensity = l.Energy * energyScale, Range = l.Range, Shadows = l.Shadow, Enabled = l.Visible, Bake = l.Bake
            };
            if (l.Type == "omni") p.Type = UnityLightType.Point;
            else if (l.Type == "spot") { p.Type = UnityLightType.Spot; p.SpotAngle = l.Angle * 2f; }   // spot_angle в Godot — половина раскрытия конуса
            else p.Type = UnityLightType.Directional;
            return p;
        }
    }

    public static class GradientBaker
    {
        /// <summary>Градиент Godot (GradientTexture2D) → RGBA float, строки сверху вниз как у изображения Godot; Unity-часть переворачивает при записи.</summary>
        public static float[] Bake(GradientRec g)
        {
            int w = Math.Max(1, g.Width), h = Math.Max(1, g.Height);
            var px = new float[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = w > 1 ? x / (float)(w - 1) : 0, v = h > 1 ? y / (float)(h - 1) : 0;
                    float t = Param(g, u, v);
                    t = Repeat(g.Repeat, t);
                    Sample(g, t, px, (y * w + x) * 4);
                }
            return px;
        }

        static float Param(GradientRec g, float u, float v)
        {
            float fx = g.From[0], fy = g.From[1], tx = g.To[0], ty = g.To[1];
            if (g.Fill == 1)            // радиальный: центр from, радиус |to-from|
            {
                float r = (float)Math.Sqrt((tx - fx) * (tx - fx) + (ty - fy) * (ty - fy));
                if (r < 1e-6f) return 0;
                return (float)Math.Sqrt((u - fx) * (u - fx) + (v - fy) * (v - fy)) / r;
            }
            float dx = tx - fx, dy = ty - fy, l2 = dx * dx + dy * dy;
            if (l2 < 1e-12f) return 0;
            return ((u - fx) * dx + (v - fy) * dy) / l2;
        }

        static float Repeat(int mode, float t)
        {
            if (mode == 1) return t - (float)Math.Floor(t);
            if (mode == 2) { float m = t - 2f * (float)Math.Floor(t / 2f); return m > 1 ? 2 - m : m; }
            return t < 0 ? 0 : t > 1 ? 1 : t;
        }

        static void Sample(GradientRec g, float t, float[] dst, int o)
        {
            int n = g.Colors.Length;
            if (n == 0) { dst[o] = dst[o + 1] = dst[o + 2] = 0; dst[o + 3] = 1; return; }
            if (t <= g.Offsets[0]) { Array.Copy(g.Colors[0], 0, dst, o, 4); return; }
            if (t >= g.Offsets[n - 1]) { Array.Copy(g.Colors[n - 1], 0, dst, o, 4); return; }
            int i = 0;
            while (i < n - 2 && t > g.Offsets[i + 1]) i++;
            if (g.Interpolation == 1) { Array.Copy(g.Colors[i], 0, dst, o, 4); return; }  // constant
            float span = g.Offsets[i + 1] - g.Offsets[i];
            float k = span > 1e-9f ? (t - g.Offsets[i]) / span : 0;
            for (int c = 0; c < 4; c++) dst[o + c] = g.Colors[i][c] + (g.Colors[i + 1][c] - g.Colors[i][c]) * k;
        }
    }
}
