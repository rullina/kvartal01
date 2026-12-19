using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.School.Fracture
{
    /// <summary>
    /// Свод данных разрушаемости: материалы, наборы стадий, таблицы урона, мебель и предметы мира из трёх JSON.
    /// Разбор JSON делает вызывающий (JsonUtility в Unity, System.Text.Json в тестах); здесь поиск и проверка.
    /// </summary>
    public sealed class FractureCatalog
    {
        private static readonly HashSet<string> KnownSurfaces = new HashSet<string>
        {
            SurfaceKinds.Stone, SurfaceKinds.Concrete, SurfaceKinds.Brick, SurfaceKinds.Wall,
            SurfaceKinds.Wood, SurfaceKinds.Fence, SurfaceKinds.Metal, SurfaceKinds.Car,
            SurfaceKinds.Glass, SurfaceKinds.Flesh, SurfaceKinds.Water,
            SurfaceKinds.Asphalt, SurfaceKinds.Grass, SurfaceKinds.Leaves, SurfaceKinds.Roof,
        };

        public readonly MaterialsFile Materials;
        public readonly GlassFile Glass;
        public readonly FurnitureFile Furniture;

        private readonly Dictionary<string, MaterialDef> _materials = new Dictionary<string, MaterialDef>();
        private readonly Dictionary<string, StageSetDef> _stageSets = new Dictionary<string, StageSetDef>();
        private readonly Dictionary<string, DamageTableDef> _tables = new Dictionary<string, DamageTableDef>();
        private readonly Dictionary<string, FurnitureDef> _items = new Dictionary<string, FurnitureDef>();
        private readonly Dictionary<string, PropDef> _props = new Dictionary<string, PropDef>();

        public FractureCatalog(MaterialsFile materials, GlassFile glass, FurnitureFile furniture)
        {
            Materials = materials; Glass = glass; Furniture = furniture;
            foreach (var m in materials.materials) _materials[m.id] = m;
            foreach (var s in AllStageSets()) _stageSets[s.id] = s;
            foreach (var t in AllTables()) _tables[t.id] = t;
            foreach (var i in furniture.items) _items[i.id] = i;
            foreach (var p in furniture.props) _props[p.id] = p;
        }

        public IEnumerable<StageSetDef> AllStageSets()
        {
            foreach (var s in Materials.stage_sets) yield return s;
            foreach (var s in Glass.stage_sets) yield return s;
            foreach (var s in Furniture.stage_sets) yield return s;
        }

        public IEnumerable<DamageTableDef> AllTables()
        {
            foreach (var s in Materials.damage_tables) yield return s;
            foreach (var s in Glass.damage_tables) yield return s;
            foreach (var s in Furniture.damage_tables) yield return s;
        }

        public MaterialDef Material(string id) { MaterialDef m; return id != null && _materials.TryGetValue(id, out m) ? m : null; }
        public StageSetDef StageSet(string id) { StageSetDef s; return id != null && _stageSets.TryGetValue(id, out s) ? s : null; }
        public DamageTableDef Table(string id) { DamageTableDef t; return id != null && _tables.TryGetValue(id, out t) ? t : null; }
        public FurnitureDef Item(string id) { FurnitureDef i; return id != null && _items.TryGetValue(id, out i) ? i : null; }
        public PropDef Prop(string id) { PropDef p; return id != null && _props.TryGetValue(id, out p) ? p : null; }

        /// <summary>Стадия для hp: первая с enter_hp ≥ hp, ближайшая снизу (hp ≤ enter_hp, самая глубокая подходящая).</summary>
        public static int StageIndex(StageSetDef set, double hp)
        {
            int idx = 0;
            for (int i = 0; i < set.stages.Length; i++)
                if (hp <= set.stages[i].enter_hp + 1e-9) idx = i;
            return idx;
        }

        /// <summary>Список ошибок данных; пустой, если всё согласовано.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var seen = new HashSet<string>();
            foreach (var m in Materials.materials)
            {
                if (string.IsNullOrEmpty(m.id) || !seen.Add("material:" + m.id)) errors.Add("material id: " + m.id);
                if (m.max_hp <= 0) errors.Add(m.id + ": max_hp must be positive");
                if (m.bullet_scale <= 0) errors.Add(m.id + ": bullet_scale must be positive");
                if (m.fire_scale < 0) errors.Add(m.id + ": fire_scale negative");
                if (m.friction < 0 || m.bounce < 0 || m.bounce > 1) errors.Add(m.id + ": friction or bounce out of range");
                if (m.physx == null) errors.Add(m.id + ": physx missing");
                if (!string.IsNullOrEmpty(m.impact_surface) && !KnownSurfaces.Contains(m.impact_surface)) errors.Add(m.id + ": unknown impact_surface " + m.impact_surface);
                if (m.fracture == "cells" && (m.cell_size <= 0 || m.density <= 0 || m.min_piece_mass <= 0)) errors.Add(m.id + ": cells need cell_size, density, min_piece_mass");
                if (m.stage_set != "" && StageSet(m.stage_set) == null) errors.Add(m.id + ": unknown stage_set " + m.stage_set);
                if (m.damage_table != "" && Table(m.damage_table) == null) errors.Add(m.id + ": unknown damage_table " + m.damage_table);
                if (string.IsNullOrEmpty(m.source)) errors.Add(m.id + ": source missing");
            }
            seen.Clear();
            foreach (var s in AllStageSets())
            {
                if (!seen.Add(s.id)) errors.Add("duplicate stage set " + s.id);
                if (s.stages == null || s.stages.Length == 0) { errors.Add(s.id + ": no stages"); continue; }
                if (Math.Abs(s.stages[0].enter_hp - 1.0) > 1e-9) errors.Add(s.id + ": first stage must start at 1.0");
                if (Math.Abs(s.stages[s.stages.Length - 1].enter_hp) > 1e-9 && s.stages.Length > 1) errors.Add(s.id + ": last stage must be 0.0");
                for (int i = 1; i < s.stages.Length; i++)
                    if (s.stages[i].enter_hp >= s.stages[i - 1].enter_hp) errors.Add(s.id + ": stages must descend at " + s.stages[i].id);
                foreach (var st in s.stages)
                {
                    if (st.collision != "full" && st.collision != "none") errors.Add(s.id + "/" + st.id + ": collision " + st.collision);
                    if (string.IsNullOrEmpty(st.source)) errors.Add(s.id + "/" + st.id + ": source missing");
                    foreach (var e in st.effects) if (e.amount < 0 || e.lifetime < 0) errors.Add(s.id + "/" + st.id + "/" + e.name + ": negative effect value");
                }
            }
            seen.Clear();
            foreach (var t in AllTables())
            {
                if (!seen.Add(t.id)) errors.Add("duplicate damage table " + t.id);
                if (t.default_damage <= 0) errors.Add(t.id + ": default_damage must be positive");
                foreach (var e in t.entries) if (e.damage <= 0) errors.Add(t.id + "/" + e.source + ": damage must be positive");
            }
            seen.Clear();
            foreach (var i in Furniture.items)
            {
                if (!seen.Add(i.id)) errors.Add("duplicate item " + i.id);
                if (Material(i.material) == null) errors.Add(i.id + ": unknown material " + i.material);
                if (StageSet(i.stage_set) == null) errors.Add(i.id + ": unknown stage_set " + i.stage_set);
                if (i.mass <= 0) errors.Add(i.id + ": mass must be positive");
                if (i.parts == null || i.parts.Length == 0) errors.Add(i.id + ": no parts");
                else foreach (var p in i.parts)
                    if (p.c == null || p.c.Length != 3 || p.s == null || p.s.Length != 3 || p.s[0] <= 0 || p.s[1] <= 0 || p.s[2] <= 0) errors.Add(i.id + "/" + p.name + ": bad part");
                if (i.breakup != null && i.breakup.pieces > 0)
                {
                    if (i.max_hp <= 0) errors.Add(i.id + ": breakup needs max_hp");
                    if (i.breakup.piece_mass <= 0 || i.breakup.piece_size == null || i.breakup.piece_size.Length != 3) errors.Add(i.id + ": bad breakup piece");
                }
            }
            foreach (var p in Furniture.props) if (p.mass <= 0) errors.Add("prop " + p.id + ": mass must be positive");
            return errors;
        }
    }
}
