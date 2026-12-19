using System;
using Kvartal.Contracts;

namespace Kvartal.School.Fracture
{
    // Классы данных для JSON из папки Data/. Публичные поля в snake_case, массивы вместо словарей:
    // так файлы читает и UnityEngine.JsonUtility, и System.Text.Json (JsonSerializerOptions.IncludeFields).
    // Поле source называет код Godot, откуда взято число, или "proposed", если число предложено.

    [Serializable]
    public class PhysxDef
    {
        public double static_friction, dynamic_friction, bounciness;
        public string friction_combine, bounce_combine;
    }

    [Serializable]
    public class EffectDef
    {
        public string name;
        public int amount;
        public double lifetime, size_a, size_b, vel_min, vel_max, spread, alpha;
        public string note;
    }

    [Serializable]
    public class StageDef
    {
        public string id;
        /// <summary>Стадия включается, когда hp ≤ enter_hp. Стадии идут от 1,0 вниз до 0,0.</summary>
        public double enter_hp;
        public string visual;
        public string collision;        // full | none
        public string sound;
        public double sound_db;
        public EffectDef[] effects;
        public string source;
    }

    [Serializable]
    public class StageSetDef
    {
        public string id, name;
        public StageDef[] stages;
    }

    [Serializable]
    public class DamageEntry
    {
        public string source;
        public double damage;
    }

    [Serializable]
    public class DamageTableDef
    {
        public string id;
        public double default_damage;
        public DamageEntry[] entries;
        public string source;

        public double For(string source)
        {
            if (entries != null)
                for (int i = 0; i < entries.Length; i++)
                    if (entries[i].source == source) return entries[i].damage;
            return default_damage;
        }
    }

    [Serializable]
    public class MaterialDef : ISurface
    {
        public string id, name, kind, fracture;
        public double density, max_hp, bullet_scale, fire_scale, min_piece_mass, min_chunk_mass, cell_size;
        public string impact_surface, break_sound;
        public double friction, bounce, linear_damp, angular_damp;
        public string stage_set, damage_table;
        public PhysxDef physx;
        public string source, proposed;

        // Явная реализация ISurface не добавляет публичных свойств и сохраняет совместимость с UnityEngine.JsonUtility.
        string ISurface.SurfaceMeta => string.IsNullOrEmpty(impact_surface) ? null : impact_surface;
        bool ISurface.IsVehicle => false;
    }

    [Serializable]
    public class MaterialsFile
    {
        public int version;
        public string units;
        public MaterialDef[] materials;
        public StageSetDef[] stage_sets;
        public DamageTableDef[] damage_tables;
    }

    [Serializable]
    public class FloorShardsDef
    {
        public int count;
        public double radius_min, radius_max, depth_pow, depth_scale, depth_min, lift;
        public string source;
    }

    [Serializable]
    public class GlassFile
    {
        public int version;
        public double default_width, default_height, particle_cleanup_s;
        public FloorShardsDef floor_shards;
        public StageSetDef[] stage_sets;
        public DamageTableDef[] damage_tables;
    }

    [Serializable]
    public class PartDef
    {
        public string name;
        public double[] c;              // центр в локальных осях, м
        public double[] s;              // размер коробки коллизии, м
    }

    [Serializable]
    public class BreakupDef
    {
        public int pieces;
        public double[] piece_size;
        public double piece_mass, piece_lifetime;
        public int hit_splinters, break_splinters;
        public string hit_sound;
        public double hit_sound_db, impulse_factor, impulse_cap;
    }

    [Serializable]
    public class FurnitureDef
    {
        public string id, name, material, stage_set;
        public double mass, max_hp;
        public double[] center_of_mass;
        public double cover_radius;
        public PartDef[] parts;
        public BreakupDef breakup;
        public string source, proposed;
    }

    [Serializable]
    public class PropDef
    {
        public string id, name;
        public double mass;
        public string source;
    }

    [Serializable]
    public class FurnitureFile
    {
        public int version;
        public StageSetDef[] stage_sets;
        public DamageTableDef[] damage_tables;
        public FurnitureDef[] items;
        public PropDef[] props;
    }
}
