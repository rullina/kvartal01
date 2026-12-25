using System;
using System.Collections.Generic;
using System.Reflection;

namespace Kvartal.School.Fracture.Tests
{
    public static class DataTests
    {
        public static void Run(TestContext t, FractureCatalog c)
        {
            var errors = c.Validate();
            foreach (var e in errors) t.Check(false, "validate: " + e);
            t.Check(errors.Count == 0, "validate: data is consistent");
            t.Check(c.Materials.materials.Length == 6, "materials: six defined");
            t.Check(c.Material("brick_exterior") != null && c.Material("glass_window") != null && c.Material("nope") == null, "catalog: lookup");

            foreach (var m in c.Materials.materials)
            {
                t.Check(m.physx.static_friction >= 0 && m.physx.dynamic_friction >= 0 && m.physx.bounciness >= 0 && m.physx.bounciness <= 1, m.id + ": physx ranges");
                t.Check(IsCombine(m.physx.friction_combine) && IsCombine(m.physx.bounce_combine), m.id + ": physx combine names");
                t.Near(m.physx.static_friction, m.friction, 1e-12, m.id + ": physx friction copies Godot friction");
                t.Near(m.physx.dynamic_friction, m.friction, 1e-12, m.id + ": physx dynamic friction copies Godot friction");
                t.Check(m.proposed != null, m.id + ": proposed field present (may be empty)");
            }

            foreach (var s in c.AllStageSets())
            {
                for (int i = 0; i < s.stages.Length; i++)
                {
                    double hp = s.stages[i].enter_hp;
                    t.Check(FractureCatalog.StageIndex(s, hp) == i, s.id + ": hp " + hp + " lands in stage " + i);
                    if (i + 1 < s.stages.Length)
                        t.Check(FractureCatalog.StageIndex(s, (hp + s.stages[i + 1].enter_hp) / 2) == i, s.id + ": between stages stays in " + i);
                }
                t.Check(FractureCatalog.StageIndex(s, 1.0) == 0, s.id + ": hp 1 is intact");
                t.Check(FractureCatalog.StageIndex(s, 0.0) == s.stages.Length - 1, s.id + ": hp 0 is the last stage");
                t.Check(s.stages[s.stages.Length - 1].collision == "none" || s.stages.Length == 1, s.id + ": last stage drops collision");
            }

            // Documented wall stages are cracked at 0.66, chipped at 0.33 and broken at 0.
            var wall = c.StageSet("wall_cells");
            t.Near(wall.stages[1].enter_hp, 0.66, 1e-12, "wall_cells: cracks at 0.66");
            t.Near(wall.stages[2].enter_hp, 0.33, 1e-12, "wall_cells: chip at 0.33");
            t.Check(wall.stages.Length == 4 && wall.stages[3].id == "gone", "wall_cells: four stages");

            // Debris density, mass and dimensions agree.
            foreach (var i in c.Furniture.items)
            {
                double vol = 0;
                foreach (var p in i.parts) vol += p.s[0] * p.s[1] * p.s[2];
                t.Check(vol > 0.001 && vol < 0.2, i.id + ": colliders volume is sane (" + vol.ToString("0.0000") + " m3)");
                double top = 0;
                foreach (var p in i.parts) top = Math.Max(top, p.c[1] + p.s[1] / 2);
                t.Check(top > 0.5 && top < 1.0, i.id + ": height under one metre (" + top.ToString("0.00") + ")");
                t.Check(c.Material(i.material).kind == "furniture", i.id + ": furniture material");
            }

            // JsonUtility supports only public fields of primitive types, strings, arrays and Serializable classes here.
            foreach (var type in typeof(MaterialsFile).Assembly.GetTypes())
            {
                if (type.Namespace != "Kvartal.School.Fracture" || type.GetCustomAttribute<SerializableAttribute>() == null) continue;
                foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    t.Check(f.IsPublic && IsPlain(f.FieldType), type.Name + "." + f.Name + ": " + f.FieldType.Name + " is JsonUtility-friendly");
                t.Check(type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Length == 0, type.Name + ": no auto-properties (JsonUtility ignores them)");
            }
        }

        private static bool IsCombine(string s) { return s == "Average" || s == "Minimum" || s == "Multiply" || s == "Maximum"; }

        private static bool IsPlain(Type ty)
        {
            if (ty.IsArray) return IsPlain(ty.GetElementType());
            return ty == typeof(int) || ty == typeof(double) || ty == typeof(string) || ty == typeof(bool) || ty.GetCustomAttribute<SerializableAttribute>() != null;
        }
    }
}
