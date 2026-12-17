// Таблица шейдеров Godot (assets/env/*.gdshader, scripts/school/**/*.gdshader, scripts/core/*.gdshader) → шейдеры URP (Assets/Kvartal/Shaders, U-22a).
// Имя свойства Unity = "_" + имя uniform Godot. Таблицу сверяет с настоящими .gdshader и .shader тест
// ShaderTableTests и скрипт tools/unity-shaders/check_parity.py. Чистый C# без UnityEngine.
using System.Collections.Generic;

namespace Kvartal.World
{
    public enum ParamKind { Float, Vector, Color, Texture, NormalTexture }

    public sealed class ShaderParam
    {
        public readonly string Name;        // имя uniform в Godot
        public readonly ParamKind Kind;
        public readonly bool Instance;      // instance uniform: значение на узел (WorldTag.instanceParam*), не на материал
        public readonly bool HasRange;      // задан ли hint_range(min, max) в .gdshader
        public readonly float Min;
        public readonly float Max;

        public ShaderParam(string name, ParamKind kind, bool instance)
            : this(name, kind, instance, false, 0f, 0f) { }

        public ShaderParam(string name, ParamKind kind, bool instance, bool hasRange, float min, float max)
        {
            Name = name; Kind = kind; Instance = instance; HasRange = hasRange; Min = min; Max = max;
        }

        public string Property { get { return "_" + Name; } }
    }

    public sealed class ShaderInfo
    {
        public readonly string GodotPath;   // res://assets/env/ground.gdshader
        public readonly string UnityShader; // имя в Shader.Find
        public readonly ShaderParam[] Params;
        public ShaderInfo(string godotPath, string unityShader, ShaderParam[] ps) { GodotPath = godotPath; UnityShader = unityShader; Params = ps; }

        public ShaderParam Find(string name)
        {
            foreach (var p in Params) if (p.Name == name) return p;
            return null;
        }
    }

    public static class GodotShaders
    {
        static ShaderParam F(string n) { return new ShaderParam(n, ParamKind.Float, false); }
        static ShaderParam R(string n, float min, float max) { return new ShaderParam(n, ParamKind.Float, false, true, min, max); }
        static ShaderParam V(string n) { return new ShaderParam(n, ParamKind.Vector, false); }
        static ShaderParam C(string n) { return new ShaderParam(n, ParamKind.Color, false); }
        static ShaderParam T(string n) { return new ShaderParam(n, ParamKind.Texture, false); }
        static ShaderParam N(string n) { return new ShaderParam(n, ParamKind.NormalTexture, false); }

        // Параметры тела города общие для city и city_roof (city_body.gdshaderinc).
        static ShaderParam[] CityParams()
        {
            return new[] { R("wet", 0f, 1f), R("lit_windows", 0f, 1f), R("night", 0f, 1f), F("base_rough"), F("metal"), F("tex_on"), T("tex_ar"), N("tex_n"),
                           V("tex_mean"), F("tex_scale"), F("use_color"), F("normal_strength") };
        }

        public static readonly ShaderInfo[] All =
        {
            new ShaderInfo("res://assets/env/ground.gdshader", "Kvartal/Env/Ground", new[]
            {
                new ShaderParam("tint", ParamKind.Vector, true), new ShaderParam("kind", ParamKind.Float, true),
                R("wet", 0f, 1f), R("rain", 0f, 1f), F("tex_on"),
                T("grass_ar"), N("grass_n"), T("asphalt_ar"), N("asphalt_n"), T("dirt_ar"), N("dirt_n"),
                T("rubber_ar"), N("rubber_n"), T("paving_ar"), N("paving_n")
            }),
            new ShaderInfo("res://assets/env/city.gdshader", "Kvartal/Env/City", CityParams()),
            new ShaderInfo("res://assets/env/city_roof.gdshader", "Kvartal/Env/CityRoof", CityParams()),
            new ShaderInfo("res://assets/env/foliage.gdshader", "Kvartal/Env/Foliage", new[] { R("wet", 0f, 1f), F("wind") }),
            new ShaderInfo("res://assets/env/leafcard.gdshader", "Kvartal/Env/LeafCard", new[] { T("leaf_tex"), R("wet", 0f, 1f), F("wind"), F("alpha_cut") }),
            new ShaderInfo("res://assets/env/glass.gdshader", "Kvartal/Env/Glass", new[] { R("night", 0f, 1f), R("wet", 0f, 1f) }),
            new ShaderInfo("res://assets/env/stadium.gdshader", "Kvartal/Env/Stadium", new[] { R("wet", 0f, 1f), R("rain", 0f, 1f), F("tex_on"), T("grass_ar"), T("rubber_ar"), N("rubber_n") }),
            new ShaderInfo("res://assets/env/beam.gdshader", "Kvartal/Env/Beam", new[]
            {
                C("tint"), F("power"), R("alpha", 0f, 1f), R("density", 0f, 2f), R("edge_pow", 0.5f, 8f), R("edge_fade", 0f, 0.9f),
                F("fade_in"), F("len_pow"), F("soft_dist"), V("near_fade")
            }),
            new ShaderInfo("res://assets/env/sky.gdshader", "Kvartal/Env/Sky", new[]
            {
                V("dawn_s"), V("sun_dir"), V("moon_dir"), C("fog_tint"), F("brightness"), T("hdri_dawn"), T("hdri_day"),
                F("hdri_mix"), F("hdri_day_w"), F("hdri_energy"), F("hdri_yaw")
            }),
            new ShaderInfo("res://scripts/school/wall.gdshader", "Kvartal/School/Wall", new[]
            {
                C("paint_col"), C("white_col"), C("facade_col"), C("plinth_col"), C("brick_col"), F("panel_h")
            }),
            new ShaderInfo("res://scripts/school/props.gdshader", "Kvartal/School/Props", new[]
            {
                new ShaderParam("charring", ParamKind.Float, true, true, 0f, 1f), F("grain")
            }),
            new ShaderInfo("res://scripts/school/floor.gdshader", "Kvartal/School/Floor", new[]
            {
                F("kind"), C("c1"), C("c2"), V("center")
            }),
            new ShaderInfo("res://scripts/school/curtain.gdshader", "Kvartal/School/Curtain", new[]
            {
                C("tint"), F("pleats"), F("depth"), F("sheer")
            }),
            new ShaderInfo("res://scripts/school/fire/flame.gdshader", "Kvartal/School/Flame", new[]
            {
                T("flow")
            }),
            new ShaderInfo("res://scripts/core/damage.gdshader", "Kvartal/Core/DamageOverlay", new[]
            {
                F("hit"), F("critical"), F("pulse"), V("tint_dark"), V("tint_bright")
            })
        };

        public static ShaderInfo Find(string godotPath)
        {
            foreach (var s in All) if (s.GodotPath == godotPath) return s;
            return null;
        }
    }

    /// <summary>Значение параметра шейдерного материала, готовое к записи в Material (импортёр Unity).</summary>
    public sealed class ShaderParamPlan
    {
        public string Property;
        public ParamKind Kind;
        public float Float;
        public float[] Vector;          // Vector и Color: до 4 чисел (RGBA или XYZW)
        public string Texture;          // ссылка из выгрузки: res://…, embedded:…, gradient:N
    }
}
